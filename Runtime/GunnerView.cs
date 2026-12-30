using System.Collections.Generic;
using GHPC;
using GHPC.World;
using GHPC.Camera;
using GHPC.Equipment.Optics;
using GHPC.Player;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using UnityEngine;

namespace T72B1985Mod
{
    // Keep one sight line for the selected gun on either T-72B, TPN/1A40 and rangefinder.
    // GHPC still slews the actual mounts, animates recoil and spawns every round.
    internal sealed class GunnerView
    {
        static GunnerView active;
        readonly Dictionary<AmmoType, BallisticComputer> tables = new Dictionary<AmmoType, BallisticComputer>();
        float density, temperature;
        readonly Vehicle owner;
        readonly bool displaced = PairPreferences.StockFireControl;
        readonly WeaponSystem gun, pkt;
        readonly FireControlSystem fcs;
        readonly CameraSlot day, night;
        readonly WeaponSystemInfo coax;
        CameraSlot pupil;
        WeaponSystem weapon;
        bool priorExclusion, priorSuper;
        // Use the game's own traverse history, successful lase and Dump Lead.
        // The T-72 donor starts with tracking engaged but no rate sampling.
        static readonly AccessTools.FieldRef<FireControlSystem, bool> tracking = LeadField("_trackingEnabled");
        static readonly AccessTools.FieldRef<FireControlSystem, bool> horizontal = LeadField("_horizontalLeadOnly");
        bool wasTracking, wasHorizontal, wasRecording, wasDynamic, wasLeading, wasInertial;
        bool trackingSession;
        AmmoType trackedAmmo;
        Transform originalLaser, originalGate;
        readonly Transform rangefinder;
        OpticSetup daytime, nighttime;
        sealed class OpticSetup
        {
            readonly UsableOptic optic;
            readonly OpticAlignment alignment;
            readonly bool yaw;
            readonly Quaternion local;
            internal OpticSetup(CameraSlot slot)
            {
                optic = slot ? slot.PairedOptic : null;
                if (!optic)
                    return;
                alignment = optic.Alignment;
                yaw = optic.RotateAzimuth;
                local = slot.transform.localRotation;
            }

            internal void Enable(bool on)
            {
                if (!optic)
                    return;
                optic.RotateAzimuth = on || yaw;
                optic.Alignment = on ? OpticAlignment.BoresightStabilized : alignment;
                if (!on && optic.slot)
                    optic.slot.transform.localRotation = local;
            }
        }

        static AccessTools.FieldRef<FireControlSystem, bool> LeadField(string name)
        {
            var field = AccessTools.Field(typeof(FireControlSystem), name);
            return field?.FieldType == typeof(bool) ? AccessTools.FieldRefAccess<FireControlSystem, bool>(field) : null;
        }

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (!PairPreferences.StockFireControl)
                harmony.Patch(AccessTools.Method(typeof(FireControlSystem), "CompensatedWeaponVector", new[] { typeof(bool) }), postfix: new HarmonyMethod(typeof(GunnerView), nameof(CorrectVector)));
            else
                harmony.Patch(AccessTools.Method(typeof(FireControlSystem), "LateUpdate"),
                    postfix: new HarmonyMethod(typeof(GunnerView), nameof(FollowGun)));
            harmony.Patch(AccessTools.Method(typeof(FireControlSystem), nameof(FireControlSystem.NotifyManualRangeAdjust)),
                postfix: new HarmonyMethod(typeof(GunnerView), nameof(ManualRange)));
            var sample = AccessTools.Method(typeof(FireControlSystem), "doTrackingUpdate", System.Type.EmptyTypes);
            if (sample != null)
                harmony.Patch(sample, prefix: new HarmonyMethod(typeof(GunnerView), nameof(CanSample)));
        }

        // Unity still calls LateUpdate on pause. A zero-length sample never
        // ages out while paused and can leave an invalid rate on the next lase.
        static bool CanSample(FireControlSystem __instance)
        {
            var view = active;
            if (view == null || !view.trackingSession || !object.ReferenceEquals(view.fcs, __instance))
                return true;
            float dt = Time.deltaTime;
            return dt > 0f && dt < __instance.TraverseBufferSeconds;
        }

        internal GunnerView(Vehicle owner, CameraSlot day, FireControlSystem fcs, WeaponSystem gun, WeaponSystem pkt)
        {
            this.owner = owner;
            this.day = day;
            this.fcs = fcs;
            this.gun = gun;
            this.pkt = pkt;
            night = day.LinkedNightSight;
            if (displaced)
                return;
            foreach (var item in owner.WeaponsManager.Weapons)
                if (item != null && item.Weapon == pkt && item.FCS == fcs)
                {
                    coax = item;
                    break;
                }

            rangefinder = new GameObject("1985 sight rangefinder").transform;
            rangefinder.SetParent(day.transform, false);
            if (gun.GuidanceUnit)
                gun.GuidanceUnit.AimElement = rangefinder;
        }

