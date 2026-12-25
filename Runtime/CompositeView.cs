using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace T72B1985Mod
{
    // Display state is per instance. No physics shapes or shared template materials.
    internal sealed class CompositeView : MonoBehaviour
    {
        [Serializable]
        internal class Map
        {
            public string source; public Entry[] groups;
        }
        [Serializable]
        internal class Entry
        {
            public string collection, group, swatch; public string[] files;
        }
        sealed class Skin
        {
            public Renderer renderer;
            public Material[] original, ghost;
            public ShadowCastingMode shadow;
            public bool off;
            public void Mode(int view)
            {
                if (!renderer)
                    return;
                renderer.sharedMaterials = view == 1 ? ghost : original;
                renderer.shadowCastingMode = view == 0 ? shadow : ShadowCastingMode.Off;
                renderer.forceRenderingOff = off || view > 1;
            }
        }
        readonly List<Skin> skin = new List<Skin>();
        readonly List<GameObject> groups = new List<GameObject>();
        readonly List<GameObject> auxiliary = new List<GameObject>();
        internal readonly Dictionary<string, MeshFilter> InteriorArt = new Dictionary<string, MeshFilter>();
        internal readonly Dictionary<string, MeshFilter> HitArt = new Dictionary<string, MeshFilter>();
        internal IReadOnlyDictionary<string, Mesh> HitMeshes
        {
            get; private set;
        }
        internal readonly Dictionary<string, MeshFilter> ReactiveArt = new Dictionary<string, MeshFilter>();
        internal ExteriorRig Rig
        {
            get; private set;
        }
        internal ShellLibrary Shells
        {
            get; private set;
        }
        internal bool CompositeBound;
        readonly List<Material> palette = new List<Material>();
        Entry[] entries;
        internal readonly FuelInterior Fuel = new FuelInterior();
        int interiorCount, reactiveCount, hiddenLinerCount;
        bool ready;
        int mode;
        bool nativeInspection;
        int savedMode, nativeLayer = -1;
        public bool Inspecting => ready && mode != 0;
        string valueCaption = "";
        public string GameValueCaption => valueCaption;
        KeyCode pressed;
        float lastInput = -1;
        internal static Map ReadMap()
        {
            using (var stream = typeof(CompositeView).Assembly.GetManifestResourceStream("T72B1985.composite.json"))
            using (var reader = new StreamReader(stream))
                return Newtonsoft.Json.JsonConvert.DeserializeObject<Map>(reader.ReadToEnd());
        }
        Material Make(Shader shader, string name, Color tint, bool ghost)
        {
            var m = new Material(shader) { name = "T72B1985_" + name };
            palette.Add(m);
            m.color = tint;
            m.SetFloat("_Metallic", ghost ? 0f : .16f);
            m.SetFloat("_Glossiness", ghost ? .12f : .32f);
            if (tint.a < .999f)
            {
                m.SetFloat("_Mode", 2);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.EnableKeyword("_ALPHABLEND_ON");
                m.renderQueue = (int)RenderQueue.Transparent + (ghost ? 0 : 5);
            }
            // Preserve the collection colours under the dim lighting in the showcase.
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", tint.linear * (ghost ? .14f : .19f));
            return m;
        }
        int MountAuxiliary(AssetSet.Model model, ExteriorRig rig, Func<AssetSet.Part, Mesh> mesh, Shader shader)
        {
            // Authored art only. No Collider, hit zone, or game damage component
            // is created here. Mount at the broad authored animation group.
            int expected = model.role == "interior" ? 123 : model.role == "reactive" ? rig.Variant.Groups : 0;
            if (expected == 0 || model.parts.Length != expected)
                throw new InvalidDataException("Auxiliary art source mismatch");
            int count = 0;
            var colors = new Dictionary<string, Material>();
            // The three boxes over the gun port are parented to the elevating
            // shield in the exterior rig, despite the X-ray file's Turret label.
            foreach (var section in model.parts.GroupBy(p => model.role == "reactive" && !rig.Variant.Is89 && p.name == "ex_era_turret_07_xray" ? "Gun" :
                p.name == "gun_barrel_01_xray" ? "Roof" : p.group))
            {
                var bone = section.Key == "Hull" ? "ArmatureRoot" :
                         section.Key == "Turret" ? "bone_turret" :
                         section.Key == "Roof" ? "bone_mg_aa_v_01" :
                         section.Key == "Gun" ? "bone_gun" : throw new InvalidDataException(section.Key);
                var group = new GameObject(rig.Variant.Key + "_" + model.role + "_" + section.Key) { layer = gameObject.layer };
                auxiliary.Add(group);
                group.SetActive(false);
                rig[bone].Mount(group.transform, Vector3.zero);
                foreach (var part in section)
                {
                    if (part.materials.Length != 1 || part.materials[0].color.Length != 4)
                        throw new InvalidDataException("Invalid authored inspection material");
                    var authored = part.materials[0];
                    if (!colors.TryGetValue(authored.name, out var material))
                    {
                        // Internal equipment and reactive display art are opaque;
                        // only composite sections use the translucent inspection palette.
                        var tint = new Color(authored.color[0], authored.color[1], authored.color[2], 1f);
                        material = Make(shader, model.role + "_" + authored.name, tint, false);
                        colors.Add(authored.name, material);
                    }
                    var go = new GameObject(part.name) { layer = gameObject.layer };
                    go.transform.SetParent(group.transform, false);
                    go.transform.localPosition = new Vector3(part.pivot[0], part.pivot[1], part.pivot[2]);
                    if (model.role == "interior")
                        go.transform.localPosition += Fuel.Seat(part.name);
                    // Adapt the 1985 NSVT internal to the shorter barrel on the
                    // 1989 mesh. Its hit proxy inherits this same local transform.
                    if (rig.Variant.Is89 && part.name == "gun_barrel_01_xray")
                    {
                        Vector3 seat = new Vector3(.581f, 2.451f, .327f);
                        Vector3 scale = new Vector3(1, 1, .973f);
                        go.transform.localScale = scale;
                        go.transform.localPosition = seat + Vector3.Scale(go.transform.localPosition - seat, scale) + new Vector3(-.002f, .013f, .007f);
                    }
                    var filter = go.AddComponent<MeshFilter>();
                    filter.sharedMesh = mesh(part);
                    if (model.role == "interior")
                        InteriorArt.Add(part.name, filter);
                    if (model.role == "reactive")
                    {
                        if (!part.name.EndsWith("_xray", StringComparison.Ordinal))
                            throw new InvalidDataException(part.name);
                        ReactiveArt.Add(part.name.Substring(0, part.name.Length - 5), filter);
                    }
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = material;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    // Suppress the NBC liner renderer only; preserve its object and mesh.
                    if (model.role == "interior" && part.name.StartsWith("nbc_liner_", StringComparison.Ordinal) && part.name.EndsWith("_xray", StringComparison.Ordinal))
                    {
                        r.forceRenderingOff = true;
                        ++hiddenLinerCount;
                    }
                    ++count;
                }
            }
            if (count != expected)
                throw new InvalidDataException("Incomplete auxiliary art");
            return count;
        }
        public void Initialize(AssetSet.Model model, AssetSet.Model interior, AssetSet.Model reactive, ExteriorRig rig, Func<AssetSet.Part, Mesh> mesh,
            IReadOnlyDictionary<string, Mesh> hitMeshes, ShellLibrary shells)
        {
            HitMeshes = hitMeshes;
            Rig = rig;
            Shells = shells;
            var map = ReadMap();
            entries = map.groups;
            if (map.source != model.source || entries.Length != 15 || model.parts.Length != 78)
                throw new InvalidDataException("Composite source mismatch");
            var parts = model.parts.ToDictionary(p => p.file);
            var shader = Shader.Find("Standard");
            if (!shader)
                throw new InvalidOperationException("Standard shader missing");
            var veil = Make(shader, "InspectionShell", new Color(.41f, .54f, .63f, .085f), true);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var original = r.sharedMaterials;
                skin.Add(new Skin
                {
                    renderer = r,
                    original = original,
                    ghost = Enumerable.Repeat(veil, original.Length).ToArray(),
                    shadow = r.shadowCastingMode,
                    off = r.forceRenderingOff
                });
            }
            int count = 0, hull = 0;
            foreach (var e in entries)
            {
                if (e.group != "Hull" && e.group != "Turret")
                    throw new InvalidDataException(e.group);
                var mount = rig[e.group == "Hull" ? "ArmatureRoot" : "bone_turret"];
                var group = new GameObject(rig.Variant.Key + "_Section_" + e.collection) { layer = gameObject.layer };
                groups.Add(group);
                group.SetActive(false);
                // The detached file was authored in vehicle space. Cancel the
                // parent rest pose once so neither the tilt nor pivot is added twice.
                mount.Mount(group.transform, Vector3.zero);
                if (!ColorUtility.TryParseHtmlString("#" + e.swatch, out var tint))
                    throw new InvalidDataException(e.swatch);
                // Broad covers define the silhouette. Thin internal plates
                // contribute less so a long stack still reads as translucent.
                tint.a = e.group == "Hull" ? (e.collection == "轮盘装弹机护板" ? .55f : .132f)
                    : e.files.Length <= 2 ? .37f : .157f;
                var material = Make(shader, e.collection, tint, false);
                foreach (string file in e.files)
                {
                    if (!parts.TryGetValue(file, out var part) || part.group != e.group)
                        throw new InvalidDataException("Bad collection member " + file);
                    parts.Remove(file);
                    var go = new GameObject(part.name) { layer = gameObject.layer };
                    go.transform.SetParent(group.transform, false);
                    go.transform.localPosition = new Vector3(part.pivot[0], part.pivot[1], part.pivot[2]);
                    var filter = go.AddComponent<MeshFilter>();
                    filter.sharedMesh = mesh(part);
                    HitArt.Add(file, filter);
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = material;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    count++;
                    if (e.group == "Hull")
                        hull++;
                }
            }
            if (parts.Count != 0 || count != 78 || hull != 11)
                throw new InvalidDataException("Incomplete composite model");
            Fuel.Load();
            var fuelRoot = new GameObject(rig.Variant.Key + "_fuel_Hull") { layer = gameObject.layer };
            auxiliary.Add(fuelRoot);
            fuelRoot.SetActive(false);
            rig["ArmatureRoot"].Mount(fuelRoot.transform, Vector3.zero);
            Fuel.ShowParts(fuelRoot.transform, Make(shader, "fuel", new Color(.95f, .70f, .10f, 1f), false));
            interiorCount = MountAuxiliary(interior, rig, mesh, shader);
            reactiveCount = MountAuxiliary(reactive, rig, mesh, shader);
            if (hiddenLinerCount != 13)
                throw new InvalidDataException("NBC liner source mismatch");
            ready = true;
            MelonLogger.Msg("[" + Rig.Variant.Key + "] composite mounted hull=" + hull + " turret=" + (count - hull) + " collections=" + groups.Count + " view=off Ctrl+F8");
            MelonLogger.Msg("[" + Rig.Variant.Key + "] own inspection art mounted interior=" + interiorCount + " reactive=" + reactiveCount + " hiddenLiners=" + hiddenLinerCount);
        }
        // The art collections preserve their colours and transforms, while the
        // user sees all composite meshes together in one inspection mode.
        public void SetView(int next, int single = -1)
        {
            if (!ready || next < 0 || next > 1)
                return;
            if (mode == next)
                return;
            mode = next;
            foreach (var s in skin)
                s.Mode(mode);
            int visible = 0;
            for (int i = 0; i < groups.Count; i++)
            {
                if (groups[i] && groups[i].activeSelf != (mode != 0))
                    groups[i].SetActive(mode != 0);
                if (mode != 0)
                    visible += entries[i].files.Length;
            }
            foreach (var group in auxiliary)
                if (group && group.activeSelf != (mode != 0))
                    group.SetActive(mode != 0);
            if (mode != 0)
                visible += auxiliary.Sum(g => g.GetComponentsInChildren<MeshRenderer>(true).Count(r => r.enabled && !r.forceRenderingOff));
            valueCaption = mode == 0 ? "" : ArmorValueCatalog.Caption(CompositeBound, Rig.Variant.Is89);
            MelonLogger.Msg("[" + Rig.Variant.Key + "] composite view=" + mode + " collection=-1 visible=" + visible);
        }
        // Native game inspection and our own keyboard modes share the same display meshes.
        // Keep all layer changes local to the replacement art.
        public void SetNativeInspection(bool show, int layer)
        {
            if (!ready)
                return;
            if (show)
            {
                if (layer < 0 || layer > 31)
                    return;
                if (!nativeInspection)
                {
                    savedMode = mode;
                    nativeInspection = true;
                    SetView(1);
                }
                if (nativeLayer != layer)
                {
                    nativeLayer = layer;
                    SetSectionLayer(layer);
                    MelonLogger.Msg("[" + Rig.Variant.Key + "] native inspection on layer=" + layer + " groups=" + groups.Count);
                }
            }
            else if (nativeInspection)
            {
                nativeInspection = false;
                nativeLayer = -1;
                SetSectionLayer(gameObject.layer);
                SetView(savedMode);
                savedMode = 0;
                MelonLogger.Msg("[" + Rig.Variant.Key + "] native inspection off");
            }
        }
        void SetSectionLayer(int layer)
        {
            foreach (var group in groups.Concat(auxiliary))
            {
                if (!group)
                    continue;
                group.layer = layer;
                foreach (var r in group.GetComponentsInChildren<MeshRenderer>(true))
                    r.gameObject.layer = layer;
            }
        }
        public void Control(int action, bool reverse)
        {
            if (ready && action == 8 && !nativeInspection)
                SetView(mode == 0 ? 1 : 0);
        }
        void OnGUI()
        {
            if (!ready)
                return;
            var ev = Event.current;
            if (ev.type == EventType.KeyUp && ev.keyCode == pressed)
                pressed = KeyCode.None;
            if (ev.type == EventType.KeyDown && ev.control && ev.keyCode == KeyCode.F8)
            {
                if (pressed != ev.keyCode || Time.unscaledTime - lastInput > .75f)
                    Control(8, ev.shift);
                pressed = ev.keyCode;
                lastInput = Time.unscaledTime;
                ev.Use();
                return;
            }
            // Input only: no custom status panel is drawn.
        }
        void OnDisable()
        {
            SetNativeInspection(false, 0);
            if (ready && mode != 0)
                SetView(0);
            pressed = KeyCode.None;
        }
        void OnDestroy()
        {
            foreach (var g in groups)
                if (g)
                    Destroy(g);
            foreach (var g in auxiliary)
                if (g)
                    Destroy(g);
            foreach (var m in palette)
                if (m)
                    Destroy(m);
            Fuel.Release();
        }
    }
}
