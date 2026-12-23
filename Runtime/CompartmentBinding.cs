using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.Effects;
using UnityEngine;

namespace T72B1985Mod
{
    internal sealed partial class GameHitBinding
    {
        readonly List<Room> volumes = new List<Room>();
        // Compartment's damage, fire, exits, and rack clusters already hold the
        // component identity. Replace its volume, leaving no old hull behind.
        sealed class Room
        {
            internal MeshCollider collider;
            internal MeshFilter filter;
            internal Transform frame, parent;
            internal Mesh old, oldArt, shape;
            internal Vector3 position, scale;
            internal Quaternion rotation;
            internal void Pose()
            {
                if (!frame || !collider || !parent || collider.transform.parent != parent)
                    return;
                var tf = collider.transform;
                tf.SetPositionAndRotation(frame.position, frame.rotation);
                var s = parent.lossyScale;
                var f = frame.lossyScale;
                if (Mathf.Abs(s.x * s.y * s.z) > 1e-6f)
                    tf.localScale = new Vector3(f.x / s.x, f.y / s.y, f.z / s.z);
            }

            internal void Release()
            {
                if (!collider)
                    return;
                if (collider.sharedMesh == shape)
                    collider.sharedMesh = old;
                if (filter && filter.sharedMesh == shape)
                    filter.sharedMesh = oldArt;
                var tf = collider.transform;
                if (tf.parent != parent)
                    return;
                tf.localPosition = position;
                tf.localRotation = rotation;
                tf.localScale = scale;
            }
        }

        // Inner sections of the 1985 floor, rear deck, sloping nose, ring
        // and roof in the same frame as the 1985 shell mesh.
        Mesh Volume(string name)
        {
            var rings = new List<Vector3[]>();
            void Hull(float z, float floor, float roof, float width = 1.004f)
            {
                rings.Add(new[] { P(-width, floor, z), P(width, floor, z), P(width, roof, z), P(-width, roof, z) });
            }

            if (name == "Engine")
            {
                Hull(-2.94f, 1.15f, 1.205f);
                Hull(-2.65f, .548f, 1.274f);
                Hull(-2.085f, .533f, 1.408f);
                Hull(-1.21f, .532f, 1.372f);
            }
            else if (name == "Hull")
            {
                Hull(-1.21f, .533f, 1.375f);
                Hull(1.29f, .533f, 1.335f);
                Hull(1.807f, .533f, 1.347f);
                Hull(2.556f, .533f, .952f);
                Hull(2.948f, .752f, .788f);
            }
            else if (name == "Turret")
            {
                var axis = view.Rig["bone_turret"];
                void Level(float height, float width, float length)
                {
                    var row = new Vector3[32];
                    for (int i = 0; i < row.Length; i++)
                    {
                        float a = i * Mathf.PI / 16f;
                        row[i] = axis.pivot + axis.basis * P(width * Mathf.Sin(a), height, length * Mathf.Cos(a) - .068f);
                    }

                    rings.Add(row);
                }

                Level(-.063f, .946f, .978f);
                Level(.31f, .979f, 1.041f);
                Level(.585f, .86f, .946f);
            }
            else
                throw new InvalidDataException(name);
            var faces = new List<int>();
            var points = rings.SelectMany(r => r).ToArray();
            var center = points.Aggregate(Vector3.zero, (p, q) => p + q) / points.Length;
            void Triangle(int a, int b, int c)
            {
                var n = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                bool reverse = Vector3.Dot(n, points[a] - center) < 0;
                faces.Add(a);
                faces.Add(reverse ? c : b);
                faces.Add(reverse ? b : c);
            }

            int count = rings[0].Length;
            for (int j = 0; j < rings.Count - 1; j++)
                for (int i = 0; i < count; i++)
                {
                    int a = j * count + i, b = j * count + (i + 1) % count;
                    Triangle(a, b, b + count);
                    Triangle(a, a + count, b + count);
                }

            for (int i = 2; i < count; i++)
            {
                int last = points.Length - count;
                Triangle(0, i - 1, i);
                Triangle(last, last + i, last + i - 1);
            }

            return Section("1985 " + name + " room", points, faces);
        }

        void BindCompartments(IEnumerable<Collider> cells)
        {
            foreach (var mc in cells.OfType<MeshCollider>().Where(c => c.CompareTag("Compartment") && c.GetComponent<Compartment>()))
            {
                string name = mc.name.Split(' ')[0];
                var tf = mc.transform;
                var filter = mc.GetComponent<MeshFilter>();
                var frame = name == "Turret" ? view.InteriorArt["gunner_xray"].transform.parent : view.Rig.root;
                var room = new Room
                {
                    collider = mc,
                    filter = filter,
                    frame = frame,
                    parent = tf.parent,
                    position = tf.localPosition,
                    rotation = tf.localRotation,
                    scale = tf.localScale,
                    old = mc.sharedMesh,
                    oldArt = filter ? filter.sharedMesh : null,
                    shape = Volume(name)
                };
                volumes.Add(room);
                mc.sharedMesh = room.shape;
                if (filter)
                    filter.sharedMesh = room.shape;
                room.Pose();
                custom.Add(mc);
            }

            if (volumes.Count != 3)
                throw new InvalidDataException("1985 compartment identities");
        }
    }
}
