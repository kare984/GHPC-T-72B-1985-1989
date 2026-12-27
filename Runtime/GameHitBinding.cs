using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using GHPC;
using GHPC.Equipment;
using GHPC.Utility;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;
using U = UnityEngine.Object;

namespace T72B1985Mod
{
    // Runtime adapter to native GHPC game components, not a custom penetration model.
    // Detached kinematic holders avoid modifying the vehicle's driving rigidbody.
    internal sealed partial class GameHitBinding
    {
        sealed class Holder
        {
            internal Rigidbody body;
            internal GameObject root;
            internal Transform follow;
        }

        static readonly HashSet<Collider> custom = new HashSet<Collider>();
        readonly Vehicle owner;
        readonly CompositeView view;
        readonly Dictionary<Transform, Holder> holders = new Dictionary<Transform, Holder>();
        readonly List<MeshCollider> proxies = new List<MeshCollider>();
        readonly List<Mesh> generated = new List<Mesh>();
        ArmorCodexScriptable material;
        static readonly FieldInfo MaterialField = typeof(VariableArmor).GetField("_armorType", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo CloneColliderField = typeof(VariableArmor).GetField("_cloneCollider", BindingFlags.Instance | BindingFlags.NonPublic);
        internal static bool Owns(Collider c) => c && custom.Contains(c);
        internal MeshCollider[] Proxies => proxies.ToArray();

        internal GameHitBinding(Vehicle vehicle, CompositeView inspection)
        {
            owner = vehicle;
            view = inspection;
            if (!owner || !view || view.HitArt.Count != 78 || !ConstantsAndInfoManager.Instance)
                throw new InvalidDataException("Missing own composite art or scene services");
            try
            {
                var variant = view.Rig.Variant;
                var catalog = ArmorValueCatalog.Read(variant.Is89);
                var rows = catalog.entries.Where(e => e.category == "composite").SelectMany(e => e.partGameValues).ToArray();
                if (rows.Length != 78 || rows.Select(p => p.file).Distinct().Count() != 78 || rows.Any(p => !view.HitArt.ContainsKey(p.file)))
                    throw new InvalidDataException("Game configuration/art mismatch");
                // Never give visual-only spacers a collider, even if a stale
                // override accidentally supplies a number for a display row.
                var active = rows.Where(p => p.sourceMode != "DisplayOnly").ToArray();
                if (view.HitMeshes == null || active.Length != 74 || active.Any(p => !view.HitMeshes.ContainsKey(p.file) || p.configuredMode != null || (p.sourceMode != "VariableArmor" && ((p.sourceMode != "UniformArmor" && p.sourceMode != "UserOverride") || !p.ke.HasValue || !p.ce.HasValue))))
                    throw new InvalidDataException("Expected the unmodified B3A composite profile and separate 1985 guard");
                var materialRef = catalog.b3aCompositeGameReference;
                var m = materialRef?.sourceMaterial;
                if (m == null || MaterialField == null || CloneColliderField == null || m.ThicknessSource != "Multipliers" || m.RhaeMultiplierKe <= 0 || m.RhaeMultiplierCe <= 0)
                    throw new InvalidDataException("Game material configuration unavailable");
                material = ScriptableObject.CreateInstance<ArmorCodexScriptable>();
                material.name = view.Rig.Variant.Key + "_GameMaterial";
                material.ArmorType = new ArmorType
                {
                    Name = variant.Key + " game material",
                    ThicknessSource = ArmorType.RhaSource.Multipliers,
                    RhaeMultiplierKe = m.RhaeMultiplierKe,
                    RhaeMultiplierCe = m.RhaeMultiplierCe,
                    CanShatterLongRods = m.CanShatterLongRods,
                    CanRicochet = m.CanRicochet,
                    NormalizesHits = m.NormalizesHits
                };
                int fixedCount = 0, variableCount = 0;
                foreach (var set in active.GroupBy(p => p.sourceId == "H01" ? "Shared_H01" : p.file))
                {
                    var parts = set.ToArray();
                    var p = parts[0];
                    var visual = view.HitArt[p.file];
                    var target = visual.transform.parent.parent;
                    var holder = GetHolder(target);
                    var go = new GameObject(view.Rig.Variant.Key + "_Hit_" + set.Key)
                    {
                        layer = CodeUtils.LAYER_INDEX_RAYCAST_ONLY,
                        tag = "Penetrable"
                    };
                    go.transform.SetParent(holder.root.transform, false);
                    go.transform.localPosition = target.InverseTransformPoint(visual.transform.position);
                    go.transform.localRotation = Quaternion.Inverse(target.rotation) * visual.transform.rotation;
                    go.transform.localScale = Vector3.one;
                    Mesh mesh = view.HitMeshes[p.file];
                    if (parts.Length > 1)
                    {
                        if (parts.Any(x => x.ke != p.ke || x.ce != p.ce || view.HitArt[x.file].transform.parent.parent != target))
                            throw new InvalidDataException("Inconsistent shared source definition");
                        mesh = new Mesh
                        {
                            name = view.Rig.Variant.Key + "_SharedGameArt"
                        };
                        generated.Add(mesh);
                        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                        mesh.CombineMeshes(parts.Select(x => new CombineInstance { mesh = view.HitMeshes[x.file], transform = visual.transform.worldToLocalMatrix * view.HitArt[x.file].transform.localToWorldMatrix }).ToArray(), true, true);
                        mesh.RecalculateBounds();
                    }

                    if (!mesh || mesh.vertexCount < 3)
                        throw new InvalidDataException("Empty game proxy art");
                    var collider = go.AddComponent<MeshCollider>();
                    collider.convex = false;
                    collider.sharedMesh = mesh;
                    proxies.Add(collider);
                    custom.Add(collider);
                    if (p.sourceMode == "VariableArmor")
                    {
                        if (p.sharedGameReference != materialRef.referenceId || p.ke.HasValue || p.ce.HasValue)
                            throw new InvalidDataException("Invalid shared game reference");
                        // The GHPC component initializes its own companion collider
                        // from a MeshFilter during Awake. Keep this proxy invisible,
                        // but supply the native component's required render-side data.
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var hidden = go.AddComponent<MeshRenderer>();
                        hidden.sharedMaterials = visual.GetComponent<MeshRenderer>().sharedMaterials;
                        hidden.enabled = false;
                        hidden.forceRenderingOff = true;
                        var a = go.AddComponent<VariableArmor>();
                        a.CreateRenderer = false;
                        a.CopyMaterials = false;
                        MaterialField.SetValue(a, material);
                        a.Unit = owner;
                        a.SetName(variant.Year + " " + p.file);
                        ++variableCount;
                    }
                    else
                    {
                        var a = go.AddComponent<UniformArmor>();
                        a.Unit = owner;
                        a.PrimarySabotRha = (float)p.ke.Value;
                        a.PrimaryHeatRha = (float)p.ce.Value;
                        a.SecondarySabotRha = 0f;
                        a.SecondaryHeatRha = 0f;
                        a.AngleMatters = true;
                        a.SetName(variant.Year + " " + (p.sourceId ?? "guard"));
                        ++fixedCount;
                    }
                }

                // Five hull plates, three turret sections and the independent carousel guard.
                if (fixedCount != 9 || variableCount != 64 || holders.Count != 2)
                    throw new InvalidDataException("Incomplete game hit binding");
                BindShells(catalog.entries.Single(e => e.category == "reactive"));
                Resume();
                InitializeShells();
                // Native component Awake can resolve ownership from its hierarchy;
                // detached game holders must explicitly rebind after activation.
                int initializedShared = 0;
                foreach (var c in proxies)
                {
                    var fixedArmor = c.GetComponent<UniformArmor>();
                    if (fixedArmor)
                        fixedArmor.Unit = owner;
                    var sharedArmor = c.GetComponent<VariableArmor>();
                    if (sharedArmor)
                    {
                        sharedArmor.Unit = owner;
                        var companion = CloneColliderField.GetValue(sharedArmor) as MeshCollider;
                        if (!sharedArmor.enabled || !companion || !companion.sharedMesh || companion.gameObject.layer == c.gameObject.layer)
                            throw new InvalidDataException("Native shared game component failed to initialize: " + c.name);
                        ++initializedShared;
                    }
                }

                if (initializedShared != variableCount)
                    throw new InvalidDataException("Incomplete native shared game initialization");
                view.CompositeBound = true;
                MelonLogger.Msg("[" + variant.Key + "] native game hit binding fixed=" + fixedCount + " shared=" + variableCount + " initializedShared=" + initializedShared + " detachedHolders=" + holders.Count + " exterior=" + (shells.Count - 2 * cores.Count) + " " + variant.Profile + "=" + cores.Count + " casings=" + cores.Count);
            }
            catch
            {
                Release();
                throw;
            }
        }

        Holder GetHolder(Transform target)
        {
            if (!target)
                throw new InvalidDataException("Missing game proxy animation target");
            if (holders.TryGetValue(target, out var h))
                return h;
            var root = new GameObject(view.Rig.Variant.Key + "_GameHitHolder")
            {
                layer = CodeUtils.LAYER_INDEX_RAYCAST_ONLY
            };
            root.SetActive(false);
            root.transform.SetPositionAndRotation(target.position, target.rotation);
            root.transform.localScale = target.lossyScale;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.interpolation = RigidbodyInterpolation.None;
            h = new Holder
            {
                root = root,
                follow = target
            };
            h.body = rb;
            holders.Add(target, h);
            return h;
        }

        internal void SyncBodies()
        {
            // Updating the independent kinematic bodies directly makes their
            // shapes queryable immediately, without a global SyncTransforms.
            foreach (var h in holders.Values)
                if (h.body && h.follow)
                {
                    var p = h.follow.position;
                    var q = h.follow.rotation;
                    // Rigidbody setters update the physics scene, while GHPC
                    // also reads the Transform directly during a hit.
                    h.root.transform.SetPositionAndRotation(p, q);
                    h.body.position = p;
                    h.body.rotation = q;
                }
        }

        internal void Step()
        {
            foreach (var h in holders.Values)
                if (h.root && h.follow)
                    h.root.transform.SetPositionAndRotation(h.follow.position, h.follow.rotation);
        }

        internal void Release()
        {
            if (view)
                view.CompositeBound = false;
            ReleaseInterior();
            ReleaseShells();
            foreach (var c in proxies)
                custom.Remove(c);
            proxies.Clear();
            foreach (var h in holders.Values)
                if (h.root)
                {
                    h.root.SetActive(false);
                    U.Destroy(h.root);
                }

            holders.Clear();
            foreach (var mesh in generated)
                if (mesh)
                    U.Destroy(mesh);
            generated.Clear();
            if (material)
                U.Destroy(material);
            material = null;
        }
    }
}
