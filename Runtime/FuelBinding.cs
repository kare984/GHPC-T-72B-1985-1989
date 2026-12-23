using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using GHPC.Vehicle;
using MelonLoader;

namespace T72B1985Mod
{
    // All coordinates are in the 1985 hull's exported frame. Nothing is loaded
    // from another mod. Visual objects have no colliders or damage components.
    internal sealed class FuelInterior
    {
        readonly Dictionary<string, Mesh> geometry = new Dictionary<string, Mesh>(StringComparer.Ordinal);
        readonly Dictionary<string, Vector3> seats = new Dictionary<string, Vector3>(StringComparer.Ordinal);
        internal int Count => geometry.Count;

        internal Vector3 Seat(string name) => seats.TryGetValue(name, out var v) ? v : Vector3.zero;
        internal Mesh Shape(string name) => geometry.TryGetValue(name, out var m) ? m : null;
        static Vector3 Point(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        internal void Load()
        {
            using (var stream = typeof(FuelInterior).Assembly.GetManifestResourceStream("T72B1985.fuel_1985.bytes"))
            using (var r = new BinaryReader(stream))
            {
                if (new string (r.ReadChars(4)) != "F85A" || r.ReadInt32() != 5 || r.ReadInt32() != 14)
                    throw new InvalidDataException("Invalid 1985 fuel table");
                for (int n = 0; n < 5; n++)
                {
                    var name = r.ReadString();
                    int count = r.ReadInt32(), size = r.ReadInt32();
                    if (count < 4 || count > 4096 || size < 12 || size % 3 != 0 || size > 24000)
                        throw new InvalidDataException(name);
                    var v = new Vector3[count];
                    for (int i = 0; i < count; i++)
                        v[i] = Point(r);
                    var f = new int[size];
                    for (int i = 0; i < size; i++)
                        f[i] = r.ReadUInt16();
                    var mesh = new Mesh
                    {
                        name = "T72B1985_Fuel_" + name
                    };
                    geometry.Add(name, mesh);
                    mesh.vertices = v;
                    mesh.triangles = f;
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                }

                for (int n = 0; n < 14; n++)
                    seats.Add(r.ReadString(), Point(r));
                if (stream.Position != stream.Length)
                    throw new InvalidDataException("1985 fuel data length");
            }
        }

        internal void ShowParts(Transform parent, Material material)
        {
            foreach (var item in geometry)
            {
                var go = new GameObject(item.Key)
                {
                    layer = parent.gameObject.layer
                };
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = item.Value;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        internal void Release()
        {
            foreach (var mesh in geometry.Values)
                if (mesh)
                    UnityEngine.Object.Destroy(mesh);
            geometry.Clear();
            seats.Clear();
        }
    }

    // Retain the six original game identities, damage materials and membership
    // of their raycast groups. The game detaches those groups from the vehicle
    // at spawn, so bind through the same per-vehicle discovery as NativeHitMask.
    internal sealed class FuelBinding
    {
        sealed class Saved
        {
            internal MeshCollider collider;
            internal MeshFilter filter;
            internal Mesh original, originalDisplay, shape;
            internal Transform parent;
            internal Vector3 position, scale;
            internal Quaternion rotation;
            internal void Update(Transform frame)
            {
                if (!collider || !shape || !frame)
                    return;
                var t = collider.transform;
                // Stay under the template's (potentially detached) group. Its
                // update and broadphase lifecycle must continue to work.
                if (t.parent != parent)
                    return;
                var s = parent.lossyScale;
                var f = frame.lossyScale;
                if (Mathf.Abs(s.x * s.y * s.z) < 1e-6f)
                    return;
                var local = new Vector3(f.x / s.x, f.y / s.y, f.z / s.z);
                if ((local - t.localScale).sqrMagnitude > 1e-12f)
                    t.localScale = local;
                t.SetPositionAndRotation(frame.position, frame.rotation);
                if (collider.sharedMesh != shape)
                    collider.sharedMesh = shape;
                if (filter && filter.sharedMesh != shape)
                    filter.sharedMesh = shape;
            }

            internal void Restore()
            {
                if (!collider)
                    return;
                var t = collider.transform;
                if (t.parent == parent)
                {
                    t.localPosition = position;
                    t.localRotation = rotation;
                    t.localScale = scale;
                }

                if (collider.sharedMesh == shape)
                    collider.sharedMesh = original;
                if (filter && filter.sharedMesh == shape)
                    filter.sharedMesh = originalDisplay;
            }
        }

        readonly Dictionary<Collider, Saved> zones = new Dictionary<Collider, Saved>();
        readonly Transform frame;
        readonly FuelInterior fuel;
        readonly Vehicle owner;
        internal FuelBinding(Vehicle vehicle, CompositeView view)
        {
            owner = vehicle;
            frame = view.Rig.root;
            fuel = view.Fuel;
        }

        internal bool Owns(Collider c) => zones.ContainsKey(c);
        internal bool TryBind(Collider c)
        {
            if (!(c is MeshCollider mc) || !mc || mc.convex || !owner || !frame)
                return false;
            if (zones.ContainsKey(c))
                return true;
            Transform t = mc.transform;
            if (!t.parent || t.childCount != 0)
                return false;
            bool external = t.name == "Sponson Fuel Tank" && t.parent.name == "ARMOR";
            if (!external && t.parent.name != "AAR")
                return false;
            var mesh = fuel.Shape(external ? "Fuel tanks" : t.name);
            if (!mesh || !mc.GetComponent<GHPC.UniformArmor>())
                return false;
            var unit = t.GetComponentInParent<Vehicle>(true);
            if (unit && unit != owner)
                return false;
            var mf = t.GetComponent<MeshFilter>();
            var record = new Saved
            {
                collider = mc,
                original = mc.sharedMesh,
                shape = mesh,
                filter = mf,
                originalDisplay = mf ? mf.sharedMesh : null,
                parent = t.parent,
                position = t.localPosition,
                rotation = t.localRotation,
                scale = t.localScale
            };
            zones.Add(mc, record);
            record.Update(frame);
            if (zones.Count == 6)
                MelonLogger.Msg("[T72B1985] fuel mapped shapes=5 nativeZones=6");
            return true;
        }

        internal void Step()
        {
            foreach (var saved in zones.Values)
                saved.Update(frame);
        }

        internal void Release()
        {
            foreach (var saved in zones.Values)
                saved.Restore();
            zones.Clear();
        }
    }
}
