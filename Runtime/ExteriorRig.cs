using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace T72B1985Mod
{
    // Blender rigid bone parenting. Mesh vertices are already in model-aligned axes.
    // The inverse rest frame below prevents a second rotation on import.
    internal sealed class ExteriorRig
    {
        [Serializable]
        internal class Entry
        {
            public string name, parent;
            public float[] pivot, up, forward;
        }

        internal sealed class Node
        {
            public readonly Transform joint;
            public readonly Vector3 pivot;
            public readonly Quaternion basis, rest;
            public Node(Transform root, Entry entry, Node parent)
            {
                joint = new GameObject(entry.name).transform;
                joint.gameObject.layer = root.gameObject.layer;
                pivot = Vector(entry.pivot);
                basis = Quaternion.LookRotation(Vector(entry.forward), Vector(entry.up));
                joint.SetParent(parent == null ? root : parent.joint, false);
                Quaternion inv = parent == null ? Quaternion.identity : Quaternion.Inverse(parent.basis);
                joint.localPosition = inv * (pivot - (parent == null ? Vector3.zero : parent.pivot));
                joint.localRotation = rest = inv * basis;
            }

            public void Pose(Quaternion rotation)
            {
                joint.localRotation = rest * rotation;
            }

            public void Pitch(float angle)
            {
                Pose(Quaternion.AngleAxis(angle, Vector3.right));
            }

            public void Mount(Transform mesh, Vector3 p)
            {
                mesh.SetParent(joint, false);
                mesh.localPosition = Quaternion.Inverse(basis) * (p - pivot);
                mesh.localRotation = Quaternion.Inverse(basis);
            }
        }

        readonly Dictionary<string, Node> nodes = new Dictionary<string, Node>();
        readonly Dictionary<string, Transform> meshes = new Dictionary<string, Transform>();
        public Node this[string key] => nodes[key];
        public Transform Mesh(string key) => meshes[key];
        public readonly Transform root;
        public int Count => nodes.Count;

        static Vector3 Vector(float[] a) => new Vector3(a[0], a[1], a[2]);
        internal readonly VehicleVariant Variant;
        public ExteriorRig(Transform top, VehicleVariant variant)
        {
            root = top;
            Variant = variant;
            using (var stream = typeof(ExteriorRig).Assembly.GetManifestResourceStream(variant.Key + ".rig.json"))
            using (var reader = new StreamReader(stream))
            {
                var entries = Newtonsoft.Json.JsonConvert.DeserializeObject<Entry[]>(reader.ReadToEnd());
                if (entries.Length != variant.JointCount)
                    throw new InvalidDataException("Incomplete rest pose");
                foreach (var e in entries)
                {
                    Node p = string.IsNullOrEmpty(e.parent) ? null : nodes[e.parent];
                    nodes.Add(e.name, new Node(top, e, p));
                }
            }
        }

        public void Attach(Transform mesh, string bone, Vector3 pivot)
        {
            if (string.IsNullOrEmpty(bone) && mesh.name == "@root")
                bone = "ArmatureRoot";
            nodes[bone].Mount(mesh, pivot);
            meshes.Add(mesh.name, mesh);
        }
    }

    // An auxiliary two-link joint: A is fixed and B is carried by a rotating bone.
    // Solve in the original YZ plane, keeping the same elbow branch in the rest pose.
    internal sealed class Coupler
    {
        readonly ExteriorRig.Node upper, lower;
        readonly Vector3 a, b, pin;
        readonly float lenA, lenB, angleA, angleB, branch;
        static float Direction(Vector3 v) => Mathf.Atan2(v.z, v.y);
        static float Length(Vector3 v) => Mathf.Sqrt(v.y * v.y + v.z * v.z);
        public Coupler(ExteriorRig.Node top, ExteriorRig.Node bottom, Vector3 joint)
        {
            upper = top;
            lower = bottom;
            a = upper.pivot;
            b = lower.pivot;
            pin = joint;
            lenA = Length(pin - a);
            lenB = Length(pin - b);
            angleA = Direction(pin - a);
            angleB = Direction(pin - b);
            branch = Mathf.Sign((b.y - a.y) * (pin.z - a.z) - (b.z - a.z) * (pin.y - a.y));
        }

        public void Update(Vector3 shift, float parentAngle)
        {
            Vector3 c = b + shift;
            Vector3 d = c - a;
            float dist = Mathf.Max(.0001f, Length(d));
            float beta = branch * Mathf.Acos(Mathf.Clamp((lenA * lenA + dist * dist - lenB * lenB) / (2 * lenA * dist), -1, 1));
            float alpha = Direction(d) + beta;
            Vector3 moving = a + new Vector3(0, lenA * Mathf.Cos(alpha), lenA * Mathf.Sin(alpha));
            upper.Pitch((alpha - angleA) * Mathf.Rad2Deg);
            lower.Pitch((Direction(moving - c) - angleB) * Mathf.Rad2Deg - parentAngle);
        }
    }
}
