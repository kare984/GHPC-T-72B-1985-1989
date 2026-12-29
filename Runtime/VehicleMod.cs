using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC;
using GHPC.Mission;
using GHPC.Mission.Data;
using GHPC.State;
using UnityEngine.SceneManagement;
using GHPC.Vehicle;
using HarmonyLib;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: MelonInfo(typeof(T72B1985Mod.VehicleMod), "T-72B 1985/1989", "0.2.7", "T72B1985")]
[assembly: MelonGame("Radian Simulations LLC", "GHPC")]

namespace T72B1985Mod
{
    public sealed class VehicleMod : MelonMod
    {
        sealed class Pending
        {
            internal Vehicle unit;
            internal VehicleVariant model;
            internal bool mounted;
            internal VisualBinding visual;
            internal float timeout;
        }
        static readonly List<Pending> units = new List<Pending>();
        static AssetSet common, late;
        readonly ShowcasePolicy[] bays = { new ShowcasePolicy(), new ShowcasePolicy() };
        bool initialized, waiting;
        float nextCheck, nextLookup;
        int triesRemaining;

        public override void OnInitializeMelon()
        {
            try
            {
                PairPreferences.Register();
                NativeInspection.Install(HarmonyInstance);
                AmmoInspectionMask.Install(HarmonyInstance);
                NativeHitMask.Install(HarmonyInstance);
                BindMovingHits(HarmonyInstance);
                StationBinding.Install(HarmonyInstance);
                RoofStation.Install(HarmonyInstance);
                MainMagazine.Install(HarmonyInstance);
                PairRegistry.Install(HarmonyInstance);
                initialized = true;
                MelonLogger.Msg("[T72B] T-72B 1985/1989 ready. Separate unit keys, shared ammunition settings.");
            }
            catch (Exception ex) { MelonLogger.Error("[T72B] initialization failed " + ex); }
        }
        // The chassis has already moved when GHPC runs its round batch in
        // Update. LateUpdate alone would leave the separate query bodies one
        // frame behind. Update only this pack's vehicles, once per active batch.
        static void BindMovingHits(HarmonyLib.Harmony harmony)
        {
            try
            {
                var batch = typeof(GHPC.Weapons.LiveRoundBatchHandler);
                harmony.Patch(AccessTools.Method(batch, "Update"),
                    prefix: new HarmonyMethod(typeof(VehicleMod), nameof(BeforeRoundBatch)));
            }
            catch (Exception e) { MelonLogger.Warning("Moving hit sync unavailable: " + e.Message); }
        }

        static void BeforeRoundBatch(List<GHPC.Weapons.LiveRound> ____liveRounds,
            List<GHPC.Weapons.LiveRound> ____unbornRounds)
        {
            if (units.Count == 0 || Time.timeScale == 0 ||
                (____liveRounds == null || ____liveRounds.Count == 0) &&
                (____unbornRounds == null || ____unbornRounds.Count == 0)) return;

            foreach (var task in units)
            {
                var visual = task.visual;
                if (!visual || !visual.isActiveAndEnabled) continue;
                try { visual.BeforeRoundBatch(); }
                catch (Exception e)
                {
                    task.visual = null;
                    MelonLogger.Warning("Moving hit sync suspended for " + task.model.Key + ": " + e.Message);
                }
            }
        }

        internal static void Track(Vehicle v, VehicleVariant model)
        {
            if (!v || units.Any(t => t.unit == v))
                return;
            units.Add(new Pending { unit = v, model = model });
            if (v.isActiveAndEnabled)
                MainMagazine.Attach(v);
        }
        static AssetSet Models(VehicleVariant model)
        {
            var root = Path.Combine(MelonEnvironment.ModsDirectory, VehicleVariant.Early.Key);
            if (common == null)
                common = new AssetSet(root, VehicleVariant.Early, null);
            if (!model.Is89)
                return common;
            if (late == null)
                late = new AssetSet(Path.Combine(root, "1989"), VehicleVariant.Late, common);
            return late;
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            if (!initialized)
                return;
            nextLookup = 0;
            NativeInspection.Install(HarmonyInstance);
            PairRegistry.Discover();
            if (!bays[0].Enter(sceneName))
                return;
            bays[1].Enter(sceneName);
            int ticket = bays[0].Generation;
            try
            {
                var status = StateController.RunOrDefer(GameState.PlayerReady, state => PlayerReady(ticket), GameStatePriority.Lowest);
                if (status == GameStateInvocationStatus.Fail)
                    BeginWait(ticket, 2f);
            }
            catch (Exception e) { MelonLogger.Error("[T72B] showcase scene init " + e); }
        }
        System.Collections.IEnumerator PlayerReady(int generation)
        {
            BeginWait(generation, 0f);
            Tick();
            yield break;
        }
        void BeginWait(int generation, float delay)
        {
            if (!bays[0].Current(generation, ShowcasePolicy.Scene) || waiting)
                return;
            nextCheck = Time.realtimeSinceStartup + delay;
            triesRemaining = 180;
            waiting = true;
        }
        public override void OnSceneWasUnloaded(int buildIndex, string sceneName)
        {
            foreach (var policy in bays)
                if (policy.Leave(sceneName))
                    waiting = false;
            Prune();
        }
        static void Prune()
        {
            units.RemoveAll(t => !t.unit);
            if (units.Count != 0)
                return;
            late?.Release();
            late = null;
            common?.Release();
            common = null;
            RoundCatalog.Release();
        }

