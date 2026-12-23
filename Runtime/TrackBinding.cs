using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using GHPC;
using TrackDamage = GHPC.Equipment.DestructibleComponent;
using GHPC.Utility;
using GHPC.PhysicsHelpers;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using U = UnityEngine.Object;

namespace T72B1985Mod
{
    internal sealed partial class GameHitBinding
    {
        static readonly FieldInfo ThicknessFallback = AccessTools.Field(typeof(VariableArmor), "AverageRha");
        static readonly FieldInfo DamageParent = AccessTools.Field(typeof(TrackDamage), "_parent");
        static readonly FieldInfo DamageChildren = AccessTools.Field(typeof(TrackDamage), "_children");
        readonly Belt[] belts = new Belt[2];
        // Preserve the donor's two separate track systems. Only the new 1985
        // belt receives shots. LiveRound follows the game's component parent
        // link to the corresponding original health/repair state, once.
        TrackDamage FindTrack(bool left)
        {
            string key = left ? "left track" : "right track";
            // During spawn the raycast group can still be empty. After Start
            // the same track may only be accessible through the detached group.
            TrackDamage Resolve(VariableArmor item)
            {
                if (!item || !string.Equals(item.Name, key, StringComparison.OrdinalIgnoreCase) || item.gameObject.layer != CodeUtils.LAYER_INDEX_RAYCAST_ONLY)
                    return null;
                var damage = item.GetComponent<TrackDamage>();
                return damage && damage.Children != null ? damage : null;
            }

            foreach (var item in owner.GetComponentsInChildren<VariableArmor>(true))
                if (item && item.GetComponentInParent<GHPC.Vehicle.Vehicle>(true) == owner && Resolve(item)is TrackDamage direct)
                    return direct;
            var group = owner.GetComponent<RaycastColliderGroup>();
            var mask = owner.GetComponent<VisualBinding>().HitMask;
            if (!group || mask == null)
                return null;
            foreach (var collider in mask.Members(group))
            {
                if (!collider || Owns(collider))
                    continue;
                var item = collider.GetComponent<VariableArmor>();
                if (item && (ReferenceEquals(item.Unit, owner) || CodeUtils.GetParentUnitFollowAware(item.transform) == owner) && Resolve(item)is TrackDamage detached)
                    return detached;
            }

            return null;
        }

        void BindBelt(MeshCollider hit, ShellLibrary.Surface part)
        {
            bool left = part.name == "TrackLeft";
            var go = hit.gameObject;
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = part.mesh;
            var hidden = go.AddComponent<MeshRenderer>();
            hidden.enabled = false;
            hidden.forceRenderingOff = true;
            var armor = go.AddComponent<VariableArmor>();
            armor.CreateRenderer = false;
            armor.CopyMaterials = false;
            MaterialField.SetValue(armor, part.material);
            ThicknessFallback?.SetValue(armor, part.ke);
            armor.SetName(view.Rig.Variant.Year + " " + part.name);
            armor.Unit = owner;
            var target = FindTrack(left);
            TrackDamage link = null;
            if (target && DamageParent != null && DamageChildren != null)
            {
                link = go.AddComponent<TrackDamage>();
                link.SetName(view.Rig.Variant.Year + " " + part.name);
                DamageParent.SetValue(link, target);
                DamageChildren.SetValue(link, new List<TrackDamage>());
            }
            else
                MelonLogger.Warning("[T72B1985] Native " + part.name + " subsystem unavailable. Keeping independent track armor.");
            belts[left ? 0 : 1] = new Belt(view.Rig, left ? "l" : "r", hit, link, target);
        }

        sealed class Belt
        {
            readonly Vector3[] rest, vertices;
            readonly Motion.Blend[] weights;
            readonly float[] lastLift = new float[6], lastShift = new float[6];
            readonly MeshCollider hit;
            readonly Mesh shared;
            readonly TrackDamage link, target;
            Mesh front, back;
            MeshCollider reverse;
            internal Belt(ExteriorRig rig, string side, MeshCollider collider, TrackDamage damage, TrackDamage source)
            {
                hit = collider;
                shared = hit.sharedMesh;
                link = damage;
                target = source;
                var stations = new float[6];
                for (int j = 0; j < 6; j++)
                    stations[j] = rig["bone_wheel_" + side + "_0" + (j + 1)].pivot.z;
                var frontZ = rig["wheel_" + side + "_front"].pivot.z;
                var rearZ = rig["wheel_" + side + "_drive"].pivot.z;
                rest = shared.vertices;
                vertices = (Vector3[])rest.Clone();
                weights = new Motion.Blend[rest.Length];
                for (int i = 0; i < rest.Length; i++)
                    weights[i] = Motion.TrackBlend(rest[i].y, rest[i].z, stations, frontZ, rearZ);
            }

            internal void Initialize()
            {
                var armor = hit.GetComponent<VariableArmor>();
                reverse = CloneColliderField.GetValue(armor) as MeshCollider;
                if (!armor.enabled || !reverse || !reverse.sharedMesh || reverse.gameObject.layer == hit.gameObject.layer)
                    throw new InvalidDataException("Failed to initialize belt " + hit.name);
                // VariableArmor creates private copies for the two windings in
                // its Awake. Never deform the shared export of another vehicle.
                front = hit.GetComponent<MeshFilter>().sharedMesh;
                back = reverse.sharedMesh;
                if (!front || front == shared || back == shared || front == back || front.vertexCount != rest.Length || back.vertexCount != rest.Length)
                    throw new InvalidDataException("Unexpected native belt meshes " + hit.name);
                hit.sharedMesh = front;
            }

            internal void Flex(float[] lift, float[] shift)
            {
                if (!hit || !reverse || !front || !back)
                    return;
                bool dirty = false;
                for (int i = 0; i < 6; i++)
                    if (Mathf.Abs(lift[i] - lastLift[i]) > .004f || Mathf.Abs(shift[i] - lastShift[i]) > .004f)
                    {
                        dirty = true;
                        break;
                    }

                if (!dirty)
                    return;
                Array.Copy(lift, lastLift, 6);
                Array.Copy(shift, lastShift, 6);
                for (int i = 0; i < rest.Length; i++)
                {
                    vertices[i].y = rest[i].y + weights[i].Offset(lift);
                    vertices[i].z = rest[i].z + weights[i].Offset(shift);
                }

                front.vertices = vertices;
                back.vertices = vertices;
                hit.sharedMesh = front;
                reverse.sharedMesh = back;
            }

            internal void Release()
            {
                if (target && link)
                    target.Children?.Remove(link);
                if (link)
                    DamageParent.SetValue(link, null);
                if (front && front != shared)
                    U.Destroy(front);
                if (back && back != shared && back != front)
                    U.Destroy(back);
            }
        }

        internal void FlexTrack(int side, float[] lift, float[] shift) => belts[side]?.Flex(lift, shift);
    }
}
