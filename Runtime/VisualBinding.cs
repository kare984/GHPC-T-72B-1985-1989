using System;
using System.Collections.Generic;
using System.IO;
using GHPC;
using GHPC.Vehicle;
using MelonLoader;
using NWH.WheelController3D;
using UnityEngine;

namespace T72B1985Mod
{
    [DefaultExecutionOrder(1000)]
    internal sealed class VisualBinding : MonoBehaviour
    {
        struct Original
        {
            public Renderer value;
            public bool enabled, off;
            public void Restore()
            {
                if (value == null)
                    return;
                value.enabled = enabled;
                value.forceRenderingOff = off;
            }
        }

        readonly List<Original> hidden = new List<Original>();
        readonly List<Renderer> scan = new List<Renderer>();
        readonly HashSet<Renderer> found = new HashSet<Renderer>();
        Vehicle vehicle;
        GameObject model;
        CompositeView inspection;
        Transform nativeTurret, nativeGun;
        UpperMotion upper;
        GroundFit fit;
        EffectBinding fx;
        StationBinding stations;
        internal bool UsesScope(GHPC.Camera.CameraSlot slot, IUnit current) => ready && vehicle && ReferenceEquals(vehicle, current) && stations != null && stations.Uses(slot);
        VehicleLights lights;
        SmokeTubes smoke;
        SeasonNet net;
        void Dress()
        {
            bool hidden = (inspection && inspection.Inspecting) || AarController.ShowXray || AarController.InAar;
            smoke?.Step(hidden);
            net?.Step(hidden);
        }

        FuelBinding fuel;
        CaseVisual caseVisual;
        AmmoInspectionMask ammoMask;
        NativeProxyAudit proxyAudit;
        NativeHitMask nativeHits;
        GameHitBinding gameHits;
        float lastRigSample, maxArticulation, maxSwing, maxDrift, maxLamp;
        int samples;
        RunningGear left, right;
        float started, nextScan;
        bool scheduled;
        static int lastAuditFrame = -1;
        bool TimeForReview()
        {
            if (Time.unscaledTime < nextScan) return false;
            if (Time.unscaledTime - started < 4f) return true;
            if (lastAuditFrame == Time.frameCount) return false;
            lastAuditFrame = Time.frameCount;
            return true;
        }
        bool ready, reported, rolled, flexed, turned, pitched;
        int inspectionRendererCount = -1;
        int detachedCount = -1;
        float firstYaw, firstPitch;
        TurretSeparation separation;
        string driver = "rig";
        internal NativeHitMask HitMask => nativeHits;
        public int NativeCount => hidden.Count;

        public void Initialize(Vehicle owner, GameObject root, Transform t, Transform g, ExteriorRig rig)
        {
            vehicle = owner;
            model = root;
            nativeTurret = t;
            nativeGun = g;
            inspection = root.GetComponent<CompositeView>();
            upper = new UpperMotion(rig);
            fit = new GroundFit(owner.transform, rig.root);
            left = new RunningGear(rig, "l");
            right = new RunningGear(rig, "r");
            caseVisual = new CaseVisual(owner, rig);
            ammoMask = new AmmoInspectionMask(owner, root.transform);
            proxyAudit = new NativeProxyAudit(owner, root.transform);
            fuel = new FuelBinding(owner, inspection);
            nativeHits = new NativeHitMask(owner, root.transform, ammoMask)
            {
                Fuel = fuel
            };
            MelonLogger.Msg("[" + rig.Variant.Key + "] rigid armature bones=" + rig.Count + " meshes=" + rig.Variant.MeshCount);
            started = Time.unscaledTime;
            stations = new StationBinding(vehicle, rig, this);
            Refresh();
            if (hidden.Count == 0)
                throw new InvalidOperationException("No native exterior found");
            HideOriginals();
            NativeInspection.Step(inspection);
            Pose(true);
            gameHits = new GameHitBinding(owner, inspection);
            caseVisual.Step();
            fx = new EffectBinding(vehicle, rig);
            fx.Step();
            lights = new VehicleLights(vehicle, rig, inspection);
            lights.Step();
            smoke = new SmokeTubes(vehicle, rig);
            net = new SeasonNet(rig);
            Dress();
            stations.Step();
            RoofStation.Attach(vehicle, rig["bone_mg_aa_h_01"].joint, rig["bone_mg_aa_v_01"].joint, rig["emtr_mg_aa_flame_01"].joint, "NSVT", "roll_11", "roll_12");
            foreach (var part in owner.GetComponentsInChildren<GHPC.Effects.DetachableParent>(true))
                if (part.Transform == nativeTurret && nativeTurret != null)
                {
                    separation = new TurretSeparation(owner, part, rig);
                    break;
                }
            ready = true;
        }

