using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Camera;
using GHPC.Equipment.Optics;
using GHPC.Player;
using GHPC.Vehicle;
using GHPC.Weapons;
using HarmonyLib;
using MelonLoader;
using Reticle;
using UnityEngine;

namespace T72B1985Mod
{
    // Rebind the native slots and keep the game's damage, night processing
    // and linked sight transitions.
    internal sealed class StationBinding
    {
        static readonly Dictionary<WeaponSystem, VisualBinding> owners = new Dictionary<WeaponSystem, VisualBinding>();
        static bool installed;
        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (installed)
                return;
            var method = AccessTools.Method(typeof(WeaponSystem), "Fire", new[] { typeof(IUnit) });
            if (method == null)
                throw new MissingMethodException("WeaponSystem.Fire");
            harmony.Patch(method, prefix: new HarmonyMethod(typeof(StationBinding), nameof(PrepareFire)));
            GunnerView.Install(harmony);
            ScopeRendering.Install(harmony);
            installed = true;
        }

        // A shot can precede LateUpdate. Never touch a weapon belonging to
        // the template or to any other vehicle.
        static void PrepareFire(WeaponSystem __instance)
        {
            if (owners.TryGetValue(__instance, out var binding) && binding)
                binding.BeforeFire();
        }

        sealed class Anchor
        {
            readonly Transform source, parent, target;
            readonly Vector3 offset, saved;
            internal Anchor(Transform source, Transform target, Vector3 offset)
            {
                this.source = source;
                this.target = target;
                this.offset = offset;
                parent = source.parent;
                saved = source.localPosition;
            }

            internal void Align()
            {
                if (source && target && source.parent == parent)
                    source.position = target.TransformPoint(offset);
            }

            internal void Restore()
            {
                if (source && source.parent == parent)
                    source.localPosition = saved;
            }
        }

