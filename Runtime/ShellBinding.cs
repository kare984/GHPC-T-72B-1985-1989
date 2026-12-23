using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Utility;
using HarmonyLib;
using UnityEngine;
using U = UnityEngine.Object;

namespace T72B1985Mod
{
    internal sealed partial class GameHitBinding
    {
        static readonly FieldInfo UniformType = AccessTools.Field(typeof(UniformArmor), "_armorType");
        static readonly FieldInfo IsEra = AccessTools.Field(typeof(UniformArmor), "_isEra");
        static readonly Dictionary<UniformArmor, Cassette> live = new Dictionary<UniformArmor, Cassette>();
        static readonly GameObject[] EmptyObjects = new GameObject[0];
        static bool installed;
        readonly List<MeshCollider> shells = new List<MeshCollider>();
        readonly List<UniformArmor> cores = new List<UniformArmor>();
        readonly Dictionary<string, Inserts> artwork = new Dictionary<string, Inserts>();
        internal MeshCollider[] ShellProxies => shells.ToArray();

        internal static void Install(HarmonyLib.Harmony harmony)
        {
            if (installed)
                return;
            var detonate = AccessTools.Method(typeof(UniformArmor), nameof(UniformArmor.Detonate));
            if (UniformType == null || IsEra == null || detonate == null)
                throw new MissingMemberException("Missing GHPC armor fields or detonation event");
            harmony.Patch(detonate, postfix: new HarmonyMethod(typeof(GameHitBinding), nameof(AfterDetonation)));
            installed = true;
        }

        // Only the owning core is retired. A stock or another mod's
        // UniformArmor never enters this map. Native GHPC owns detonation.
        static void AfterDetonation(UniformArmor __instance)
        {
            if (!__instance || !__instance.IsDetonated || !live.TryGetValue(__instance, out var part))
                return;
            live.Remove(__instance);
            if (part.hit)
                part.hit.enabled = false;
            if (part.casing)
                part.casing.enabled = false;
            part.art.Spend(part.index);
        }

        sealed class Cassette
        {
            internal MeshCollider hit, casing;
            internal Inserts art;
            internal int index;
        }

        // K-1 has two inserts per casing. K-5 has varying insert counts and
        // a permanent crossbar (255), so both its meshes use explicit face maps.
        // The first detonation creates an instance-local copy.
        sealed class Display
        {
            readonly MeshFilter filter;
            readonly Mesh source;
            readonly byte[] owners;
            Mesh copy;
            int[] original;
            readonly List<int> kept = new List<int>();
            internal Display(MeshFilter art, byte[] ids, int count)
            {
                filter = art;
                source = filter.sharedMesh;
                owners = ids;
                int faces = ids == null ? count * 48 : ids.Length;
                if (source.subMeshCount != 1 || source.GetIndexCount(0) != faces * 3)
                    throw new InvalidDataException("ERA display topology " + filter.name);
            }

            internal void Refresh(bool[] spent)
            {
                if (!filter || !source)
                    return;
                if (!copy)
                {
                    copy = U.Instantiate(source);
                    copy.name = source.name + "_spent";
                    original = source.triangles;
                    kept.Capacity = original.Length;
                    filter.sharedMesh = copy;
                }

                kept.Clear();
                for (int j = 0; j < original.Length; j += 3)
                {
                    int index = owners == null ? j / (24 * 3) % spent.Length : owners[j / 3];
                    if (index != 255 && spent[index])
                        continue;
                    kept.Add(original[j]);
                    kept.Add(original[j + 1]);
                    kept.Add(original[j + 2]);
                }

                copy.SetTriangles(kept, 0, false);
            }

            internal void Release()
            {
                if (!copy)
                    return;
                if (filter && filter.sharedMesh == copy)
                    filter.sharedMesh = source;
                U.Destroy(copy);
            }
        }

        sealed class Inserts
        {
            readonly Display inner, outer;
            readonly bool[] spent;
            internal int Count => spent.Length;

            internal Inserts(MeshFilter art, MeshFilter shell, byte[] owners, byte[] inside)
            {
                int n = checked((int)art.sharedMesh.GetIndexCount(0));
                int count = owners.Where(i => i != 255).Max() + 1;
                if ((inside == null && n != 144 * count) || (inside != null && (n != 3 * inside.Length || inside.Max() + 1 != count)))
                    throw new InvalidDataException("ERA pair count " + art.name);
                spent = new bool[count];
                inner = new Display(art, inside, spent.Length);
                outer = new Display(shell, owners, spent.Length);
            }

            internal void Spend(int index)
            {
                if (spent[index])
                    return;
                spent[index] = true;
                outer.Refresh(spent);
                inner.Refresh(spent);
            }

            internal void Release()
            {
                outer.Release();
                inner.Release();
            }
        }

