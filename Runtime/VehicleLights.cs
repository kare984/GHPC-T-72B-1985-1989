using System;
using System.Collections.Generic;
using GHPC;
using GHPC.Effects;
using GHPC.Equipment;
using GHPC.Equipment.Lamps;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace T72B1985Mod
{
    // Model-space glass centres. Keep the game's electrical circuits, damage
    // states, vision bands and range clipping. Only the fixtures move.
    internal sealed class VehicleLights
    {
        static readonly System.Reflection.FieldInfo LightList = AccessTools.Field(typeof(LightBandExclusiveItem), "_lights");
        static readonly System.Reflection.FieldInfo Values = AccessTools.Field(typeof(MergedVehicleNumberControl), "_allValues");
        readonly Vehicle owner;
        readonly CompositeView inspection;
        readonly Transform[] sockets = new Transform[8];
        readonly Renderer[] lenses = new Renderer[8];
        readonly List<Emitter> emitters = new List<Emitter>(9);
        readonly ConvoyPanel panel = new ConvoyPanel();
        readonly Transform plate;
        readonly Renderer numberFace;
        LightBandExclusiveItem hullControl, turretControl, numberControl, irControl;
        MergedVehicleNumberControl numberSource;
        int lastNumber = -1;
        float nextCheck;
        bool ready;
        static bool Lit(LightBandExclusiveItem c) => c && c.SwitchedOn && c.isActiveAndEnabled;
        sealed class Emitter
        {
            internal readonly Light source;
            readonly Transform socket;
            readonly Vector3 position;
            readonly Quaternion rotation;
            readonly LightRenderMode mode;
            readonly int mask;
            readonly float distance;
            public Emitter(Light l, Transform anchor, float offset)
            {
                source = l;
                socket = anchor;
                distance = offset;
                position = l.transform.localPosition;
                rotation = l.transform.localRotation;
                mask = l.cullingMask;
                mode = l.renderMode;
            }

            public void Sync(bool inspecting)
            {
                if (!source || !socket)
                    return;
                source.transform.SetPositionAndRotation(socket.position + socket.forward * distance, socket.rotation);
                int next = inspecting ? 0 : mask;
                if (source.cullingMask != next)
                    source.cullingMask = next;
                if (source.type == LightType.Spot && source.renderMode != LightRenderMode.ForcePixel)
                    source.renderMode = LightRenderMode.ForcePixel;
            }

            public void Restore()
            {
                if (!source)
                    return;
                source.transform.localPosition = position;
                source.transform.localRotation = rotation;
                source.cullingMask = mask;
                source.renderMode = mode;
            }
        }

        public VehicleLights(Vehicle owner, ExteriorRig rig, CompositeView inspection)
        {
            this.owner = owner;
            this.inspection = inspection;
            bool late = rig.Variant.Is89;
            var hull = rig["ArmatureRoot"];
            Place(0, hull, new Vector3(-.96643f, 1.37239f, 2.374405f), Vector3.forward);
            Place(1, hull, new Vector3(.96657f, 1.37186f, 2.37453f), Vector3.forward);
            Place(2, hull, new Vector3(-1.01923f, 1.387f, 2.18428f), new Vector3(-.81915f, 0, -.57358f));
            Place(3, hull, new Vector3(1.014f, 1.38704f, 2.17662f), new Vector3(.732f, 0, -.6814f));
            Place(4, hull, new Vector3(-1.20119f, 1.25638f, -3.19341f), Vector3.back);
            Place(5, hull, late ? new Vector3(1.20073f, 1.24647f, -3.11233f) : new Vector3(1.17098f, 1.25580f, -3.19329f), Vector3.back);
            Place(6, rig["bone_turret"], late ? new Vector3(-.35244f, 2.27963f, -.85144f) : new Vector3(-.35241f, 2.27973f, -.85076f), new Vector3(0, .021f, -.99978f));
            plate = new GameObject(rig.Variant.Year + " stencil holder").transform;
            var frame = rig["ex_decor_11"];
            plate.gameObject.layer = frame.joint.gameObject.layer;
            frame.Mount(plate, late ? new Vector3(-.44892f, 2.18220f, -.92461f) : new Vector3(-.44892f, 2.18218f, -.92465f));
            plate.localRotation = Quaternion.Inverse(frame.basis) * Quaternion.LookRotation(late ? new Vector3(.0098f, .046f, -.9989f) : new Vector3(0, .0441f, -.999f), Vector3.up);
            numberFace = Surface(plate, rig.Variant.Year + " convoy number", panel.mesh, 1, .0023f);
            if (late)
                Place(7, rig["bone_gun_roller_02"], new Vector3(.55728f, 1.77191f, 1.64752f), Vector3.forward);
            else
                Place(7, rig["bone_gun_roller_02"], new Vector3(.56653f, 1.7635f, 1.6177f), new Vector3(0, -.0253f, .9997f));
        }

        void Place(int index, ExteriorRig.Node node, Vector3 center, Vector3 normal)
        {
            var anchor = new GameObject(inspection.Rig.Variant.Year + (index == 7 ? " LUNA" : " GST " + index)).transform;
            anchor.gameObject.layer = node.joint.gameObject.layer;
            node.Mount(anchor, center);
            anchor.localRotation = Quaternion.Inverse(node.basis) * Quaternion.LookRotation(normal, Vector3.up);
            sockets[index] = anchor;
            float width = index == 7 ? (inspection.Rig.Variant.Is89 ? .335f : .277f) : index == 6 ? .042f : .046f;
            lenses[index] = Surface(anchor, inspection.Rig.Variant.Year + " glass " + index, ConvoyGlass.Lens(), width, .002f);
        }

        static Renderer Surface(Transform parent, string name, Mesh mesh, float width, float depth)
        {
            var t = new GameObject(name).transform;
            t.gameObject.layer = parent.gameObject.layer;
            t.SetParent(parent, false);
            t.localPosition = Vector3.forward * depth;
            t.localScale = Vector3.one * width;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        void Bind()
        {
            foreach (var manager in owner.GetComponentsInChildren<EquipmentManager>(true))
            {
                if (manager.AllLamps == null)
                    continue;
                foreach (var info in manager.AllLamps)
                {
                    if (info == null || info.Lamps == null)
                        continue;
                    foreach (var c in info.Lamps)
                    {
                        if (!c)
                            continue;
                        bool hull = c.name == "GST Markers", turret = c.name == "turret marker lamps";
                        if (c.name == "Convoy Lights control")
                            numberControl = c;
                        if (hull)
                            hullControl = c;
                        if (turret)
                            turretControl = c;
                        if (!hull && !turret && info.Type != LampType.GunnerSpotlight)
                            continue;
                        var list = LightList?.GetValue(c) as Light[];
                        if (list == null)
                            continue;
                        foreach (var l in list)
                        {
                            if (!l || l.GetComponentInParent<Vehicle>(true) != owner)
                                continue;
                            int index;
                            if (hull)
                            {
                                int side = l.name.EndsWith("(1)", StringComparison.Ordinal) ? 1 : 0;
                                if (l.name.StartsWith("GST light green", StringComparison.Ordinal))
                                    index = side;
                                else if (l.name.StartsWith("GST light yellow", StringComparison.Ordinal))
                                    index = side + 2;
                                else if (l.name.StartsWith("GST light red", StringComparison.Ordinal))
                                    index = side + 4;
                                else
                                    continue;
                            }
                            else if (turret)
                                index = 6;
                            else if (l.type == LightType.Spot && c.ShowInNightVision && !c.ShowInStandard)
                            {
                                irControl = c;
                                index = 7;
                            }
                            else
                                continue;
                            bool have = false;
                            foreach (var e in emitters)
                                if (e.source == l)
                                {
                                    have = true;
                                    break;
                                }

                            if (have)
                                continue;
                            bool number = turret && l.name == "numbers glow";
                            emitters.Add(new Emitter(l, number ? plate : sockets[index], number ? .045f : index == 7 ? .026f : .018f));
                        }
                    }
                }
            }

            foreach (var nc in owner.GetComponentsInChildren<MergedVehicleNumberControl>(true))
                if (nc.Meshes != null)
                    foreach (var mesh in nc.Meshes)
                        if (mesh && mesh.name == "convoy number lights")
                        {
                            numberSource = nc;
                            break;
                        }

            ready = emitters.Count >= 9 && numberSource && numberControl && hullControl && turretControl && irControl;
            if (ready)
                MelonLogger.Msg("[" + inspection.Rig.Variant.Key + "] GST x6, turret ID and linked LUNA registered, native lights=" + emitters.Count);
        }

        void RefreshNumber()
        {
            int[] values = numberSource ? Values?.GetValue(numberSource) as int[] : null;
            int id = -1;
            if (values != null && values.Length == 3 && (uint)values[0] < 10 && (uint)values[1] < 10 && (uint)values[2] < 10)
                id = values[0] * 100 + values[1] * 10 + values[2];
            if (id == lastNumber)
                return;
            if (id >= 0)
                panel.Stamp(values);
            lastNumber = id;
        }

        static void Paint(Renderer r, int tint, bool on, bool visible)
        {
            if (!r)
                return;
            if (visible)
            {
                var mat = ConvoyGlass.Surface(tint, on);
                if (r.sharedMaterial != mat)
                    r.sharedMaterial = mat;
            }

            if (r.enabled != visible)
                r.enabled = visible;
        }

        internal void Step()
        {
            if (Time.unscaledTime >= nextCheck)
            {
                nextCheck = Time.unscaledTime + 1f;
                if (!ready)
                    Bind();
                RefreshNumber();
            }

            bool hide = AarController.ShowXray || AarController.InAar || (inspection && inspection.Inspecting);
            foreach (var e in emitters)
                e.Sync(hide);
            bool hull = Lit(hullControl), turret = Lit(turretControl);
            for (int i = 0; i < 6; i++)
                Paint(lenses[i], i < 2 ? 1 : i < 4 ? 2 : 0, hull, !hide);
            Paint(lenses[6], 3, turret, !hide);
            bool show = !hide && lastNumber >= 0;
            var material = panel.Surface(turret && Lit(numberControl));
            if (numberFace.sharedMaterial != material)
                numberFace.sharedMaterial = material;
            if (numberFace.enabled != show)
                numberFace.enabled = show;
            Paint(lenses[7], 4, true, !hide && Lit(irControl));
        }

        internal void Suspend()
        {
            foreach (var e in emitters)
                e.Restore();
            foreach (var r in lenses)
                if (r)
                    r.enabled = false;
            if (numberFace)
                numberFace.enabled = false;
        }

        internal void Release()
        {
            Suspend();
            foreach (var t in sockets)
                if (t)
                    UnityEngine.Object.Destroy(t.gameObject);
            if (plate)
                UnityEngine.Object.Destroy(plate.gameObject);
            panel.Release();
        }
    }
}
