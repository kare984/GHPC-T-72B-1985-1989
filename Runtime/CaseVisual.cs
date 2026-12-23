using System;
using System.Collections.Generic;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;
using Feed = GHPC.Weapons.AmmoFeed;

namespace T72B1985Mod
{
    // Mirror GHPC's visual animation on the supplied rigid bone. The cover and
    // the visual origin are siblings, so opening the lid cannot drag the origin.
    internal sealed class CaseVisual
    {
        readonly Vehicle owner;
        readonly ExteriorRig.Node lid;
        readonly Transform marker, model;
        readonly Dictionary<Feed.ReloadStage, Transform> stages = new Dictionary<Feed.ReloadStage, Transform>();
        readonly Dictionary<MainGun, Transform> legacy = new Dictionary<MainGun, Transform>();
        readonly List<Feed> feeds = new List<Feed>();
        readonly List<AnimatedPart> channels = new List<AnimatedPart>();
        readonly List<MainGun> oldChannels = new List<MainGun>();
        AnimatedPart source;
        int lastCount = -1;
        bool lastDriver, opened, closed;
        float peak;
        public CaseVisual(Vehicle vehicle, ExteriorRig rig)
        {
            owner = vehicle;
            model = rig.root;
            lid = rig["hatch_07"];
            marker = rig["emtr_shell"].joint;
            if (lid.joint.parent != marker.parent || marker.parent != rig["bone_turret"].joint || rig.Mesh("hatch_07").parent != lid.joint)
                throw new InvalidOperationException("Unexpected case visual hierarchy");
        }

        bool Owned(Component item)
        {
            return item != null && !item.transform.IsChildOf(model) && item.GetComponentInParent<Vehicle>(true) == owner;
        }

        static bool Named(Transform t)
        {
            return t != null && string.Equals(t.name, "Ejector", StringComparison.OrdinalIgnoreCase);
        }

        static bool IsCover(AnimatedPart part)
        {
            return Named(part.transform) || Named(part.Transform) || (part.StartTransform != null && Named(part.StartTransform.parent)) || (part.EndTransform != null && Named(part.EndTransform.parent));
        }

        void Inspect(Feed.ReloadStage[] entries)
        {
            if (entries == null)
                return;
            foreach (var e in entries)
            {
                if (e == null || e.EjectedPrefab == null || e.EjectionForward == null)
                    continue;
                if (e.EjectionForward == marker)
                    continue;
                // Only a scene reference owned by this vehicle can be replaced.
                // Reject shared prefab assets, other vehicles and unrelated effects.
                if (!Owned(e.EjectionForward))
                    continue;
                stages[e] = e.EjectionForward;
                e.EjectionForward = marker;
            }
        }

        public void Refresh()
        {
            owner.GetComponentsInChildren<AnimatedPart>(true, channels);
            source = null;
            foreach (var p in channels)
            {
                if (!Owned(p) || !IsCover(p))
                    continue;
                source = p;
                if (p.isActiveAndEnabled)
                    break;
            }

            owner.GetComponentsInChildren<Feed>(true, feeds);
            foreach (var f in feeds)
            {
                if (!Owned(f))
                    continue;
                Inspect(f.RoundCycleStages);
                Inspect(f.ClipReloadStages);
            }

            owner.GetComponentsInChildren<MainGun>(true, oldChannels);
            foreach (var p in oldChannels)
            {
                if (!Owned(p))
                    continue;
                if (source == null && Owned(p.EjectionHatch))
                    source = p.EjectionHatch;
                if (p.EjectedCasePrefab == null || p.EjectedCaseSpawnPoint == marker || !Owned(p.EjectedCaseSpawnPoint))
                    continue;
                legacy[p] = p.EjectedCaseSpawnPoint;
                p.EjectedCaseSpawnPoint = marker;
            }

            int bound = 0;
            foreach (var pair in stages)
                if (pair.Key.EjectionForward == marker)
                    bound++;
            foreach (var pair in legacy)
                if (pair.Key != null && pair.Key.EjectedCaseSpawnPoint == marker)
                    bound++;
            if (bound != lastCount || lastDriver != (source != null))
            {
                lastCount = bound;
                lastDriver = source != null;
                MelonLogger.Msg("[T72B1985] case visual marker=emtr_shell origins=" + bound + " bone=hatch_07 driver=" + (source == null ? "pending" : source.name));
            }
        }

        public void Step()
        {
            float amount = source == null ? 0f : source.Openness;
            float angle = CoverPose.Degrees(amount);
            lid.Pose(Quaternion.AngleAxis(angle, Vector3.forward));
            peak = Mathf.Max(peak, -angle);
            if (!opened && amount > .8f)
            {
                opened = true;
                MelonLogger.Msg("[T72B1985] cover opened bone=hatch_07 origins=" + lastCount);
            }

            if (opened && !closed && amount < .001f)
            {
                closed = true;
                MelonLogger.Msg("[T72B1985] cover returned to rest peak=" + peak.ToString("F1"));
            }
        }

        public void Release()
        {
            foreach (var pair in stages)
                if (pair.Key.EjectionForward == marker)
                    pair.Key.EjectionForward = pair.Value;
            foreach (var pair in legacy)
                if (pair.Key != null && pair.Key.EjectedCaseSpawnPoint == marker)
                    pair.Key.EjectedCaseSpawnPoint = pair.Value;
            stages.Clear();
            legacy.Clear();
            if (lid.joint != null)
                lid.Pose(Quaternion.identity);
        }
    }
}