        public override void OnUpdate()
        {
            if (!initialized)
                return;
            SeasonFinish.Tick();
            float now = Time.realtimeSinceStartup;
            if (now >= nextLookup)
            {
                nextLookup = now + (Time.timeSinceLevelLoad < 5f ? .7f : 6f);
                PairRegistry.Discover();
                Prune();
            }
            Tick();
        }
        void Tick()
        {
            float now = Time.realtimeSinceStartup;
            if (waiting && now >= nextCheck)
            {
                nextCheck = now + .25f;
                if (--triesRemaining <= 0)
                {
                    waiting = false;
                    MelonLogger.Warning("[T72B] showcase timed out");
                }
                else if (SceneManager.GetSceneByName(ShowcasePolicy.Scene).isLoaded)
                {
                    var spawner = UnityEngine.Object.FindObjectOfType<UnitSpawner>();
                    if (spawner && spawner.PrefabLookup && spawner.PrefabLookup.AllUnits != null)
                    {
                        PairRegistry.Register(spawner.PrefabLookup);
                        if (VehicleVariant.Both.All(m => PairRegistry.Ours(spawner.PrefabLookup, m)))
                        {
                            waiting = false;
                            for (int i = 0; i < bays.Length; i++)
                            {
                                try
                                {
                                    Showcase(spawner, VehicleVariant.Both[i], bays[i]);
                                }
                                catch (Exception e) { MelonLogger.Error("[T72B] showcase " + i + " " + e); }
                            }
                        }
                    }
                }
            }
            for (int i = units.Count - 1; i >= 0; i--)
            {
                var task = units[i];
                var v = task.unit;
                if (!v || task.mounted || !v.isActiveAndEnabled)
                    continue;
                if (task.timeout <= 0)
                    task.timeout = now + 45f;
                try
                {
                    if (v.UniqueName != task.model.Key)
                        throw new InvalidOperationException("Vehicle key changed " + v.UniqueName);
                    if (v.GetComponent<VisualBinding>() || Mount(v, task.model))
                    {
                        task.visual = v.GetComponent<VisualBinding>();
                        task.mounted = true;
                        continue;
                    }
                    if (now > task.timeout)
                        throw new TimeoutException("Waiting for native pivots");
                }
                catch (Exception ex)
                {
                    task.mounted = true;
                    MelonLogger.Error("[" + task.model.Key + "] mount failed " + ex);
                }
            }
        }

        static Vector3 FixedPosition(bool second)
        {
            Vector3 spot = ShowcasePolicy.DisplayPoint(null, second);
            bool ground = Physics.Raycast(spot + Vector3.up * 30f, Vector3.down, out var hit, 60f,
                1 << GHPC.Utility.CodeUtils.LAYER_INDEX_TERRAIN, QueryTriggerInteraction.Ignore);
            return ShowcasePolicy.DisplayPoint(ground ? (float?)hit.point.y : null, second);
        }
        static void Showcase(UnitSpawner spawner, VehicleVariant model, ShowcasePolicy policy)
        {
            var vehicles = UnityEngine.Object.FindObjectsByType<Vehicle>(FindObjectsSortMode.None);
            bool present = vehicles.Any(v => v && (v.UniqueName == model.Key || v.name == model.Key || v.name == model.Display));
            if (!policy.Claim(policy.Generation, SceneManager.GetSceneByName(ShowcasePolicy.Scene).name, present))
                return;
            Vector3 point = FixedPosition(model.Is89);
            Models(model);
            var data = new UnitMetaData
            {
                Name = model.Display,
                Allegiance = (Faction)0,
                Position = point,
                Rotation = Quaternion.Euler(0, ShowcasePolicy.Heading, 0),
                UnitType = (UnitType)0
            };
            var v = spawner.SpawnUnit(model.Key, data, (GHPC.AI.WaypointHolder)null, (Transform)null) as Vehicle;
            if (!v || vehicles.Contains(v) || v.UniqueName != model.Key)
                throw new InvalidOperationException("Spawn failed " + model.Key);
            MelonLogger.Msg("[" + model.Key + "] showcase nativeSpawn=True key=" + v.UniqueName +
                " instance=" + v.GetInstanceID() + " fixedPosition=" + point + " heading=" + ShowcasePolicy.Heading);
        }

