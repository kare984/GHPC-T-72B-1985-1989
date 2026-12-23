using System.IO;
using UnityEngine;

namespace T72B1985Mod
{
    // The original 1985 boot is rigid to the tube, the 1989 boot to the
    // turret. Use their distinct welded seam maps and the existing gun joint.
    internal static class CanvasSkin
    {
        internal const string Name = "ex_decor_12";
        static Matrix4x4 ToJoint(ExteriorRig.Node node, Vector3 pivot) => Matrix4x4.TRS(node.pivot, node.basis, Vector3.one).inverse * Matrix4x4.Translate(pivot);
        internal static void Prepare(Mesh mesh, ExteriorRig rig, Vector3 pivot)
        {
            var key = rig.Variant.Key + ".canvas.bytes";
            using (var s = typeof(CanvasSkin).Assembly.GetManifestResourceStream(key))
            using (var r = new BinaryReader(s))
            {
                if (new string (r.ReadChars(4)) != "CV20" || r.ReadInt32() != mesh.vertexCount || s.Length != 8 + 2L * mesh.vertexCount)
                    throw new InvalidDataException(key);
                var weights = new BoneWeight[mesh.vertexCount];
                for (int i = 0; i < weights.Length; i++)
                {
                    float a = r.ReadUInt16() / 65535f;
                    bool moving = a > .5f;
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = moving ? 1 : 0,
                        weight0 = moving ? a : 1f - a,
                        boneIndex1 = moving ? 0 : 1,
                        weight1 = moving ? 1f - a : a
                    };
                }

                // These matrices are in rest axes so they can be shared by
                // multiple vehicles, even if spawned far from the world origin.
                mesh.bindposes = new[]
                {
                    ToJoint(rig["bone_turret"], pivot),
                    ToJoint(rig["bone_gun"], pivot)
                };
                mesh.boneWeights = weights;
            }
        }

        internal static SkinnedMeshRenderer Attach(GameObject obj, Mesh mesh, ExteriorRig rig)
        {
            var turret = rig["bone_turret"].joint;
            var skin = obj.AddComponent<SkinnedMeshRenderer>();
            skin.rootBone = turret;
            skin.bones = new[]
            {
                turret,
                rig["bone_gun"].joint
            };
            skin.quality = SkinQuality.Bone2;
            skin.sharedMesh = mesh;
            // Include both pitch extremes and the complete turret-side flange.
            skin.localBounds = new Bounds(mesh.bindposes[0].MultiplyPoint3x4(mesh.bounds.center), mesh.bounds.size + new Vector3(.14f, .50f, .30f));
            return skin;
        }
    }
}
