using System.Collections.Generic;
using UnityEngine;

namespace T72B1985Mod
{
    // Independent convex lens with three shallow concentric flutes. Local +Z points out.
    internal static class ConvoyGlass
    {
        static Mesh glass;
        static readonly Material[] materials = new Material[10];
        static readonly Color[] colors =
        {
            new Color(.78f, .052f, .019f),
            new Color(.07f, .85f, .24f),
            new Color(1f, .51f, .035f),
            new Color(.77f, .048f, .016f),
            new Color(.74f, .79f, .84f)
        };
        // Backlight behind the turret marker's own red glass. A dim edge
        // leaves the bezel visible and a small warm core picks out the bulb.
        static Texture2D RedDiffuser()
        {
            const int n = 128;
            var map = new Texture2D(n, n, TextureFormat.RGBA32, true)
            {
                name = "1985 GST red glass",
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (2 * x + 1f) / n - 1f, v = (2 * y + 1f) / n - 1f;
                    float q = u * u + v * v, r = Mathf.Sqrt(q);
                    float groove = Mathf.SmoothStep(0, 1, (r - .5f) * 10);
                    float rim = 1f - Mathf.SmoothStep(0, 1, (r - .81f) * 5.5f);
                    float glass = (.65f + .29f * Mathf.Exp(-q * 2.8f) + .14f * groove * Mathf.Cos(52 * r)) * (.966f + .034f * Mathf.Cos(86 * u)) * (.22f + .78f * rim);
                    pixels[y * n + x] = new Color(.94f, .055f, .016f) * glass + new Color(.105f, .225f, .064f) * Mathf.Exp(-q * 12f);
                }

            map.SetPixels32(pixels);
            map.Apply(true, true);
            return map;
        }

        internal static Material Surface(int tint, bool on)
        {
            int index = 2 * tint + (on ? 1 : 0);
            var mat = materials[index];
            if (mat != null)
                return mat;
            var color = colors[tint];
            mat = new Material(Shader.Find("Standard"))
            {
                name = "1985 marker " + index
            };
            mat.color = Color.Lerp(new Color(.022f, .019f, .017f), color, on ? .56f : .18f);
            mat.SetFloat("_Glossiness", tint == 3 ? .51f : .61f);
            if (on)
            {
                mat.EnableKeyword("_EMISSION");
                if (tint == 3)
                {
                    mat.SetTexture("_EmissionMap", RedDiffuser());
                    mat.SetColor("_EmissionColor", new Color(.91f, 1f, 1f));
                }
                else
                    mat.SetColor("_EmissionColor", color * (tint == 4 ? 1.1f : 1.04f));
            }

            return materials[index] = mat;
        }

        internal static Mesh Lens()
        {
            if (glass != null)
                return glass;
            const int sides = 48;
            var vertices = new List<Vector3>
            {
                new Vector3(0, 0, .038f)
            };
            var faces = new List<int>();
            float[] r =
            {
                .29f,
                .31f,
                .33f,
                .36f,
                .38f,
                .40f,
                .43f,
                .45f,
                .47f,
                .49f,
                .5f
            };
            float[] z =
            {
                .038f,
                .023f,
                .036f,
                .034f,
                .021f,
                .034f,
                .032f,
                .018f,
                .028f,
                .018f,
                0f
            };
            for (int ring = 0; ring < r.Length; ring++)
            {
                int start = vertices.Count;
                for (int j = 0; j < sides; j++)
                {
                    float a = j * (2 * Mathf.PI / sides);
                    vertices.Add(new Vector3(r[ring] * Mathf.Cos(a), r[ring] * Mathf.Sin(a), z[ring]));
                    int x = start + j, y = start + (j + 1) % sides;
                    if (ring == 0)
                        faces.AddRange(new[] { 0, x, y });
                    else
                        faces.AddRange(new[] { x - sides, x, y, x - sides, y, y - sides });
                }
            }

            glass = new Mesh
            {
                name = "1985 fluted glass",
                vertices = vertices.ToArray(),
                triangles = faces.ToArray()
            };
            var uv = new Vector2[vertices.Count];
            for (int i = 0; i < uv.Length; i++)
                uv[i] = new Vector2(vertices[i].x + .5f, vertices[i].y + .5f);
            glass.uv = uv;
            glass.RecalculateNormals();
            return glass;
        }
    }
}