        bool Owned(Transform t) => t != null && t.IsChildOf(transform) && !t.IsChildOf(model.transform) && t.GetComponentInParent<Vehicle>(true) == vehicle;
        bool SetDriver(Transform t, Transform g, string kind)
        {
            if (!Owned(t) || !Owned(g) || t == g)
                return false;
            nativeTurret = t;
            nativeGun = g;
            driver = kind;
            return true;
        }

        void ResolvePivots()
        {
            var scripts = transform.Find("---TURRET SCRIPTS---");
            var primary = scripts == null ? null : scripts.GetComponent<AimablePlatform>();
            if (primary != null && primary.Transform != null && SetDriver(primary.Transform, primary.Transform.Find("GUN"), "primary"))
                return;
            foreach (var p in vehicle.GetComponentsInChildren<AimablePlatform>(true))
            {
                if (p == null || p.Transform == null || !p.isActiveAndEnabled)
                    continue;
                if (p.Transform.name == "TURRET" && SetDriver(p.Transform, p.Transform.Find("GUN"), "platform"))
                    return;
            }

            foreach (var s in vehicle.GetComponentsInChildren<SlewableTurret>(true))
            {
                if (s == null || s.Turret == null || s.Gun == null || s.Turret.name != "TURRET")
                    continue;
                if (SetDriver(s.Turret.transform, s.Gun.transform, "slew"))
                    return;
            }
        }

        void Refresh()
        {
            float now = Time.unscaledTime;
            nextScan = now + (now - started < 4f ? .25f : 1.5f);
            if (now - started >= 4f && !scheduled)
            {
                // Phase the periodic audit across packs and instances. Never delay
                // the initial binding, spawn events, hit or camera updates.
                scheduled = true;
                nextScan = now + .25f + .31f * 1 + (Mathf.Abs(vehicle.GetInstanceID()) % 13) * .021f;
            }
            if (!reported || nativeTurret == null || nativeGun == null || driver == "rig")
                ResolvePivots();
            caseVisual.Refresh();
            if (!reported || left.SourceCount < 6 || right.SourceCount < 6)
            {
                var wheels = vehicle.GetComponentsInChildren<WheelController>(true);
                left.Bind(wheels, vehicle);
                right.Bind(wheels, vehicle);
            }

            // Reconcile delayed attachments and LOD renderers on this vehicle only.
            // Never suppress an effect renderer, world label, other unit or our own exterior.
            found.Clear();
            vehicle.GetComponentsInChildren<Renderer>(true, scan);
            foreach (var r in scan)
            {
                if (r == null || (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) || r.gameObject.layer == 5 || !Owned(r.transform))
                    continue;
                if (r is MeshRenderer && r.GetComponent<MeshFilter>() == null)
                    continue;
                found.Add(r);
            }

            // AarVisual/AarModel can re-enable native crew markers and internal
            // components. Track their explicit renderers even on special layers.
            var interior = NativeInspection.Collect(vehicle, model.transform);
            found.UnionWith(interior);
            // This is the camera's original periscope bezel, not retired hull
            // geometry. CameraSlot.ExclusiveItems controls its active state.
            if (stations != null && stations.Bezel)
                found.Remove(stations.Bezel);
            var ammoCurrent = ammoMask?.Collect();
            if (ammoCurrent != null)
            {
                found.RemoveWhere(r => ammoCurrent.ContainsKey(r) || AmmoInspectionMask.IsAmmoHierarchy(r));
                // Transfer any already captured pooled objects to slot ownership.
                for (int i = hidden.Count - 1; i >= 0; --i)
                    if (ammoCurrent.ContainsKey(hidden[i].value) || AmmoInspectionMask.IsAmmoHierarchy(hidden[i].value))
                    {
                        hidden[i].Restore();
                        hidden.RemoveAt(i);
                    }
            }

            if (inspectionRendererCount != interior.Count)
            {
                inspectionRendererCount = interior.Count;
                MelonLogger.Msg("[T72B1985] native inspection renderers tracked=" + inspectionRendererCount);
            }

            ReconcileHidden(found);
            if (ammoCurrent != null)
                ammoMask.Refresh(ammoCurrent);
            nativeHits?.Refresh();
            proxyAudit?.Scan(ammoMask?.HitCount ?? 0);
            scan.Clear();
            found.Clear();
        }

