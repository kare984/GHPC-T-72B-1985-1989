using System;
using System.Collections.Generic;
using System.Reflection;
using GHPC.Utility;
using GHPC.Equipment;
using GHPC.Vehicle;
using NWH.VehiclePhysics;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;
using VisualSource = GHPC.Weapons.WeaponSystem;

namespace T72B1985Mod
{
    // Optional one-shot visuals: GHPC creates these independently of the persistent
    // ParticleSystems. Only this instance's visual prefab references are redirected.
    // The inactive template never plays. Its spawned copy relays the original visual once.
    internal sealed class OneShotVisual : MonoBehaviour
    {
        public GameObject original;
        public Transform main, coax, roof;
        public int port;
        void Awake()
        {
            if (original == null)
                return;
            var pos = transform.position;
            var rot = transform.rotation;
            if (main != null && coax != null && roof != null)
            {
                int role = port >= 0 ? port : EffectPorts.Closest((pos - main.position).sqrMagnitude, (pos - coax.position).sqrMagnitude, (pos - roof.position).sqrMagnitude);
                Transform target = role == 0 ? main : (role == 1 ? coax : roof);
                if (role >= 0)
                {
                    pos = target.position;
                    rot = target.rotation;
                }
            }

            try
            {
                Object.Instantiate(original, pos, rot);
            }
            finally
            {
                Destroy(gameObject);
            }
        }
    }

    internal sealed class EffectBinding
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly FieldInfo FollowPosition = typeof(LateFollow).GetField("_localPosShift", Private);
        static readonly FieldInfo FollowRotation = typeof(LateFollow).GetField("_localRotShift", Private);
        static readonly FieldInfo ExhaustParticles = typeof(ExhaustSmoke).GetField("particleSystems", Private | BindingFlags.Public);
        static readonly FieldInfo SmokeParticles = typeof(VehicleSmokeManager).GetField("_smokeScreenEmitters", Private);
        static readonly FieldInfo SmokeRoot = typeof(VehicleSmokeManager).GetField("_smokeScreenEmitterObject", Private);
        static readonly FieldInfo Persistent = typeof(VisualSource).GetField("_muzzleEffects", Private);
        // Vehicle weapons in newer builds have persistent snow emitters and
        // no one-shot prefab array. Keep the older path optional in both directions.
        static readonly FieldInfo Snow = typeof(VisualSource).GetField("_muzzleEffectsSnow", Private);
        static readonly FieldInfo BarrelSnow = typeof(GHPC.Weapons.BarrelInfo).GetField("MuzzleEffectsSnow", Private | BindingFlags.Public);
        static readonly FieldInfo Prefabs = typeof(VisualSource).GetField("MuzzleEffectPrefabs", Private | BindingFlags.Public);
        sealed class Attached
        {
            public Transform root, anchor, parent, followTarget;
            public int port;
            public LateFollow follow;
            public Quaternion rotation, shiftRotation;
            public Vector3 position, scale, shift;
            public bool logged, detached;
            public ParticleSystem[] systems;
            public readonly List<ParticleSystem> resetShape = new List<ParticleSystem>();
            public readonly List<Vector3> oldShape = new List<Vector3>();
            public void Snap()
            {
                if (root == null || anchor == null)
                    return;
                if (follow != null)
                {
                    if (follow.FollowTarget != anchor)
                        follow.FollowTarget = anchor;
                }

                // Keep detached world-space effect roots detached so their original
                // lifecycle / LOD is unchanged. Children retain their relative offsets.
                if (detached || root.parent != anchor)
                    root.SetPositionAndRotation(anchor.position, anchor.rotation);
            }

