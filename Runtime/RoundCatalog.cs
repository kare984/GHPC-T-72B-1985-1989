using System;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Mission;
using UnityEngine.AddressableAssets;
using System.Collections.Generic;
using GHPC.Weapons;
using GHPC.Weaponry;
using UnityEngine;

namespace T72B1985Mod
{
    internal static class RoundCatalog
    {
        // No shared codex is written to. Five rounds already exist in the game.
        // The remaining variants are mod balance profiles, including optional 9M120.
        static readonly MethodInfo copy = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo radius = typeof(AmmoType).GetField("_radius", BindingFlags.Instance | BindingFlags.NonPublic);
        // Missions without Soviet missile tanks may never load their ammo lists.
        // Only request missing codices from game ammo bundles. Do not instantiate
        // extra vehicles or depend on another mod owning those references.
        static readonly Dictionary<string, AssetReference> sources = new Dictionary<string, AssetReference>();
        internal static void Release()
        {
            foreach (var reference in sources.Values)
                if (reference.IsValid())
                    reference.ReleaseAsset();
            sources.Clear();
        }

        static ILookup<string, AmmoCodexScriptable> Templates() => Resources.FindObjectsOfTypeAll<AmmoCodexScriptable>().Where(c => c && c.AmmoType != null && c.AmmoType.VisualModel && c.AmmoType.ShotVisual && c.AmmoType.Caliber == 125).OrderByDescending(c => c.AmmoType.CachedIndex > 0).ThenByDescending(c => c.GetInstanceID() > 0).ThenBy(c => c.GetInstanceID()).ToLookup(c => c.name, StringComparer.Ordinal);
        static void LoadList(string key)
        {
            if (sources.ContainsKey(key))
                return;
            var raw = Resources.FindObjectsOfTypeAll<UnitPrefabLookupScriptable>().Where(t => t && t.AllUnits != null).SelectMany(t => t.AllUnits).FirstOrDefault(m => m?.Name == key)?.BaseAmmoClipsReference;
            if (raw == null || string.IsNullOrEmpty(raw.AssetGUID))
                return;
            var handle = new AssetReference(raw.AssetGUID)
            {
                SubObjectName = raw.SubObjectName
            };
            try
            {
                var list = handle.LoadAssetAsync<VehicleAmmoListScriptable>().WaitForCompletion();
                if (list)
                {
                    sources.Add(key, handle);
                    return;
                }
            }
            catch (Exception e)
            {
                MelonLoader.MelonLogger.Warning("[T72B] ammo assets " + key + " " + e.Message);
            }

            if (handle.IsValid())
                handle.ReleaseAsset();
        }

        internal static AmmoClipCodexScriptable[] Create(string[] ids, LoadoutManager manager, string vehicleKey)
        {
            // Scene bundles and runtime clones can all have the original codex
            // name. Some clones have lost both cached impact references (index 0).
            // Prefer initialized assets and the game's own earlier loaded copy.
            // Never take a variant supplied under the same name by a different mod.
            var all = Templates();
            bool Missing() => ids.Any(id => id.StartsWith("9M", StringComparison.Ordinal) ? !all.Contains("ammo_9M112M") && !all.Contains("ammo_9M112") : !all.Contains("ammo_" + (id == "3BM42" ? "3BM32" : id.StartsWith("3BK", StringComparison.Ordinal) ? "3BK18M" : id)));
            if (Missing())
                foreach (var key in new[]
                {
                    "T64B",
                    "T80B",
                    "T64B81",
                    "T64A84",
                    "T72M1"
                }

                )
                {
                    LoadList(key);
                    all = Templates();
                    if (!Missing())
                        break;
                }

            AmmoType Find(string name) => all["ammo_" + name].FirstOrDefault()?.AmmoType;
            var compatibility = manager.LoadedAmmoList.AmmoClips.First(c => c).CompatibleWeaponSystems;
            return ids.Select(id =>
            {
                bool missile = id.StartsWith("9M", StringComparison.Ordinal);
                var native = id == "3BM32" || id == "3BM26" || id == "3BM22" || id == "3BK18M" || id == "3OF26" ? Find(id) : null;
                var source = native ?? (missile ? Find("9M112M") ?? Find("9M112") : id.StartsWith("3BM", StringComparison.Ordinal) ? Find("3BM32") ?? Find("3BM22") ?? Find("3BM15") : id == "3OF26" ? null : Find("3BK18M") ?? Find("3BK14M"));
                if (source == null)
                    throw new InvalidOperationException("Missing game template for " + id);
                var ammo = (AmmoType)copy.Invoke(source, null);
                // The game shares one index between the impact particle and
                // decal tables. Preserve the source entry for BOTH tables.
                ammo.CachedIndex = source.CachedIndex;
                if (native == null)
                {
                    // Shared visual prefabs supply the damage and fire components only.
                    // Projectile/charge positions and visible shapes come from our own slots.
                    if (missile)
                    {
                        ammo.Name = id + " ATGM";
                        ammo.ShortName = AmmoType.AmmoShortName.Missile;
                        ammo.NoLeadCompensation = true;
                        ammo.VisualModel = (Find("3BK18M") ?? Find("3BK14M")).VisualModel;
                        ammo.RhaPenetration = id == "9M119" ? 650 : id == "9M120" ? 800 : 750;
                        ammo.Tandem = id != "9M119";
                    }
                    else if (id == "3BM42")
                    {
                        ammo.Name = id + " APFSDS-T";
                        ammo.MuzzleVelocity = 1700;
                        ammo.RhaPenetration = 457;
                        ammo.Mass = 4.85f;
                        ammo.SectionalArea = Mathf.PI * .03f * .03f / 4;
                        radius.SetValue(ammo, 0f);
                    }
                    else
                    {
                        ammo.Name = id + " HEAT-FS-T";
                        ammo.RhaPenetration = id == "3BK21B" ? 575 : id == "3BK25" ? 610 : 650;
                        ammo.Tandem = id == "3BK29";
                    }
                }

                if (!ammo.ShotVisual || !ammo.VisualModel || (missile && ammo.Guidance == AmmoType.GuidanceType.Unguided))
                    throw new InvalidOperationException("Incomplete game template for " + id);
                var entry = ScriptableObject.CreateInstance<AmmoCodexScriptable>();
                entry.name = vehicleKey + " " + id;
                entry.AmmoType = ammo;
                var clip = ScriptableObject.CreateInstance<AmmoClipCodexScriptable>();
                clip.name = entry.name + " clip";
                clip.CompatibleWeaponSystems = compatibility;
                clip.ClipType = new AmmoType.AmmoClip
                {
                    Name = ammo.Name,
                    Capacity = 1,
                    MinimalPattern = new[]
                    {
                        entry
                    }
                };
                BallisticComputerRepository.Instance.RegisterAmmoType(ammo);
                return clip;
            }).ToArray();
        }
    }
}
