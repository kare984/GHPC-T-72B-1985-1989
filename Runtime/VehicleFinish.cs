using System;
using System.Collections.Generic;
using UnityEngine;
using MelonLoader;

namespace T72B1985Mod
{
    // Own cloned materials only. Texture names, UVs and masks are local to 1985.
    internal static class VehicleFinish
    {
        internal static bool IsVehiclePaint(Material source)
        {
            return source && source.shader && source.shader.name == "GHPC/VehicleShader" && source.shader.isSupported && source.renderQueue < 2500 && source.HasProperty("_Albedo") && source.GetTexture("_Albedo") && source.HasProperty("_Normal") && source.HasProperty("_Smoothness");
        }

        internal static Material Find(IEnumerable<Renderer> renderers)
        {
            foreach (var renderer in renderers)
                if (renderer)
                    foreach (var m in renderer.sharedMaterials)
                        if (IsVehiclePaint(m))
                            return m;
            return null;
        }

        static void Bind(Material m, string slot, Texture map)
        {
            if (!m.HasProperty(slot))
                return;
            m.SetTexture(slot, map);
            m.SetTextureScale(slot, Vector2.one);
            m.SetTextureOffset(slot, Vector2.zero);
        }

        internal static Material TryCreate(Material template, string name, Texture2D color, Texture2D normal, Texture2D packed)
        {
            if (!IsVehiclePaint(template) || !color || !normal || !packed)
                return null;
            Material result = null;
            try
            {
                result = new Material(template)
                {
                    name = name,
                    enableInstancing = true
                };
                Bind(result, "_Albedo", color);
                Bind(result, "_Normal", normal);
                Bind(result, "_Smoothness", packed);
                Bind(result, "_CamoLayer", color);
                Bind(result, "_PaintMask", Texture2D.blackTexture);
                Bind(result, "_Occlusion", Texture2D.whiteTexture);
                foreach (var slot in new[]
                {
                    "_Cutoff",
                    "_CamoAmount",
                    "_hackcamoUVs",
                    "_ScorchAmount",
                    "_ScorchSmoothnessInfluence",
                    "_snow",
                    "_dirt",
                    "_FLIR_Emission"
                }

                )
                    if (result.HasProperty(slot))
                        result.SetFloat(slot, 0f);
                result.EnableKeyword("_NORMALMAP");
                result.EnableKeyword("_METALLICGLOSSMAP");
                SeasonFinish.Track(result);
                return result;
            }
            catch (Exception ex)
            {
                if (result)
                    UnityEngine.Object.Destroy(result);
                MelonLogger.Warning("[T72B1985] Using Standard on " + name + " (" + ex.Message + ")");
                return null;
            }
        }

        // The NSVT cradle and optic bracket share one dedicated paint atlas.
        // Preserve its alpha, normal map, shading at the joints and edge wear.
        internal static void RefinishMount(Texture2D map, bool packed)
        {
            var pixels = map.GetPixels32(0);
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                if (packed)
                {
                    byte metal = (byte)Mathf.Min(32, (p.r + 36) / 4);
                    pixels[i] = new Color32(metal, metal, metal, (byte)((p.a + 195) / 4));
                    continue;
                }

                int light = (p.r + 2 * p.g + p.b) / 4;
                // Pull mottled red/brown corrosion into the neighbouring olive paint.
                int shade = (light - 59) * 3 / 10;
                if (light < 24)
                    shade -= (24 - light);
                pixels[i] = new Color32((byte)(72 + shade + (p.r - light) / 10), (byte)(75 + shade + (p.g - light) / 10), (byte)(61 + shade + (p.b - light) / 10), p.a);
            }

            map.SetPixels32(pixels, 0);
            map.Apply(true, false);
        }

        // Suppress distant glints once per cached paint map. Keep the full
        // resolution finish and the RGB metal mask at every level intact.
        internal static void FilterPaintMips(Texture2D map)
        {
            // The baked coat is capped at .39. Mips 1 and 2 already meet the
            // limit. Skipping them avoids copying the two largest mip buffers.
            for (int level = 3; level < map.mipmapCount; level++)
            {
                byte cap = (byte)Mathf.RoundToInt(255f * Mathf.Max(.295f, .455f - .032f * level));
                var data = map.GetPixels32(level);
                bool changed = false;
                for (int i = 0; i < data.Length; i++)
                    if (data[i].a > cap)
                    {
                        data[i].a = cap;
                        changed = true;
                    }

                if (changed)
                    map.SetPixels32(data, level);
            }
        }
    }
}