        static bool Mount(Vehicle vehicle, VehicleVariant variant)
        {
            // Shared native game armor initializes using the scene's own constants.
            // Wait for the actual scene service instead of supplying fallback values.
            if (!ConstantsAndInfoManager.Instance)
                return false;
            var v = vehicle.transform;
            // These roots supply the initial pivots and layer. VisualBinding handles the full instance.
            var nativeRoots = new[] { v.Find("T72M_skirts_rig"), v.Find("---MESH---") }
                .Concat(v.Cast<Transform>().Where(x => x.name.EndsWith("_rig", StringComparison.OrdinalIgnoreCase) && x.Find("HULL") != null))
                .Where(x => x != null).Distinct().ToArray();
            var rig = nativeRoots.Select(x => x.Find("HULL")).FirstOrDefault(x => x != null && x.Find("TURRET/GUN") != null);
            if (rig == null)
                return false; // loading has not populated rig yet; retry on the next scan
            var nativeTurret = rig.Find("TURRET");
            var nativeGun = nativeTurret != null ? nativeTurret.Find("GUN") : null;
            if (nativeTurret == null || nativeGun == null)
                return false;
            var renderers = nativeRoots.SelectMany(x => x.GetComponentsInChildren<Renderer>(true)).Where(r => r != null && (r is MeshRenderer || r is SkinnedMeshRenderer)).Distinct().ToArray();
            var original = renderers.FirstOrDefault(r => r.enabled && r.sharedMaterial != null);
            if (original == null)
                return false;
            GameObject model = null;
            try
            {
                var template = VehicleFinish.Find(renderers);
                if (!template)
                    MelonLogger.Warning("[T72B1985] No compatible vehicle paint found, using Standard.");
                model = Models(variant).CreateExterior(template, original.gameObject.layer, out var art);
                model.name = variant.Key + "_Exterior";
                model.transform.SetParent(v, false);
                model.transform.localPosition = Vector3.zero; // Measured against the track soles in LateUpdate.
                var follower = vehicle.gameObject.AddComponent<VisualBinding>();
                try
                {
                    follower.Initialize(vehicle, model, nativeTurret, nativeGun, art);
                }
                catch { UnityEngine.Object.Destroy(follower); throw; }
                MelonLogger.Msg("[" + variant.Key + "] attached exterior to unit " + vehicle.GetInstanceID() + "; display=[" + vehicle.FriendlyName + "] object=[" + vehicle.name + "] native visual renderers=" + follower.NativeCount + " meshes=" + model.GetComponentsInChildren<Renderer>(false).Length);
                return true;
            }
            catch { if (model != null) UnityEngine.Object.Destroy(model); throw; }
        }
    }