        void ReconcileHidden(HashSet<Renderer> current)
        {
            int detached = 0;
            for (int i = hidden.Count - 1; i >= 0; --i)
            {
                var original = hidden[i];
                if (original.value != null && current.Remove(original.value))
                    continue;
                if (NativeInspection.KeepDetached(vehicle, model.transform, original.value))
                {
                    detached++;
                    continue;
                }

                original.Restore();
                hidden.RemoveAt(i);
            }

            if (detachedCount != detached)
            {
                detachedCount = detached;
                MelonLogger.Msg("[T72B1985] native detached renderers retained=" + detached);
            }

            foreach (var r in current)
                hidden.Add(new Original { value = r, enabled = r.enabled, off = r.forceRenderingOff });
        }

        void HideOriginals()
        {
            foreach (var old in hidden)
            {
                var r = old.value;
                if (r == null)
                    continue;
                NativeInspection.Suppress(r);
            }
        }

        void Pose(bool initial)
        {
            if (separation?.InFlight == true || nativeTurret == null || nativeGun == null)
                return;
            float yaw = nativeTurret.localEulerAngles.y;
            float pitch = nativeGun.localEulerAngles.x;
            upper.Step(yaw, nativeGun.forward, initial ? 0f : Time.deltaTime);
            if (initial)
            {
                firstYaw = yaw;
                firstPitch = pitch;
                return;
            }

            if (!turned && Mathf.Abs(Mathf.DeltaAngle(firstYaw, yaw)) > .5f)
            {
                turned = true;
                MelonLogger.Msg("[T72B1985] visual yaw changed, driver=" + driver);
            }

            if (!pitched && Mathf.Abs(Mathf.DeltaAngle(firstPitch, pitch)) > .5f)
            {
                pitched = true;
                MelonLogger.Msg("[T72B1985] visual pitch changed, driver=" + driver);
            }
        }

        internal void BeforeRoundBatch()
        {
            if (!ready || gameHits == null || !model || !vehicle) return;
            if (separation?.InFlight != true && nativeTurret && nativeGun)
                upper.PoseWeapon(nativeTurret.localEulerAngles.y, nativeGun.forward);
            gameHits.SyncBodies();
        }

        internal void BeforeFire()
        {
            if (!ready || separation?.InFlight == true || !isActiveAndEnabled || !nativeTurret || !nativeGun || !model || !vehicle)
                return;
            upper.PoseWeapon(nativeTurret.localEulerAngles.y, nativeGun.forward);
            stations?.Align();
        }