            public void Restore()
            {
                if (root == null)
                    return;
                if (follow != null && follow.FollowTarget == anchor)
                {
                    follow.FollowTarget = followTarget;
                    FollowPosition?.SetValue(follow, shift);
                    FollowRotation?.SetValue(follow, shiftRotation);
                }

                for (int i = 0; i < resetShape.Count; i++)
                    if (resetShape[i] != null)
                    {
                        var shape = resetShape[i].shape;
                        shape.position = oldShape[i];
                    }

                if (root.parent == anchor)
                    root.SetParent(parent, false);
                if (root.parent == parent)
                {
                    root.localPosition = position;
                    root.localRotation = rotation;
                    root.localScale = scale;
                }
            }
        }

        sealed class Redirect
        {
            public VisualSource source;
            public GameObject[] original, local;
        }

        readonly Vehicle owner;
        readonly Transform[] anchors = new Transform[4];
        readonly Transform model;
        readonly List<Attached> linked = new List<Attached>();
        readonly List<Redirect> redirects = new List<Redirect>();
        readonly List<VisualSource> visuals = new List<VisualSource>();
        readonly List<ParticleSystem> particleScan = new List<ParticleSystem>();
        readonly List<VehicleController> controllers = new List<VehicleController>();
        readonly List<VehicleSmokeManager> smoke = new List<VehicleSmokeManager>();
        readonly int[] counts = new int[4];
        readonly float start;
        GameObject templates;
        float nextScan, reportAt;
        int passes;
        bool stopped, lateScan;
        public EffectBinding(Vehicle v, ExteriorRig rig)
        {
            owner = v;
            model = rig.root;
            for (int i = 0; i < 3; ++i)
                anchors[i] = rig[EffectPorts.Names[i]].joint;
            var a = rig[EffectPorts.Names[3]].joint;
            var b = rig[EffectPorts.Names[4]].joint;
            var outlet = anchors[3] = new GameObject("T72B1985_ExhaustFX").transform;
            outlet.SetParent(a, false);
            outlet.localPosition = .5f * a.InverseTransformPoint(b.position);
            // Both markers on this model face the same direction (+Z in the imported frame).
            outlet.localRotation = Quaternion.identity;
            start = Time.unscaledTime;
            reportAt = start + 2.5f;
        }

        bool Ours(Component c)
        {
            return c != null && c.GetComponentInParent<Vehicle>(true) == owner && !c.transform.IsChildOf(model);
        }

        bool FollowsOwner(LateFollow f)
        {
            if (f == null)
                return false;
            if (f.ParentUnit != null)
                return ReferenceEquals(f.ParentUnit, owner);
            return Ours(f.FollowTarget) || Ours(f.OriginalParent);
        }

        static Transform ParticleRoot(ParticleSystem ps)
        {
            var t = ps.transform;
            while (t.parent != null && t.parent.GetComponent<ParticleSystem>() != null)
                t = t.parent;
            return t;
        }

