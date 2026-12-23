using System;
using System.Linq;
using System.Reflection;
using GHPC.Equipment;
using GHPC.Vehicle;
using MelonLoader;
using UnityEngine;
using Slot = GHPC.Equipment.VehicleSmokeManager.SmokeSlot;
using Salvo = GHPC.Equipment.VehicleSmokeManager.SmokePattern;

namespace T72B1985Mod
{
    // Rim centres measured independently on each T72M exterior. The two models
    // agree within .03 mm. The emitter origins are inside, not at the mouths.
    internal sealed class SmokeTubes
    {
        static readonly Vector3[] lips =
        {
            new Vector3(-1.16138f, 2.06926f, .30416f),
            new Vector3(-1.28212f, 2.07523f, .30763f),
            new Vector3(-1.41683f, 2.07975f, .30748f),
            new Vector3(-1.31660f, 1.93890f, .36984f),
            new Vector3(-1.43770f, 1.94361f, .36670f),
            new Vector3(-1.56090f, 1.94672f, .36511f),
            new Vector3(-1.54512f, 1.80983f, .43015f),
            new Vector3(-1.42480f, 1.81162f, .43413f)
        };
        static readonly Vector3[] axes =
        {
            new Vector3(.0548f, .6853f, .7262f),
            new Vector3(.0548f, .6854f, .7261f),
            new Vector3(-.0073f, .6878f, .7259f),
            new Vector3(.0081f, .6946f, .7193f),
            new Vector3(.0084f, .6944f, .7195f),
            new Vector3(.0082f, .6945f, .7195f),
            new Vector3(-.0345f, .6858f, .7270f),
            new Vector3(-.0343f, .6858f, .7270f)
        };
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo Slots = typeof(VehicleSmokeManager).GetField("_smokeSlots", flags), Groups = typeof(VehicleSmokeManager).GetField("_smokeGroups", flags), Current = typeof(VehicleSmokeManager).GetField("_currentSmokeGroupIndex", flags);
        readonly Vehicle vehicle;
        readonly ExteriorRig rig;
        readonly Transform[] mounts = new Transform[8];
        VehicleSmokeManager manager;
        Slot[] previous, installed;
        Salvo[] patterns;
        bool failed;
        float next;
        internal SmokeTubes(Vehicle owner, ExteriorRig frame)
        {
            vehicle = owner;
            rig = frame;
        }

        internal void Step(bool hidden)
        {
            if (failed)
                return;
            if (installed == null)
            {
                if (Time.unscaledTime < next)
                    return;
                next = Time.unscaledTime + .4f;
                if (!manager)
                    manager = vehicle.GetComponentsInChildren<VehicleSmokeManager>(true).FirstOrDefault(s => s.HasSmokeLauncher && s.PoolObject);
                if (!manager || !manager.IsInitialized)
                    return;
                try
                {
                    Install();
                }
                catch (Exception ex)
                {
                    failed = true;
                    Release();
                    MelonLogger.Warning("[" + rig.Variant.Key + "] Smoke rack unavailable: " + ex.Message);
                    return;
                }
            }

            for (int i = 0; i < installed.Length; i++)
            {
                var slot = installed[i];
                if (!slot.DisplayBone)
                    continue;
                var scale = !hidden && slot.Rounds > 0 ? Vector3.one : Vector3.zero;
                if (slot.DisplayBone.localScale != scale)
                    slot.DisplayBone.localScale = scale;
            }
        }

        void Install()
        {
            previous = (Slot[])Slots.GetValue(manager);
            patterns = (Salvo[])Groups.GetValue(manager);
            if (previous == null || previous.Length < 8 || patterns == null)
                throw new InvalidOperationException("No native smoke rack");
            var groups = patterns.Select(g => new Salvo { SmokePatternData = g.SmokePatternData.Where(p => p.SmokeSlotIndex >= 0 && p.SmokeSlotIndex < 8).ToArray() }).Where(g => g.SmokePatternData.Length > 0).ToArray();
            if (groups.Length != 2 || groups.Any(g => g.SmokePatternData.Length != 4) || groups.SelectMany(g => g.SmokePatternData).Select(p => p.SmokeSlotIndex).Distinct().Count() != 8)
                throw new InvalidOperationException("Unexpected native salvos");
            var slots = new Slot[8];
            for (int i = 0; i < 8; i++)
            {
                var node = rig["emtr_mortar_flame_" + (i + 1).ToString("00")];
                var t = mounts[i] = new GameObject(rig.Variant.Key + " smoke mouth " + (i + 1)).transform;
                node.Mount(t, lips[i] + axes[i] * .004f);
                t.localRotation *= Quaternion.LookRotation(axes[i], Vector3.up);
                t.gameObject.layer = rig.root.gameObject.layer;
                var display = Visual(manager.PoolObject, t);
                var src = previous[i];
                slots[i] = new Slot
                {
                    SpawnLocation = t,
                    DisplayBone = display,
                    ScaleBoneToZero = true,
                    DisableVisualOnUse = false,
                    Angle = src.Angle,
                    InitialImpulse = src.InitialImpulse,
                    Rounds = Mathf.Clamp(src.Rounds, 0, 1)
                };
            }

            installed = slots;
            Slots.SetValue(manager, slots);
            Groups.SetValue(manager, groups);
            if (manager.CurrentSmokeGroupIndex >= groups.Length)
                Current.SetValue(manager, 0);
            MelonLogger.Msg("[" + rig.Variant.Key + "] smoke " + manager.PoolObject.name + " loaded=" + slots.Sum(p => p.Rounds) + " native salvos=4+4");
        }

        // Copy only the visible mesh. The game's own pool launches real rounds.
        static Transform Visual(GameObject prefab, Transform mouth)
        {
            Transform root = new GameObject("Loaded smoke grenade").transform;
            root.SetParent(mouth, false);
            root.gameObject.layer = mouth.gameObject.layer;
            Bounds box = new Bounds();
            bool found = false;
            foreach (var f in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = f.GetComponent<MeshRenderer>();
                if (!f.sharedMesh || !renderer || !renderer.enabled || renderer.forceRenderingOff)
                    continue;
                var matrix = prefab.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var child = new GameObject(f.name).transform;
                child.SetParent(root, false);
                child.gameObject.layer = mouth.gameObject.layer;
                child.localPosition = matrix.GetColumn(3);
                child.localRotation = matrix.rotation;
                child.localScale = matrix.lossyScale;
                child.gameObject.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                child.gameObject.AddComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
                var b = f.sharedMesh.bounds;
                for (int j = 0; j < 8; j++)
                {
                    var p = matrix.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((j & 1) == 0 ? -1 : 1, (j & 2) == 0 ? -1 : 1, (j & 4) == 0 ? -1 : 1)));
                    if (!found)
                    {
                        box = new Bounds(p, Vector3.zero);
                        found = true;
                    }
                    else
                        box.Encapsulate(p);
                }
            }

            if (!found)
                throw new InvalidOperationException("Smoke prefab has no mesh");
            root.localPosition = new Vector3(-box.center.x, -box.center.y, -box.max.z - .006f);
            return root;
        }

        internal void Release()
        {
            if (manager && installed != null && ReferenceEquals(Slots.GetValue(manager), installed))
            {
                for (int i = 0; i < installed.Length; i++)
                    previous[i].Rounds = installed[i].Rounds;
                Slots.SetValue(manager, previous);
                Groups.SetValue(manager, patterns);
            }

            installed = null;
            foreach (var t in mounts)
                if (t)
                    UnityEngine.Object.Destroy(t.gameObject);
        }
    }
}