        void LateUpdate()
        {
            if (!ready)
                return;
            if (model == null || vehicle == null)
            {
                Destroy(this);
                return;
            }

            try
            {
                separation?.Sync();
                if (TimeForReview())
                    Refresh();
                HideOriginals();
                ammoMask?.Step();
                nativeHits?.Step();
                NativeInspection.Step(inspection);
                fit.Step(left, right, Time.deltaTime);
                left.UpdateHits(gameHits);
                right.UpdateHits(gameHits);
                Pose(false);
                separation?.RecordPose();
                stations?.Step();
                fuel?.Step();
                gameHits?.StepInterior(nativeHits);
                gameHits?.Step();
                caseVisual.Step();
                fx.Step();
                lights?.Step();
                Dress();
                maxArticulation = Mathf.Max(maxArticulation, Mathf.Max(left.TravelRange, right.TravelRange));
                maxSwing = Mathf.Max(maxSwing, upper.Swing);
                maxDrift = Mathf.Max(maxDrift, upper.RingDrift);
                maxLamp = Mathf.Max(maxLamp, upper.LightError);
                if (Time.unscaledTime - started > 2f && samples < 12 && Time.unscaledTime - lastRigSample > (samples < 3 ? 2f : 10f))
                {
                    lastRigSample = Time.unscaledTime;
                    ++samples;
                    MelonLogger.Msg(string.Format(System.Globalization.CultureInfo.InvariantCulture, "[T72B1985] contact samples={0} rootY={1:F4} maxResidualMm={2:F1} spanMm={3:F1} peakSpanMm={4:F1} ringDrift={5:F6} lampDeg={6:F3} swayDeg={7:F2}", fit.Samples, fit.Offset, 1000f * Mathf.Max(left.WorstGap, right.WorstGap), 1000f * Mathf.Max(left.TravelRange, right.TravelRange), 1000f * maxArticulation, maxDrift, maxLamp, maxSwing));
                }

                if (!reported && Time.unscaledTime - started >= 2f && (!inspection || !inspection.Inspecting))
                {
                    int visible = 0, active = 0;
                    foreach (var r in hidden)
                        if (r.value != null && r.value.enabled && !r.value.forceRenderingOff)
                            visible++;
                    foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                        if (r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy)
                            active++;
                    MelonLogger.Msg("[T72B1985] visual check suppressed=" + NativeCount + " nativeRemaining=" + visible + " customActive=" + active + " driver=" + driver + " wheels=22 tracks=2 sources=" + left.SourceCount + "/" + right.SourceCount);
                    reported = true;
                }

                if (!rolled && (left.Moved || right.Moved))
                {
                    rolled = true;
                    MelonLogger.Msg("[T72B1985] wheel rotation and track UV changed");
                }

                if (!flexed && (left.Flexed || right.Flexed))
                {
                    flexed = true;
                    MelonLogger.Msg("[T72B1985] suspension and track vertices changed");
                }
            }
            catch (Exception ex)
            {
                ready = false;
                MelonLogger.Error("[T72B1985] visual update failed: " + ex);
                Destroy(this);
            }
        }

        // The holders live outside the vehicle hierarchy. Park them too if a
        // scene deactivates the vehicle, without resetting spent boxes.
        void OnDisable()
        {
            lights?.Suspend();
            stations?.Suspend();
            gameHits?.Suspend();
        }

        void OnEnable()
        {
            if (ready)
            {
                gameHits?.Resume();
                stations?.Step();
                lights?.Step();
            }
        }

        void OnDestroy()
        {
            ready = false;
            separation?.Dispose();
            stations?.Release();
            lights?.Release();
            smoke?.Release();
            fuel?.Release();
            foreach (var original in hidden)
                original.Restore();
            hidden.Clear();
            gameHits?.Release();
            nativeHits?.Release();
            ammoMask?.Release();
            caseVisual?.Release();
            fx?.Release();
            left?.Release();
            right?.Release();
            if (model != null)
                Destroy(model);
        }
    }
}