    internal sealed class AssetSet
    {
        [Serializable]
        public class Mat
        {
            public string name, albedo, normal, metallic, camo; public float[] color;
        }
        [Serializable]
        public class Part
        {
            public string name, file, group, bone; public int vertexCount, triangleCount; public float[] pivot; public Mat[] materials;
        }
        [Serializable]
        public class Model
        {
            public string role, source; public Part[] parts;
        }
        [Serializable]
        public class Group
        {
            public string name; public float[] pivot;
        }
        [Serializable]
        public class Manifest
        {
            public int formatVersion; public Group[] groupPivots; public Model[] models;
        }
        readonly string directory; readonly Manifest manifest;
        readonly AssetSet shared;
        readonly VehicleVariant variant;
        internal bool Late => variant.Is89;
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        readonly Dictionary<string, Mesh> collisionMeshes = new Dictionary<string, Mesh>();
        ShellLibrary shellLibrary;
        readonly DisplaySeams seams;
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static Vector3 V(float[] p) => new Vector3(p[0], p[1], p[2]);
        public AssetSet(string path) : this(path, VehicleVariant.Early, null) { }
        internal AssetSet(string path, VehicleVariant type, AssetSet common)
        {
            variant = type;
            shared = common;
            seams = new DisplaySeams(type);
            directory = path;
            manifest = Newtonsoft.Json.JsonConvert.DeserializeObject<Manifest>(File.ReadAllText(Path.Combine(path, "mesh_manifest.json")));
            if (manifest == null || manifest.formatVersion != 1 || manifest.models == null || manifest.models.Length != (Late ? 2 : 4) || manifest.groupPivots == null || manifest.groupPivots.Length != 3)
                throw new InvalidDataException("Missing models or group pivots in mesh_manifest.json");
            if (Late)
            {
                if (shared == null || shared.Late)
                    throw new InvalidDataException("Expected shared 1985 interior");
                manifest.models = manifest.models.Concat(shared.manifest.models.Where(x => x.role == "interior" || x.role == "composite")).ToArray();
            }
            if (manifest.models.Length != 4 || manifest.models.Single(x => x.role == "exterior").parts?.Length != type.MeshCount ||
               manifest.models.Single(x => x.role == "reactive").parts?.Length != type.Groups)
                throw new InvalidDataException("Incomplete model " + type.Display);
            Require("Textures", "paint_detail.png");
            Require("Textures", "paint_grain.png");
            foreach (var model in manifest.models)
                foreach (var p in model.parts)
                {
                    Require("Meshes", p.file);
                    foreach (var mat in p.materials)
                        foreach (var tex in new[] { mat.albedo, mat.normal, mat.metallic })
                            if (!string.IsNullOrEmpty(tex))
                                Require("Textures", tex);
                }
        }
        public void Release()
        {
            foreach (var mat in materials.Values)
                if (mat != null)
                    UnityEngine.Object.Destroy(mat);
            foreach (var mesh in meshes.Values)
                if (mesh != null)
                    UnityEngine.Object.Destroy(mesh);
            if (!Late)
                foreach (var mesh in collisionMeshes.Values)
                    if (mesh != null)
                        UnityEngine.Object.Destroy(mesh);
            collisionMeshes.Clear();
            shellLibrary?.Release();
            shellLibrary = null;
            foreach (var tex in textures.Values)
                if (tex != null)
                    UnityEngine.Object.Destroy(tex);
            materials.Clear();
            meshes.Clear();
            textures.Clear();
        }
        bool Common(string folder, string file) => Late && (folder == "Textures" ? !file.StartsWith("89_", StringComparison.Ordinal) :
            file.StartsWith("interior_", StringComparison.Ordinal) || file.StartsWith("composite_", StringComparison.Ordinal));
        void Require(string folder, string file)
        {
            if (string.IsNullOrEmpty(file) || Path.GetFileName(file) != file || !File.Exists(Path.Combine(Common(folder, file) ? shared.directory : directory, folder, file)))
                throw new FileNotFoundException("Missing asset " + file);
        }
        Texture2D LoadTexture(string name, bool linear, bool filterPaint = false)
        {
            if (string.IsNullOrEmpty(name))
                return null;
            if (Common("Textures", name))
                return shared.LoadTexture(name, linear, filterPaint);
            if (textures.TryGetValue(name, out var old))
                return old;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = variant.Key + "_" + name };
            try
            {
                if (!ImageConversion.LoadImage(t, File.ReadAllBytes(Path.Combine(directory, "Textures", name)), false))
                    throw new InvalidDataException(name);
                // Set the mip limit after LoadImage reallocates texture storage.
                if (!t.ignoreMipmapLimit)
                    t.ignoreMipmapLimit = true;
                if (name == "mat_006_albedo.png" || name == "mat_006_metal.png" || name == "89_mg_nsvt_mount_albedo.png" || name == "89_mg_nsvt_mount_metal.png")
                    VehicleFinish.RefinishMount(t, name.EndsWith("_metal.png", StringComparison.Ordinal));
                if (filterPaint)
                    VehicleFinish.FilterPaintMips(t);
                t.Apply(false, true);
            }
            catch
            {
                UnityEngine.Object.Destroy(t);
                throw;
            }
            // Per-texture sampling. Do not change global GHPC quality settings.
            t.wrapMode = TextureWrapMode.Repeat;
            t.anisoLevel = 16;
            t.filterMode = FilterMode.Trilinear;
            t.mipMapBias = name.EndsWith("_albedo.png", StringComparison.OrdinalIgnoreCase) ? -.12f :
                name.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase) || name == "paint_grain.png" ? .10f : 0f;
            if (t.activeMipmapLimit != 0)
                MelonLogger.Warning("[T72B1985] texture limit " + name + "=" + t.activeMipmapLimit);
            textures.Add(name, t);
            return t;
        }
        Material LoadMaterial(Mat m, Material native)
        {
            if (materials.TryGetValue(m.name, out var old))
                return old;
            bool paint = !string.IsNullOrEmpty(m.camo);
            bool glass = m.name.Contains("glass");
            bool track = m.name.Contains("track");
            bool screen = m.name.Contains("net_f");
            var albedo = LoadTexture(m.albedo, false);
            var normal = LoadTexture(m.normal, true);
            var metallic = LoadTexture(m.metallic, true, paint);
            string name = variant.Key + "_" + m.name;
            // RunningGear uses the Standard _MainTex_ST for belt movement.
            // Keep both cutouts and the smooth lens coating on separate shaders.
            if (!track && !screen && !glass)
            {
                var vehicle = VehicleFinish.TryCreate(native, name, albedo, normal, metallic);
                if (vehicle)
                {
                    materials.Add(m.name, vehicle);
                    return vehicle;
                }
            }
            var shader = Shader.Find("Standard");
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException("Standard shader unavailable for " + name);
            var mat = new Material(shader) { name = name };
            mat.SetColor("_Color", albedo ? Color.white : Late && glass ? new Color(.092f, .127f, .155f, 1) : new Color(m.color[0], m.color[1], m.color[2], 1f));
            if (mat.HasProperty("_Cull"))
                mat.SetInt("_Cull", (int)CullMode.Back);
            if (albedo)
                mat.SetTexture("_MainTex", albedo);
            if (normal)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metallic)
            {
                mat.SetTexture("_MetallicGlossMap", metallic);
                mat.EnableKeyword("_METALLICGLOSSMAP");
            }
            mat.SetFloat("_BumpScale", 1f);
            mat.SetFloat("_Glossiness", glass ? .71f : .2f);
            mat.SetFloat("_GlossMapScale", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0f);
            if (paint && albedo != null && mat.HasProperty("_DetailAlbedoMap") && mat.HasProperty("_DetailNormalMap"))
            {
                var detail = LoadTexture("paint_detail.png", false);
                var grain = LoadTexture("paint_grain.png", true);
                var tile = new Vector2(albedo.width / 304f, albedo.height / 304f);
                mat.SetTexture("_DetailAlbedoMap", detail);
                mat.SetTextureScale("_DetailAlbedoMap", tile);
                mat.SetTexture("_DetailNormalMap", grain);
                if (mat.HasProperty("_DetailNormalMapScale"))
                    mat.SetFloat("_DetailNormalMapScale", .13f);
                if (mat.HasProperty("_UVSec"))
                    mat.SetFloat("_UVSec", 0f);
                mat.EnableKeyword("_DETAIL_MULX2");
            }
            if ((track || screen) && mat.HasProperty("_Cutoff"))
            {
                // Track UVs overlap intentionally. All three maps use _MainTex_ST
                // so the authored spaces between links follow the animated belt.
                if (mat.HasProperty("_Mode"))
                    mat.SetFloat("_Mode", 1f);
                mat.SetFloat("_Cutoff", track ? .36f : .30f);
                mat.SetOverrideTag("RenderType", "TransparentCutout");
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            materials.Add(m.name, mat);
            return mat;
        }
        Mesh LoadMesh(Part p, bool section = false, ExteriorRig rig = null)
        {
            if (Common("Meshes", p.file))
            {
                var common = shared.LoadMesh(p, section);
                if (shared.collisionMeshes.TryGetValue(p.file, out var query))
                    collisionMeshes[p.file] = query;
                return common;
            }
            if (meshes.TryGetValue(p.file, out var old))
                return old;
            using (var f = new BinaryReader(File.OpenRead(Path.Combine(directory, "Meshes", p.file))))
            {
                if (new string(f.ReadChars(4)) != "T72M")
                    throw new InvalidDataException(p.file);
                int n = f.ReadInt32(), slots = f.ReadInt32();
                if (n != p.vertexCount || n <= 0 || slots != p.materials.Length)
                    throw new InvalidDataException(p.file);
                var vertices = new Vector3[n];
                var normals = new Vector3[n];
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    vertices[i] = new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
                    normals[i] = new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle());
                    uv[i] = new Vector2(f.ReadSingle(), f.ReadSingle());
                }
                var submeshes = new int[slots][];
                int total = 0;
                for (int s = 0; s < slots; s++)
                {
                    int len = f.ReadInt32();
                    if (len < 0 || len % 3 != 0)
                        throw new InvalidDataException(p.file);
                    var ix = submeshes[s] = new int[len];
                    for (int i = 0; i < len; i++)
                    {
                        ix[i] = f.ReadInt32();
                        if (ix[i] < 0 || ix[i] >= n)
                            throw new InvalidDataException(p.file);
                    }
                    total += len / 3;
                }
                if (total != p.triangleCount || f.BaseStream.Position != f.BaseStream.Length)
                    throw new InvalidDataException(p.file);
                if (slots == 1)
                    seams.Extend(p, ref vertices, ref normals, ref uv, ref submeshes[0]);
                n = vertices.Length;
                var mesh = new Mesh { name = variant.Key + "_" + p.name, indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.vertices = vertices;
                mesh.normals = normals;
                mesh.uv = uv;
                mesh.subMeshCount = slots;
                for (int s = 0; s < slots; s++)
                    mesh.SetTriangles(submeshes[s], s, false);
                if (section)
                {
                    // The interior has no UVs and includes open surfaces. Draw both
                    // sides with the correct normals without editing the source files.
                    if (slots != 1)
                        throw new InvalidDataException(p.file);
                    var ix = mesh.triangles;
                    // Keep the authored winding for GHPC. The reversed faces below
                    // are only for the transparent inspection overlay.
                    if (p.file.StartsWith("composite_", StringComparison.Ordinal))
                        collisionMeshes.Add(p.file, CompositeCollision.FromSource(p.file, vertices, normals, ix));
                    int l = ix.Length;
                    Array.Resize(ref ix, l * 2);
                    var v2 = new Vector3[2 * n];
                    var n2 = new Vector3[2 * n];
                    for (int i = 0; i < n; i++)
                    {
                        v2[i] = v2[i + n] = vertices[i];
                        n2[i] = normals[i];
                        n2[i + n] = -normals[i];
                    }
                    for (int i = 0; i < l; i += 3)
                    {
                        int a = ix[i], b = ix[i + 1], c = ix[i + 2];
                        if (Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), normals[a] + normals[b] + normals[c]) < 0)
                        {
                            ix[i + 1] = c;
                            ix[i + 2] = b;
                        }
                        ix[l + i] = n + ix[i];
                        ix[l + i + 1] = n + ix[i + 2];
                        ix[l + i + 2] = n + ix[i + 1];
                    }
                    mesh.Clear(false);
                    mesh.vertices = v2;
                    mesh.normals = n2;
                    mesh.triangles = ix;
                }
                else
                {
                    mesh.RecalculateTangents();
                    if (p.name == CanvasSkin.Name)
                        CanvasSkin.Prepare(mesh, rig, V(p.pivot));
                }
                mesh.RecalculateBounds();
                meshes.Add(p.file, mesh);
                return mesh;
            }
        }
        public GameObject CreateExterior(Material native, int layer, out ExteriorRig rig)
        {
            var model = manifest.models.Single(m => m.role == "exterior");
            var root = new GameObject(variant.Key + "_Exterior") { layer = layer };
            root.SetActive(false);
            try
            {
                rig = new ExteriorRig(root.transform, variant);
                foreach (var part in model.parts)
                {
                    var go = new GameObject(part.name) { layer = layer };
                    rig.Attach(go.transform, part.bone, V(part.pivot));
                    var mesh = LoadMesh(part, false, rig);
                    Renderer renderer;
                    if (part.name == CanvasSkin.Name)
                        renderer = CanvasSkin.Attach(go, mesh, rig);
                    else
                    {
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        renderer = go.AddComponent<MeshRenderer>();
                    }
                    renderer.sharedMaterials = part.materials.Select(m => LoadMaterial(m, native)).ToArray();
                }
                if (shellLibrary == null)
                    shellLibrary = new ShellLibrary(variant);
                var view = root.AddComponent<CompositeView>();
                try
                {
                    view.Initialize(manifest.models.Single(m => m.role == "composite"),
                    manifest.models.Single(m => m.role == "interior"), manifest.models.Single(m => m.role == "reactive"),
                    rig, p => LoadMesh(p, true), collisionMeshes, shellLibrary);
                }
                catch { UnityEngine.Object.Destroy(view); throw; }
                root.SetActive(true);
                return root;
            }
            catch { UnityEngine.Object.Destroy(root); throw; }
        }
    }
}
