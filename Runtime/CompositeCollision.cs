using System;
using System.IO;
using UnityEngine;

namespace T72B1985Mod
{
    // These corrections apply only to the SHA-verified 1985 mesh export.
    // All indices are zero-based in the original single-sided triangle list.
    internal static class CompositeCollision
    {
        internal static Mesh FromSource(string file, Vector3[] vertices, Vector3[] normals, int[] triangles)
        {
            // The source model stores two H04 air-gap end faces in each of
            // H07 and H05. They belong to display-only H04 in the B3A set.
            if (file == "composite_002.bytes" || file == "composite_003.bytes")
            {
                int start = (file == "composite_002.bytes" ? 36 : 44) * 3;
                if (triangles.Length != 60 * 3)
                    throw new InvalidDataException("Unexpected plate topology: " + file);
                for (int i = start; i < start + 6; i++)
                    if (Mathf.Abs(vertices[triangles[i]].x + .27168f) > .0001f)
                        throw new InvalidDataException("Unexpected spacer face: " + file);
                var trimmed = new int[triangles.Length - 6];
                Array.Copy(triangles, trimmed, start);
                Array.Copy(triangles, start + 6, trimmed, start, trimmed.Length - start);
                triangles = trimmed;
            }
            else if (file == "composite_076.bytes")
            {
                // T02 has two displaced corners. Move every split copy of
                // each corner only in the game mesh, preserving the X-ray art.
                vertices = (Vector3[])vertices.Clone();
                Align(vertices, new Vector3(-.79784805f, 1.96275115f, -.17748554f), new Vector3(-.80940828f, 1.96276277f, -.17604942f), 4);
                Align(vertices, new Vector3(-.79480463f, 1.93330455f, -.04446454f), new Vector3(-.80636539f, 1.94818690f, -.04298623f), 5);
            }

            var result = new Mesh
            {
                name = "T72B1985_Collision_" + file
            };
            result.vertices = vertices;
            result.normals = normals;
            result.triangles = triangles;
            result.RecalculateBounds();
            return result;
        }

        static void Align(Vector3[] points, Vector3 from, Vector3 to, int expected)
        {
            int found = 0;
            for (int i = 0; i < points.Length; ++i)
                if ((points[i] - from).sqrMagnitude < 1e-10f)
                {
                    points[i] = to;
                    ++found;
                }

            if (found != expected)
                throw new InvalidDataException("Unexpected T02 vertex layout");
        }
    }
}