        // The stock shared tables assume the default air density and quantize
        // the last integration step. Leave those tables intact for every
        // other vehicle and use the game's own computer at scene conditions.
        float Elevation(AmmoType ammo, float distance)
        {
            float air = WorldEnvironmentManager.AirDensity;
            float temp = WorldEnvironmentManager.AmmoTempFahrenheit;
            if (!(air > 0f))
                return BallisticComputerRepository.Instance.GetSuperelevation(ammo, distance);
            if (Mathf.Abs(density - air) > .002f || Mathf.Abs(temperature - temp) > .5f)
            {
                tables.Clear();
                density = air;
                temperature = temp;
            }

            if (!tables.TryGetValue(ammo, out var table))
            {
                table = new BallisticComputer
                {
                    AirDensity = air,
                    SimTimeStep = .004f,
                    FineElevationStep = .025f,
                    MaxFineElevation = 1.5f,
                    ElevationStep = .1f,
                    MaxElevation = 4f
                };
                table.SetAmmoType(ammo);
                tables.Add(ammo, table);
            }

            if (table.AllSimPoints.Count < 2 || distance > table.AllSimPoints[table.AllSimPoints.Count - 1].ImpactDistance)
                return BallisticComputerRepository.Instance.GetSuperelevation(ammo, distance);
            return table.GetSuperelevation(distance);
        }

        // Only override the native return value for the current player's own
        // shared T-72B FCS. The stock vector uses weapon zero for every muzzle.
        static void CorrectVector(FireControlSystem __instance, bool __0, ref Vector3 __result)
        {
            var view = active;
            if (view == null || view.fcs != __instance || !view.pupil || __instance.FcsFault || !__instance.StabsActive || __instance.CurrentStabMode != StabilizationMode.Vector)
                return;
            var selected = __instance.CurrentWeaponSystem;
            if (!selected || (selected != view.gun && selected != view.pkt) || !selected.MuzzleIdentity)
                return;
            var ammo = selected.CurrentAmmoType;
            if (ammo == null || ammo.Guidance != AmmoType.GuidanceType.Unguided)
                return;
            Vector3 sightLine = __instance.DistanceVectorToImpactPoint(__0);
            if (__instance.CurrentRange < 20f)
            {
                __result = sightLine;
                return;
            }

            var eyeToMuzzle = selected.MuzzleIdentity.position - view.pupil.transform.position;
            Vector3 fromMuzzle = sightLine - eyeToMuzzle;
            float distance = fromMuzzle.magnitude;
            float elevation = view.Elevation(ammo, distance);
            if (float.IsNaN(elevation) || float.IsInfinity(elevation))
                return;
            __result = fromMuzzle + Vector3.up * (distance * Mathf.Tan(elevation * Mathf.Deg2Rad));
        }

        void AlignLaser()
        {
            if (!pupil || !rangefinder)
                return;
            var t = pupil.transform;
            rangefinder.SetPositionAndRotation(t.position, t.rotation);
        }

        // The two models share their 1A40 / PKT controller with the game.
        // Leave its range, time window, target selection and input handling intact.
        void BeginTracking()
        {
            if (tracking == null || horizontal == null)
                return;

            wasTracking = tracking(fcs);
            wasHorizontal = horizontal(fcs);
            wasRecording = fcs.RecordTraverseRateBuffer;
            wasDynamic = fcs.DynamicLead;
            wasLeading = fcs.SuperleadWeapon;
            wasInertial = fcs.InertialCompensation;
            trackingSession = true;
            horizontal(fcs) = true;
            fcs.DynamicLead = true;
            fcs.InertialCompensation = false;
            ClearTracking();
        }

        void ClearTracking()
        {
            // DumpLead() also toggles Delta-D. Keep that action for the player.
            tracking(fcs) = false;
            fcs.ZeroOutLead();
            if (!displaced)
                fcs.SuperleadWeapon = false;
        }

        static void ManualRange(FireControlSystem __instance)
        {
            var view = active;
            if (view != null && view.trackingSession && view.fcs == __instance)
                view.ClearTracking();
        }

