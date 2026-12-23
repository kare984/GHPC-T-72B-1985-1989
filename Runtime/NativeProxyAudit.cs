using System.Collections.Generic;
using GHPC.PhysicsHelpers;
using GHPC.Utility;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace T72B1985Mod
{
    // Read-only ownership inventory, not a damage model. Do not remove a
    // template proxy until it has a tested replacement. Never touch a peer unit.
    internal sealed class NativeProxyAudit
    {
        readonly Vehicle owner;
        readonly Transform art;
        readonly HashSet<Collider> seen = new HashSet<Collider>();
        readonly HashSet<Collider> current = new HashSet<Collider>();
        readonly List<Collider> buffer = new List<Collider>();
        readonly List<RaycastColliderGroup> groups = new List<RaycastColliderGroup>();
        static readonly System.Reflection.FieldInfo groupMembers = AccessTools.Field(typeof(RaycastColliderGroup), "childColliders");
        string last;
        internal NativeProxyAudit(Vehicle vehicle, Transform replacement)
        {
            owner = vehicle;
            art = replacement;
        }

        bool Peer(Collider c)
        {
            if (!c)
                return false;
            var v = c.GetComponentInParent<Vehicle>(true);
            return v && v != owner;
        }

        bool NativeRaycast(Collider c) => c && c.gameObject.layer == CodeUtils.LAYER_INDEX_RAYCAST_ONLY && !c.transform.IsChildOf(art) && !Peer(c);
        internal void Scan(int maskedAmmo)
        {
            if (!owner || !art)
                return;
            current.Clear();
            buffer.Clear();
            groups.Clear();
            owner.GetComponentsInChildren(true, buffer);
            int other = 0;
            foreach (var c in buffer)
            {
                if (!c || c.transform.IsChildOf(art) || Peer(c))
                    continue;
                if (NativeRaycast(c))
                    current.Add(c);
                else
                    ++other;
            }

            owner.GetComponentsInChildren(true, groups);
            foreach (var group in groups)
            {
                if (!group || group.transform.IsChildOf(art) || group.GetComponentInParent<Vehicle>(true) != owner)
                    continue;
                if (groupMembers?.GetValue(group)is List<Collider> members)
                    foreach (var c in members)
                        if (NativeRaycast(c))
                            current.Add(c);
            }

            seen.RemoveWhere(c => !NativeRaycast(c));
            seen.UnionWith(current);
            int detached = 0;
            foreach (var c in seen)
                if (!c.transform.IsChildOf(owner.transform))
                    ++detached;
            buffer.Clear();
            art.GetComponentsInChildren(true, buffer);
            int own = 0;
            foreach (var c in buffer)
                if (c && c.gameObject.layer == CodeUtils.LAYER_INDEX_RAYCAST_ONLY)
                    ++own;
            // Aggregate counts only, no coordinates or component vulnerabilities.
            // The game's raycast layer may be temporarily disabled by the engine.
            var report = "templateObserved=" + current.Count + " detachedSeen=" + detached + " replacementRaycast=" + own + " nativeOtherColliders=" + other + " ammoMasked=" + maskedAmmo + " readOnly=True";
            if (report != last)
            {
                last = report;
                MelonLogger.Msg("[T72B1985] native proxy audit " + report);
            }
        }
    }
}
