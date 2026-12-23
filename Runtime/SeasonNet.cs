using System;
using GHPC;
using MelonLoader;
using UnityEngine;

namespace T72B1985Mod
{
    // Both seasons share the same two fitted meshes. No collision or gameplay layers.
    internal sealed class SeasonNet
    {
        static Material summer;
        static readonly int drift = Shader.PropertyToID("_Drift"), prior = Shader.PropertyToID("_PrevDrift");
        readonly ExteriorRig rig;
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        MeshRenderer hull, turret;
        float check;
        bool failed, shown, sampled;
        bool hullChanged, topChanged;
        Vector3 position, velocity;
        Vector4 prevHull, prevTop;
        internal SeasonNet(ExteriorRig value)
        {
            rig = value;
        }

        MeshRenderer Fit(string part, string bone, Mesh mesh, Material material)
        {
            var go = new GameObject(rig.Variant.Key + " field net " + part);
            go.layer = rig.root.gameObject.layer;
            rig[bone].Mount(go.transform, Vector3.zero);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
            return r;
        }

        void Display(bool draw)
        {
            if (!hull || !turret)
                return;
            hull.enabled = turret.enabled = draw;
            hull.forceRenderingOff = turret.forceRenderingOff = !draw;
            shown = draw;
        }

        void UpdateFabric()
        {
            if (!summer)
                summer = SeasonFinish.Asset<Material>("leaf.mat");
            if (!summer || !summer.shader || !summer.shader.isSupported)
                throw new InvalidOperationException("Missing cloth shader");
            var material = SeasonFinish.Fabric(summer, false);
            if (!hull || !turret)
            {
                var h = SeasonFinish.Asset<Mesh>("hull" + rig.Variant.Year + ".asset");
                var t = SeasonFinish.Asset<Mesh>("top" + rig.Variant.Year + ".asset");
                if (!h || !t)
                    throw new InvalidOperationException("Missing net mesh");
                if (!hull)
                    hull = Fit("hull", "ArmatureRoot", h, material);
                if (!turret)
                    turret = Fit("turret", "bone_turret", t, material);
                MelonLogger.Msg("[" + rig.Variant.Key + "] field nets " + h.name + " " + t.name);
            }

            if (hull.sharedMaterial != material || turret.sharedMaterial != material)
                hull.sharedMaterial = turret.sharedMaterial = material;
        }

        void WriteMotion(MeshRenderer r, Vector4 previous, Vector4 current)
        {
            block.SetVector(prior, previous);
            block.SetVector(drift, current);
            r.SetPropertyBlock(block);
        }

        // A motion vector describes just one rendered frame. If the simulation
        // stops, the camera can still move, but the fabric itself must not.
        void Hold(MeshRenderer r, Vector4 current, ref bool changed)
        {
            if (!changed)
                return;
            if (current.Equals(Vector4.zero))
                r.SetPropertyBlock(null);
            else
                WriteMotion(r, current, current);
            changed = false;
        }

        void Move(MeshRenderer r, ref Vector4 last, ref bool changed, Vector3 lag, float dt)
        {
            var d = r.transform.InverseTransformDirection(lag);
            var next = Vector4.Lerp(last, new Vector4(d.x, d.y, d.z, 0), 1 - Mathf.Exp(-8 * dt));
            if (next.sqrMagnitude < 1e-8f)
                next = Vector4.zero;
            if (next.Equals(last))
            {
                Hold(r, last, ref changed);
                return;
            }

            // Keep the last transition back to rest for one frame.
            WriteMotion(r, last, next);
            last = next;
            changed = true;
        }

        internal void Step(bool inspecting)
        {
            if (failed)
                return;
            float real = Time.unscaledTime;
            var camera = GHPC.Camera.CameraManager.MainCam;
            float square = camera ? (rig.root.position - camera.transform.position).sqrMagnitude : 0f;
            bool draw = !inspecting && PairPreferences.NetEnabled && square < (shown ? 420 * 420 : 380 * 380);
            if (draw && (real >= check || !shown))
            {
                check = real + .3f;
                try
                {
                    UpdateFabric();
                }
                catch (Exception e)
                {
                    failed = true;
                    Display(false);
                    MelonLogger.Warning("[" + rig.Variant.Key + "] Skipping cosmetic net (" + e.Message + ")");
                    return;
                }
            }

            if (shown != draw || (hull && turret && (hull.enabled != draw || turret.enabled != draw)))
                Display(draw);
            if (!shown || square > 110 * 110)
            {
                if (sampled)
                {
                    hull.SetPropertyBlock(null);
                    turret.SetPropertyBlock(null);
                    prevHull = prevTop = Vector4.zero;
                    hullChanged = topChanged = false;
                }

                sampled = false;
                return;
            }

            float dt = Time.deltaTime;
            var p = rig.root.position;
            bool discontinuity = !sampled || dt > .15f || (position - p).sqrMagnitude > 9;
            if (dt <= 0 || discontinuity)
            {
                Hold(hull, prevHull, ref hullChanged);
                Hold(turret, prevTop, ref topChanged);
                if (discontinuity)
                    velocity = Vector3.zero;
                sampled = true;
                position = p;
                return;
            }

            var v = (p - position) / dt;
            var lag = Vector3.ClampMagnitude((velocity - v) * (.01f / dt), .125f);
            position = p;
            velocity = Vector3.Lerp(velocity, v, 1 - Mathf.Exp(-12 * dt));
            Move(hull, ref prevHull, ref hullChanged, lag, dt);
            Move(turret, ref prevTop, ref topChanged, lag, dt);
        }
    }
}