        bool UpdateTracking(WeaponSystem selected, bool compensate)
        {
            if (!trackingSession)
                return false;

            var ammo = selected.CurrentAmmoType;
            bool eligible = compensate && !fcs.IsInManualMode && ammo != null &&
                ammo.Guidance == AmmoType.GuidanceType.Unguided && !ammo.NoLeadCompensation;
            bool reset = trackedAmmo != ammo || fcs.RecordTraverseRateBuffer != eligible;
            if (reset)
            {
                trackedAmmo = ammo;
                fcs.RecordTraverseRateBuffer = eligible;
                ClearTracking();
            }

            // GHPC engages on a successful lase, and disengages on Dump Lead.
            // A stored range by itself must not re-enable automatic lead.
            // The short-range sight alignment below 20 m is independent of
            // GHPC's range validity. Keep tracking at any accepted distance.
            bool lead = eligible && !fcs.RangeInvalid && fcs.CurrentRange > 0f && tracking(fcs);
            // The lateral-only path uses the mount goal in FollowGun.
            if (displaced)
            {
                if (!eligible || fcs.RangeInvalid)
                {
                    if (tracking(fcs))
                        ClearTracking();
                }
                return reset;
            }
            if (lead == fcs.SuperleadWeapon)
                return reset;
            fcs.SuperleadWeapon = lead;
            return true;
        }

        void EndTracking()
        {
            if (!trackingSession)
                return;
            trackingSession = false;
            trackedAmmo = null;
            fcs.ZeroOutLead();
            if (!displaced)
                fcs.SuperleadWeapon = wasLeading;
            fcs.DynamicLead = wasDynamic;
            fcs.RecordTraverseRateBuffer = wasRecording;
            fcs.InertialCompensation = wasInertial;
            horizontal(fcs) = wasHorizontal;
            tracking(fcs) = wasTracking;
        }

        // The LaserFired event runs before GHPC accepts/rejects the new
        // range. Only EngageLead on a hit may arm the next sample window.
        void BeginLase()
        {
            if (trackingSession)
            {
                FollowNightSight();
                tracking(fcs) = false;
            }
        }

        bool CanDisplace()
        {
            return fcs.StabsActive && fcs.CurrentStabMode == StabilizationMode.Vector &&
                !fcs.FcsFault && !fcs.SuperleadWeapon && !fcs.SuperelevateWeapon && fcs.CurrentWeaponSystem == weapon &&
                weapon.CurrentAmmoType == fcs.CurrentAmmoType && fcs.LaserOrigin && fcs.MaxLaserRange > 0f &&
                (!fcs.LaserComponent || !fcs.LaserComponent.IsDestroyed);
        }

        bool holding, priorWeaponControl;

        // On this donor SuperelevateWeapon would also add drop to the gun,
        // duplicating the moving vertical scale. Drive just the native
        // horizontal mount goal after GHPC samples manual tracking. Keep the
        // sight vector, fire gate, laser origin and stabilizer limits intact.
        static void FollowGun(FireControlSystem __instance)
        {
            var view = active;
            if (view != null && view.displaced && view.fcs == __instance)
                view.ApplyTraverse();
        }

        // The stock emitter is a child of the day slot. Its optic stops
        // updating when the player switches to the intensifier. Keep that
        // parent on the active sight line so both the real ray and the ring
        // retain the original per-vehicle zero. Never move the emitter itself.
        void FollowNightSight()
        {
            if (holding && night && day && CameraSlot.ActiveInstance == night &&
                fcs.LaserOrigin && fcs.LaserOrigin.parent == day.transform)
                day.transform.rotation = night.transform.rotation;
        }

        void ApplyTraverse()
        {
            var player = PlayerInput.Instance;
            if (!player || player.CurrentPlayerUnit != owner || player.CurrentPlayerWeapon?.Weapon != gun ||
                AarController.InAar || !trackingSession || !weapon || weapon != gun || !CanDisplace() ||
                !fcs.RecordTraverseRateBuffer || !tracking(fcs) || fcs.RangeInvalid ||
                fcs.IsInManualMode || !(fcs.CurrentRange > 0f) || !fcs.DynamicLead ||
                fcs.CurrentAmmoType == null || fcs.CurrentAmmoType != trackedAmmo)
            {
                ReleaseTraverse();
                return;
            }
            if (Time.deltaTime <= 0f)
                return;
            if (!holding)
            {
                holding = true;
                priorWeaponControl = fcs.WeaponAuthoritative;
                fcs.WeaponAuthoritative = false;
                daytime?.Enable(true);
                nighttime?.Enable(true);
            }

            Vector3 aim = fcs.DistanceVectorToImpactPoint(true);
            if (aim.sqrMagnitude > 0f && !float.IsInfinity(aim.sqrMagnitude))
            {
                foreach (var mount in fcs.Mounts)
                    if (mount != null)
                        mount.SetAimVector(aim, true, true);
            }
        }