        int Nearest(Vector3 position) => EffectPorts.Closest((position - anchors[0].position).sqrMagnitude, (position - anchors[1].position).sqrMagnitude, (position - anchors[2].position).sqrMagnitude);
        void Attach(ParticleSystem ps, int port, bool screen = false)
        {
            if (ps == null || !ps.gameObject.scene.IsValid())
                return;
            Transform t = ParticleRoot(ps);
            foreach (var x in linked)
                if (x.root == t)
                    return;
            var parentUnit = t.GetComponentInParent<Vehicle>(true);
            var follow = t.GetComponent<LateFollow>();
            if ((parentUnit != null && parentUnit != owner) || (follow != null && follow.ParentUnit != null && !FollowsOwner(follow)))
                return;
            // Only move particle roots. Never move a vehicle, controller, view, collision
            // object, model joint, or the original simulation transform.
            if (t == owner.transform || t.IsChildOf(model) || model.IsChildOf(t) || t.GetComponentInChildren<Collider>(true) != null || t.GetComponentInChildren<VisualSource>(true) != null || t.GetComponentInChildren<Camera>(true) != null)
                return;
            if (port < 0)
                port = Nearest(t.position);
            if (port < 0)
                return;
            var item = new Attached
            {
                root = t,
                anchor = anchors[port],
                port = port,
                parent = t.parent,
                position = t.localPosition,
                rotation = t.localRotation,
                scale = t.localScale,
                follow = follow,
                detached = follow != null || t.parent == null,
                systems = t.GetComponentsInChildren<ParticleSystem>(true)
            };
            if (follow != null)
            {
                item.followTarget = follow.FollowTarget;
                if (FollowPosition != null)
                    item.shift = (Vector3)FollowPosition.GetValue(follow);
                if (FollowRotation != null)
                    item.shiftRotation = (Quaternion)FollowRotation.GetValue(follow);
            }

            linked.Add(item);
            if (follow != null)
            {
                FollowPosition?.SetValue(follow, Vector3.zero);
                FollowRotation?.SetValue(follow, Quaternion.identity);
            }

            if (!item.detached)
            {
                t.SetParent(item.anchor, true);
                t.localPosition = Vector3.zero;
                t.localRotation = Quaternion.identity;
            }

            if (screen)
            {
                foreach (var system in item.systems)
                {
                    var shape = system.shape;
                    if (!shape.enabled || shape.position.sqrMagnitude < .000001f)
                        continue;
                    item.resetShape.Add(system);
                    item.oldShape.Add(shape.position);
                    shape.position = Vector3.zero;
                }
            }

            item.Snap();
            MelonLogger.Msg("[T72B1985] fx root=" + t.name + " port=" + port + " particles=" + item.systems.Length + " follow=" + (follow != null));
        }

        void AttachArray(ParticleSystem[] effects, int label)
        {
            if (effects == null)
                return;
            foreach (var ps in effects)
                Attach(ps, label);
        }

        void Templates(VisualSource source, int label)
        {
            if (Prefabs == null || Prefabs.IsInitOnly || Prefabs.FieldType != typeof(GameObject[]))
                return;
            var originals = Prefabs.GetValue(source) as GameObject[];
            if (originals == null || originals.Length == 0)
                return;
            foreach (var item in redirects)
                if (item.source == source && ReferenceEquals(item.local, originals))
                    return;
            if (templates == null)
            {
                templates = new GameObject("T72B1985_VisualTemplates");
                templates.SetActive(false);
                templates.transform.SetParent(model, false);
            }

            var local = (GameObject[])originals.Clone();
            for (int i = 0; i < local.Length; i++)
            {
                if (originals[i] == null)
                    continue;
                var temp = new GameObject("T72B1985_OneShot");
                temp.transform.SetParent(templates.transform, false);
                var relay = temp.AddComponent<OneShotVisual>();
                relay.original = originals[i];
                relay.main = anchors[0];
                relay.coax = anchors[1];
                relay.roof = anchors[2];
                relay.port = label;
                local[i] = temp;
            }

            redirects.Add(new Redirect { source = source, original = originals, local = local });
            Prefabs.SetValue(source, local);
        }