        void BindShells(ArmorValueCatalog.Entry entry)
        {
            var variant = view.Rig.Variant;
            if (!installed || view.ReactiveArt.Count != variant.Groups)
                throw new InvalidDataException("Missing reactive art or GHPC hook");
            var library = view.Shells.Get(entry);
            var cases = new Dictionary<string, MeshCollider[]>();
            foreach (var pair in view.ReactiveArt)
            {
                var skin = view.Rig.Mesh(variant.CasingMesh(pair.Key)).GetComponent<MeshFilter>();
                var set = new Inserts(pair.Value, skin, view.Shells.ExteriorOwners[pair.Key], variant.Is89 ? view.Shells.InteriorOwners[pair.Key] : null);
                artwork.Add(pair.Key, set);
                cases.Add(pair.Key, new MeshCollider[set.Count]);
            }

            int matched = 0;
            foreach (var part in library)
            {
                var mount = view.Rig[part.bone];
                var holder = GetHolder(mount.joint);
                var go = new GameObject(variant.Key + "_" + part.name)
                {
                    layer = CodeUtils.LAYER_INDEX_RAYCAST_ONLY,
                    tag = "Penetrable"
                };
                var tf = go.transform;
                tf.SetParent(holder.root.transform, false);
                // Generated meshes are in the artist's rest space. The
                // inverse basis is essential, especially on the tilted ring.
                tf.localRotation = Quaternion.Inverse(mount.basis);
                tf.localPosition = tf.localRotation * (-mount.pivot);
                var hit = go.AddComponent<MeshCollider>();
                hit.convex = false;
                hit.sharedMesh = part.mesh;
                shells.Add(hit);
                custom.Add(hit);
                if (part.Belt)
                {
                    BindBelt(hit, part);
                    continue;
                }

                var armor = go.AddComponent<UniformArmor>();
                armor.Unit = owner;
                armor.ThicknessListed = part.material && !part.Core ? UniformArmor.ThicknessMode.ActualThickness : UniformArmor.ThicknessMode.RHAE;
                armor.PrimarySabotRha = part.ke;
                armor.PrimaryHeatRha = part.ce;
                armor.SecondarySabotRha = 0f;
                armor.SecondaryHeatRha = 0f;
                armor.AngleMatters = !part.Core;
                if (part.material)
                    UniformType.SetValue(armor, part.material);
                armor.SetName(variant.Year + " " + (part.Core ? variant.Era + " " : part.Case ? variant.Era + " casing " : "") + part.name);
                // The export places a casing immediately before its insert.
                if (part.Case)
                    cases[part.group][part.index] = hit;
                if (!part.Core)
                    continue;
                if (!artwork.TryGetValue(part.group, out var art) || part.index >= art.Count || view.ReactiveArt[part.group].transform.parent.parent != mount.joint || !cases[part.group][part.index])
                    throw new InvalidDataException("Unpaired ERA group " + part.group);
                IsEra.SetValue(armor, true);
                armor.UndetonatedObjects = EmptyObjects;
                armor.DetonatedObjects = EmptyObjects;
                cores.Add(armor);
                live.Add(armor, new Cassette { hit = hit, casing = cases[part.group][part.index], art = art, index = part.index });
                matched++;
            }

            if (matched != variant.Covers || artwork.Values.Sum(g => g.Count) != matched)
                throw new InvalidDataException("Incomplete ERA registration");
        }

        void InitializeShells()
        {
            // Detached holders have no IUnit parent when native Awake runs.
            foreach (var hit in shells)
            {
                var belt = hit.GetComponent<VariableArmor>();
                if (belt)
                {
                    belt.Unit = owner;
                    continue;
                }

                var armor = hit.GetComponent<UniformArmor>();
                armor.Unit = owner;
                if (!armor.enabled || !hit.enabled || !hit.sharedMesh || armor.SabotRha <= 0 || armor.HeatRha <= 0 || armor.IsEra != live.ContainsKey(armor))
                    throw new InvalidDataException("Bad shell initialization " + hit.name);
            }

            foreach (var belt in belts)
                belt.Initialize();
        }

        internal void Suspend()
        {
            foreach (var h in holders.Values)
                if (h.root)
                    h.root.SetActive(false);
        }

        internal void Resume()
        {
            Step();
            foreach (var h in holders.Values)
                if (h.root && h.follow)
                    h.root.SetActive(true);
        }

        void ReleaseShells()
        {
            foreach (var belt in belts)
                belt?.Release();
            foreach (var core in cores)
                live.Remove(core);
            cores.Clear();
            foreach (var group in artwork.Values)
                group.Release();
            artwork.Clear();
            foreach (var hit in shells)
                custom.Remove(hit);
            shells.Clear();
        }
    }
}