        void ReleaseTraverse()
        {
            if (!holding)
                return;
            holding = false;
            fcs.WeaponAuthoritative = priorWeaponControl;
            daytime?.Enable(false);
            nighttime?.Enable(false);
            if (!fcs.FcsFault && fcs.StabsActive && fcs.CurrentStabMode == StabilizationMode.Vector)
                fcs.AdjustAimByDegrees(0f, 0f, true);
        }

        internal void Step()
        {
            var input = PlayerInput.Instance;
            var next = input && input.CurrentPlayerUnit == owner ? input.CurrentPlayerWeapon?.Weapon : null;
            if (!fcs || !next || (next != gun && next != pkt) || AarController.InAar)
            {
                Suspend();
                return;
            }

            if (displaced)
            {
                if (active != this)
                {
                    active?.Suspend();
                    active = this;
                    BeginTracking();
                    fcs.LaserFired += BeginLase;
                }
                if (daytime == null && day.PairedOptic)
                    daytime = new OpticSetup(day);
                if (nighttime == null && night && night.PairedOptic)
                    nighttime = new OpticSetup(night);
                bool selection = weapon != next;
                weapon = next;
                if (selection && trackingSession)
                    ClearTracking();
                UpdateTracking(next, next == gun && CanDisplace());
                if (holding && (!trackingSession || !tracking(fcs) || !fcs.RecordTraverseRateBuffer))
                    ReleaseTraverse();
                FollowNightSight();
                return;
            }

            var slot = CameraSlot.ActiveInstance;
            var eye = night && slot == night ? night : slot == day || !pupil ? day : pupil;
            bool changed = active != this || pupil != eye || weapon != next;
            pupil = eye;
            weapon = next;
            if (active != this)
            {
                active?.Suspend();
                active = this;
                priorSuper = fcs.SuperelevateWeapon;
                BeginTracking();
                originalLaser = fcs.LaserOrigin;
                originalGate = fcs.FireGateOverrideTransform;
                if (coax != null)
                {
                    priorExclusion = coax.ExcludeFromFcsUpdates;
                    coax.ExcludeFromFcsUpdates = false;
                }

                fcs.LaserOrigin = rangefinder;
                fcs.LaserFired += AlignLaser;
            }

            // Slots register their optics in Start, after the model has loaded.
            if (daytime == null && day.PairedOptic)
            {
                daytime = new OpticSetup(day);
                daytime.Enable(true);
            }

            if (nighttime == null && night && night.PairedOptic)
            {
                nighttime = new OpticSetup(night);
                nighttime.Enable(true);
            }

            AlignLaser();
            bool compensate = fcs.StabsActive && fcs.CurrentStabMode == StabilizationMode.Vector && !fcs.FcsFault;
            // Keep the factory elevation interlock, limits and tolerance. Use
            // GHPC's mount goal for the compensated gun instead of the GPS axis.
            fcs.FireGateOverrideTransform = compensate && fcs.CurrentRange >= 20f ? null : originalGate;
            if (fcs.SuperelevateWeapon != compensate)
            {
                fcs.SuperelevateWeapon = compensate;
                changed = true;
            }

            changed |= UpdateTracking(next, compensate);
            if (fcs.CurrentWeaponSystem != next)
                fcs.SetWeaponSystem(next);
            else if (changed && compensate)
                fcs.AdjustAimByDegrees(0f, 0f, true);
        }

        internal void Suspend()
        {
            if (active != this)
                return;
            active = null;
            pupil = null;
            weapon = null;
            if (displaced && fcs)
                ReleaseTraverse();
            if (coax != null)
                coax.ExcludeFromFcsUpdates = priorExclusion;
            if (!displaced)
            {
                daytime?.Enable(false);
                nighttime?.Enable(false);
            }
            daytime = nighttime = null;
            if (!fcs)
                return;
            EndTracking();
            if (displaced)
            {
                fcs.LaserFired -= BeginLase;
                return;
            }
            fcs.LaserFired -= AlignLaser;
            if (fcs.LaserOrigin == rangefinder)
                fcs.LaserOrigin = originalLaser;
            fcs.FireGateOverrideTransform = originalGate;
            fcs.SuperelevateWeapon = priorSuper;
        }

        internal void Release()
        {
            Suspend();
            if (rangefinder)
                Object.Destroy(rangefinder.gameObject);
        }
    }
}