        void Discover()
        {
            owner.GetComponentsInChildren<VisualSource>(true, visuals);
            foreach (var visual in visuals)
            {
                if (!Ours(visual))
                    continue;
                int label = EffectPorts.Label(visual.name);
                AttachArray(Persistent?.GetValue(visual) as ParticleSystem[], label);
                AttachArray(Snow?.GetValue(visual) as ParticleSystem[], label);
                var groups = visual.MultiBarrels;
                if (groups != null)
                    foreach (var group in groups)
                    {
                        AttachArray(group.MuzzleEffects, label);
                        AttachArray(BarrelSnow?.GetValue(group) as ParticleSystem[], label);
                    }

                if (Persistent == null && (groups == null || groups.Length == 0))
                    AttachArray(visual.MuzzleEffects, label);
                Templates(visual, label);
            }

            owner.GetComponentsInChildren<VehicleController>(true, controllers);
            foreach (var c in controllers)
            {
                if (!Ours(c))
                    continue;
                var ex = c.effects?.exhausts;
                var list = ex == null ? null : ExhaustParticles?.GetValue(ex) as IEnumerable<ParticleSystem>;
                if (list != null)
                    foreach (var p in list)
                        Attach(p, EffectPorts.Exhaust);
            }

            owner.GetComponentsInChildren<VehicleSmokeManager>(true, smoke);
            foreach (var s in smoke)
            {
                if (!Ours(s))
                    continue;
                var root = SmokeRoot?.GetValue(s) as GameObject;
                if (root != null && root.scene.IsValid())
                    foreach (var ps in root.GetComponentsInChildren<ParticleSystem>(true))
                        Attach(ps, EffectPorts.Exhaust, true);
                var cached = SmokeParticles?.GetValue(s) as ParticleSystem[];
                if (cached != null)
                    foreach (var ps in cached)
                        Attach(ps, EffectPorts.Exhaust, true);
            }

            owner.GetComponentsInChildren<ParticleSystem>(true, particleScan);
            foreach (var ps in particleScan)
                if (Ours(ps) && ps.name.IndexOf("Exhaust", StringComparison.OrdinalIgnoreCase) >= 0)
                    Attach(ps, EffectPorts.Exhaust);
            // The heat-haze sibling can already have been unparented by LateFollow.
            // Recover it once after the scene is populated, never globally per frame.
            if (!lateScan && Time.unscaledTime - start > 4f)
            {
                lateScan = true;
                foreach (var f in Object.FindObjectsByType<LateFollow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (f == null || !FollowsOwner(f))
                        continue;
                    var emitter = f.GetComponent<ParticleSystem>();
                    if (emitter != null && emitter.name.IndexOf("Exhaust", StringComparison.OrdinalIgnoreCase) >= 0)
                        Attach(emitter, EffectPorts.Exhaust);
                }
            }
        }

        public void Step()
        {
            if (stopped)
                return;
            try
            {
                float now = Time.unscaledTime;
                if (now >= nextScan)
                {
                    nextScan = now + (now - start < 8f ? .55f : 4f);
                    for (int i = linked.Count - 1; i >= 0; --i)
                        if (linked[i].root == null)
                            linked.RemoveAt(i);
                    Discover();
                }

                bool audit = passes < 4 && now >= reportAt;
                if (audit)
                    Array.Clear(counts, 0, counts.Length);
                float error = 0;
                foreach (var item in linked)
                {
                    if (item.root == null)
                        continue;
                    item.Snap();
                    if (!item.logged)
                    {
                        foreach (var ps in item.systems)
                        {
                            if (ps == null || !ps.isPlaying || ps.particleCount == 0)
                                continue;
                            item.logged = true;
                            MelonLogger.Msg("[T72B1985] fx active port=" + item.port + " root=" + item.root.name + " errorMm=" + (1000f * Vector3.Distance(item.root.position, item.anchor.position)).ToString("F2"));
                            break;
                        }
                    }

                    if (!audit)
                        continue;
                    counts[item.port]++;
                    error = Mathf.Max(error, Vector3.Distance(item.root.position, item.anchor.position));
                }

                if (audit)
                {
                    ++passes;
                    reportAt = now + (passes == 1 ? 5f : 12f);
                    MelonLogger.Msg("[T72B1985] fx check main=" + counts[0] + " coax=" + counts[1] + " roof=" + counts[2] + " exhaust=" + counts[3] + " oneshotSets=" + redirects.Count + " maxErrorMm=" + (error * 1000f).ToString("F2"));
                }
            }
            catch (Exception e)
            {
                MelonLogger.Error("[T72B1985] effect binding failed: " + e);
                Release();
            }
        }

        public void Release()
        {
            if (stopped)
                return;
            stopped = true;
            for (int i = redirects.Count - 1; i >= 0; --i)
            {
                var r = redirects[i];
                if (r.source != null && ReferenceEquals(Prefabs?.GetValue(r.source), r.local))
                    Prefabs.SetValue(r.source, r.original);
            }

            if (templates != null)
                Object.Destroy(templates);
            foreach (var item in linked)
                item.Restore();
            linked.Clear();
        }
    }
}