        readonly List<Anchor> anchors = new List<Anchor>();
        readonly Vehicle owner;
        readonly VisualBinding binding;
        readonly ExteriorRig rig;
        readonly SightDisplay sight = new SightDisplay();
        readonly ReticleLight illumination = new ReticleLight();
        readonly ReticleLight nightLight = new ReticleLight();
        readonly CameraSlot day, night, window;
        internal readonly Renderer Bezel;
        readonly bool bezelOff, bezelEnabled;
        readonly UnityEngine.Rendering.ShadowCastingMode bezelShadows;
        readonly FireControlSystem fcs;
        readonly PostMeshComp[] original;
        readonly ReticleMesh rangeLamp;
        readonly bool[] enabled;
        readonly float savedFov;
        readonly float[] savedSteps;
        readonly bool savedAspect, savedZoom;
        WeaponSystem gun, pkt;
        bool gunsBound;
        GunnerView view;
        float retryAt;
        internal StationBinding(Vehicle owner, ExteriorRig rig, VisualBinding binding)
        {
            this.owner = owner;
            this.rig = rig;
            this.binding = binding;
            CameraSlot commander = null;
            foreach (var slot in owner.GetComponentsInChildren<CameraSlot>(true))
            {
                if (slot.GetComponentInParent<Vehicle>(true) != owner)
                    continue;
                switch (slot.name)
                {
                    case "TPD-K1 gunner's sight":
                        day = slot;
                        break;
                    case "Gunner's Periscope Camera":
                        window = slot;
                        break;
                    case "commander head":
                        commander = slot;
                        break;
                }
            }

            // Glass centres measured on each imported mesh. The entrance
            // pupil sits just ahead of each pane, clear of its retaining rim.
            Position(day, rig.Variant.Is89 ? new Vector3(-.487f, 1.983f, .677f) : new Vector3(-.49098f, 1.98267f, .68278f), .045f);
            // Stay on the upper-left area of the narrow pane to clear the
            // adjacent ERA. Leave the original 3-D recess, FOV and clip alone.
            Position(window, rig.Variant.Is89 ? new Vector3(-.491f, 2.164f, .068f) : new Vector3(-.52672f, 2.16653f, .03706f), .146f);
            if (window)
            {
                Transform glass = window.transform.Find("peri_basic");
                Bezel = glass ? glass.GetComponent<Renderer>() : null;
                if (Bezel)
                {
                    bezelOff = Bezel.forceRenderingOff;
                    bezelEnabled = Bezel.enabled;
                    bezelShadows = Bezel.shadowCastingMode;
                    Bezel.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            Position(commander, new Vector3(.57873f, 2.84f, -.17621f), 0f);
            night = day ? day.LinkedNightSight : null;
            if (night && night.GetComponentInParent<Vehicle>(true) == owner && night.VisionType == NightVisionType.Intensifier)
            {
                Position(night, rig.Variant.Is89 ? new Vector3(-.730f, 2.131f, .225f) : new Vector3(-.72748f, 2.12363f, .22495f), .045f);
                // Keep the linked intensifier and its own field of view.
                // Both gunner channels use our 1A40 drawing.
                if (!night.LinkedDaySight)
                    night.LinkedDaySight = day;
                night.IsLinkedNightSight = true;
            }
            else
            {
                night = null;
                MelonLogger.Warning("[T72B1985] Intensifier slot unavailable");
            }
            MelonLogger.Msg("[T72B1985] stations=" + anchors.Count + " day=" + day + " night=" + night?.VisionType + " window=" + window + " commander=" + commander);
            if (!day)
                return;
            fcs = day.GetComponent<FireControlSystem>();
            // Leave the original optic active. GHPC still updates its ready
            // lamp while the replacement drawing suppresses the old post pass.
            foreach (var reticle in day.GetComponentsInChildren<ReticleMesh>(true))
            {
                reticle.GetLight(ReticleTree.Light.Type.LaserReady, out var level);
                if (float.IsNaN(level)) continue;
                rangeLamp = reticle;
                break;
            }
            var passes = new List<PostMeshComp>(day.GetComponentsInChildren<PostMeshComp>(true));
            if (night)
                foreach (var pass in night.GetComponentsInChildren<PostMeshComp>(true))
                    if (!passes.Contains(pass))
                        passes.Add(pass);
            original = passes.ToArray();
            enabled = new bool[original.Length];
            for (int i = 0; i < original.Length; i++)
                enabled[i] = original[i].enabled;
            savedFov = day.DefaultFov;
            savedSteps = day.OtherFovs;
            savedZoom = day.AllowFreeZoom;
            savedAspect = day.fovAspect;
            if (day.FovIndex != 0)
                day.CycleZoom(false, true);
            day.AllowFreeZoom = false;
            day.DefaultFov = 6.2f;
            day.OtherFovs = Array.Empty<float>();
            day.fovAspect = false;
            if (day.IsActive)
                day.ForceUpdateFov();
        }

        void Position(CameraSlot slot, Vector3 glass, float standOff)
        {
            if (!slot)
                return;
            var node = rig["bone_turret"];
            var local = Quaternion.Inverse(node.basis) * (glass - node.pivot) + Vector3.forward * standOff;
            anchors.Add(new Anchor(slot.transform, node.joint, local));
        }

        void FindWeapons()
        {
            retryAt = Time.unscaledTime + 1f;
            foreach (var weapon in owner.GetComponentsInChildren<WeaponSystem>(true))
            {
                if (weapon.GetComponentInParent<Vehicle>(true) != owner || !weapon.MuzzleIdentity || weapon.MuzzleIdentity.GetComponentInParent<Vehicle>(true) != owner || owners.ContainsKey(weapon))
                    continue;
                string point;
                if (!gun && weapon.name == "125mm Gun 2A46M")
                {
                    gun = weapon;
                    point = "emtr_gun_flame";
                }
                else if (!pkt && weapon.name == "7.62mm Machine Gun PKT")
                {
                    pkt = weapon;
                    point = "emtr_mg_flame_01";
                }
                else
                    continue;
                owners.Add(weapon, binding);
                anchors.Add(new Anchor(weapon.MuzzleIdentity, rig[point].joint, Vector3.zero));
            }

            gunsBound = gun && pkt;
            if (gunsBound)
                MelonLogger.Msg("[T72B1985] aligned main and PKT projectile origins with the two model emitters");
        }

        internal bool Uses(CameraSlot slot) => slot == window || slot == day || (day && slot == day.LinkedNightSight);
        internal void Align()
        {
            foreach (var a in anchors)
                a.Align();
        }

        internal void Step()
        {
            if (!gunsBound && Time.unscaledTime >= retryAt)
                FindWeapons();
            Align();
            if (view == null && gunsBound && fcs && owner.WeaponsManager && owner.WeaponsManager.Weapons != null)
                view = new GunnerView(owner, day, fcs, gun, pkt);
            view?.Step();
            if (Bezel && window && window.IsActive)
            {
                if (Bezel.forceRenderingOff)
                    Bezel.forceRenderingOff = false;
                if (!Bezel.enabled)
                    Bezel.enabled = true;
            }

            var eye = CameraSlot.ActiveInstance;
            if (!eye || !day || (eye != day && eye != night))
            {
                sight.Hide();
                return;
            }

            // A post-pass reticle is drawn explicitly even when the normal
            // renderer is hidden. Suppress both channels' old passes.
            foreach (var pass in original)
                if (pass && pass.enabled)
                {
                    pass.enabled = false;
                    NativeInspection.Suppress(pass.GetComponent<Renderer>());
                }

            var input = PlayerInput.Instance;
            var cam = CameraManager.MainCam;
            if (!cam || cam.transform.parent != eye.transform || !input || input.CurrentPlayerUnit != owner || input.IsMapActive || input.SuspendCameraInputs || WorldScript.HideHud || AarController.InAar || (input.MenuController != null && input.MenuController.HasActiveMenu))
            {
                sight.Hide();
                return;
            }

            var ammo = fcs ? fcs.CurrentAmmoType : null;
            var name = ammo != null ? ammo.Name : null;
            bool displaced = PairPreferences.StockFireControl;
            float distance = !fcs ? 0f : !displaced ? fcs.CurrentRange : fcs.ForceReticleToZeroRange ? 0f : fcs.ReportedRange;
            var emitter = displaced && fcs && fcs.MaxLaserRange > 0f &&
                (!fcs.LaserComponent || !fcs.LaserComponent.IsDestroyed) ? fcs.LaserOrigin : null;
            float lamp = 1f;
            if (emitter && rangeLamp)
                rangeLamp.GetLight(ReticleTree.Light.Type.LaserReady, out lamp);
            sight.Show(cam, distance, name != null && name.IndexOf("3BM22", StringComparison.OrdinalIgnoreCase) >= 0,
                (eye == night ? nightLight : illumination).Read(eye), displaced ? ammo : null, emitter, !(lamp <= 0f));
        }

        internal void Suspend()
        {
            view?.Suspend();
            sight.Hide();
        }

        internal void Release()
        {
            view?.Release();
            sight.Release();
            if (Bezel)
            {
                Bezel.enabled = bezelEnabled;
                Bezel.forceRenderingOff = bezelOff;
                Bezel.shadowCastingMode = bezelShadows;
            }

            foreach (var weapon in new[]
            {
                gun,
                pkt
            }

            )
                if (!ReferenceEquals(weapon, null) && owners.TryGetValue(weapon, out var active) && active == binding)
                    owners.Remove(weapon);
            foreach (var a in anchors)
                a.Restore();
            if (!day)
                return;
            for (int i = 0; i < original.Length; i++)
                if (original[i])
                    original[i].enabled = enabled[i];
            day.DefaultFov = savedFov;
            day.OtherFovs = savedSteps;
            day.AllowFreeZoom = savedZoom;
            day.fovAspect = savedAspect;
            if (day.IsActive && day.gameObject.activeInHierarchy)
                day.ForceUpdateFov();
        }
    }
}
