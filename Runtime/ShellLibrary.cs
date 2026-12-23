using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC;
using GHPC.Equipment;
using Newtonsoft.Json;
using UnityEngine;
using U = UnityEngine.Object;

namespace T72B1985Mod
{
    // Shared read-only geometry and material assets, owned by AssetSet. Activation,
    // hit state, and any changed X-ray meshes are necessarily per vehicle.
    internal sealed class ShellLibrary
    {
        internal sealed class Surface
        {
            internal string name, bone, profile, group;
            internal int index;
            internal Mesh mesh;
            internal ArmorCodexScriptable material;
            internal float ke, ce;
            internal bool Belt => profile == "Track";
            internal bool Core => profile == "Kontakt1" || profile == "Kontakt5";
            internal bool Case => profile == "Casing";
        }

        sealed class Physical
        {
            public float mm;
            public string material;
        }

        sealed class Variable
        {
            public float fallback;
            public string material;
        }

        sealed class Table
        {
            public int schema;
            public Dictionary<string, float[]> plates, materials;
            public Dictionary<string, Physical> physical;
            public Dictionary<string, Variable> variable;
        }

        internal readonly Dictionary<string, byte[]> ExteriorOwners = new Dictionary<string, byte[]>();
        internal readonly Dictionary<string, byte[]> InteriorOwners = new Dictionary<string, byte[]>();
        readonly VehicleVariant variant;
        internal ShellLibrary(VehicleVariant variant)
        {
            this.variant = variant;
        }

        readonly List<Surface> records = new List<Surface>();
        readonly Dictionary<string, ArmorCodexScriptable> codices = new Dictionary<string, ArmorCodexScriptable>();
        static Stream Resource(string name, string unit = "T72B1985") => typeof(ShellLibrary).Assembly.GetManifestResourceStream(unit + "." + name) ?? throw new FileNotFoundException(name);
        static bool Valid(float x) => x > 0f && !float.IsInfinity(x);
        static bool Pair(float[] p) => p != null && p.Length == 2 && Valid(p[0]) && Valid(p[1]);
        public IReadOnlyList<Surface> Get(ArmorValueCatalog.Entry reactive)
        {
            if (records.Count > 0)
                return records;
            if (reactive.meshCount != variant.Groups || !reactive.ke.HasValue || !reactive.ce.HasValue || !Valid((float)reactive.ke.Value) || !Valid((float)reactive.ce.Value))
                throw new InvalidDataException("Missing ERA catalog entry");
            try
            {
                Table cfg;
                using (var r = new StreamReader(Resource("shell_values.json")))
                    cfg = JsonConvert.DeserializeObject<Table>(r.ReadToEnd());
                if (cfg.schema != 1 || cfg.physical["Casing"].material != "Structural steel" || cfg.materials.Any(x => !Pair(x.Value)) || cfg.plates.Any(x => !Pair(x.Value)) || cfg.variable.Any(x => x.Key != "Track" || !Valid(x.Value.fallback) || !cfg.materials.ContainsKey(x.Value.material)) || cfg.physical.Any(x => !Valid(x.Value.mm) || !cfg.materials.ContainsKey(x.Value.material)))
                    throw new InvalidDataException("Invalid shell profile");
                foreach (var m in cfg.materials)
                    Make(m.Key, m.Value[0], m.Value[1], true);
                // This codex supplies ERA flags only. The configured KE/CE pair
                // is already game-equivalent and must not be multiplied twice.
                Make(variant.Era, 1, 1, false);
                var names = new HashSet<string>();
                using (var r = new BinaryReader(Resource("shell_armor.bytes", variant.Key)))
                {
                    if (new string (r.ReadChars(4)) != (variant.Is89 ? "SH89" : "SH31"))
                        throw new InvalidDataException("Shell format");
                    int count = r.ReadInt32(), insertCount = 0;
                    if (count != 58 + 2 * variant.Covers)
                        throw new InvalidDataException("Shell record count");
                    for (int i = 0; i < count; i++)
                    {
                        var s = new Surface
                        {
                            name = r.ReadString(),
                            bone = r.ReadString(),
                            profile = r.ReadString(),
                            group = r.ReadString(),
                            index = r.ReadInt32()
                        };
                        if (!names.Add(s.name) || string.IsNullOrEmpty(s.name) || (s.Core || s.Case) != (s.group.Length != 0 && s.index >= 0))
                            throw new InvalidDataException("Bad armor identity " + s.name);
                        if (s.Core)
                        {
                            s.ke = (float)reactive.ke.Value;
                            s.ce = (float)reactive.ce.Value;
                            if (s.profile != variant.Profile)
                                throw new InvalidDataException("Wrong ERA type " + s.profile);
                            s.material = codices[variant.Era];
                        }
                        // Same game profile as the B3A K-5 covers. 18 flat
                        // before obliquity, no structural-steel multiplier.
                        else if (variant.Is89 && s.Case)
                            s.ke = s.ce = 18f;
                        else if (s.Belt)
                        {
                            var belt = cfg.variable[s.profile];
                            s.ke = s.ce = belt.fallback;
                            s.material = codices[belt.material];
                        }
                        else if (cfg.physical.TryGetValue(s.profile, out var p))
                        {
                            s.ke = s.ce = p.mm;
                            s.material = codices[p.material];
                        }
                        else
                        {
                            var values = cfg.plates[s.profile];
                            s.ke = values[0];
                            s.ce = values[1];
                        }

                        int nv = r.ReadInt32(), nt = r.ReadInt32();
                        if (nv < 3 || nv > 65534 || nt < 1 || nt > 20000 || (s.Core && (variant.Is89 ? nt % 12 != 0 : nt != 24 || nv != 16)))
                            throw new InvalidDataException("Bad armor geometry " + s.name);
                        if (s.Core)
                            insertCount += nt / 12;
                        var v = new Vector3[nv];
                        var f = new int[nt * 3];
                        for (int j = 0; j < nv; j++)
                        {
                            v[j] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                            if (!(v[j].sqrMagnitude < 100f))
                                throw new InvalidDataException("Armor vertex " + s.name);
                        }

                        for (int j = 0; j < f.Length; j++)
                            if ((f[j] = r.ReadUInt16()) >= nv)
                                throw new InvalidDataException("Armor index " + s.name);
                        s.mesh = new Mesh
                        {
                            name = variant.Key + "_Shell_" + s.name
                        };
                        records.Add(s);
                        s.mesh.vertices = v;
                        s.mesh.triangles = f;
                        s.mesh.RecalculateBounds();
                        if (s.Belt)
                            s.mesh.RecalculateNormals();
                    }

                    if (insertCount != (variant.Is89 ? 276 : 454) || r.ReadInt32() != variant.Groups)
                        throw new InvalidDataException("Casing artwork count");
                    for (int i = 0; i < variant.Groups; i++)
                    {
                        var group = r.ReadString();
                        int expected = records.Count(s => s.Core && s.group == group);
                        ExteriorOwners.Add(group, ReadFaces(r, group, expected, variant.Is89 && group == "ex_era_hull_14"));
                        if (variant.Is89)
                            InteriorOwners.Add(group, ReadFaces(r, group, expected, false));
                    }

                    if (r.BaseStream.Position != r.BaseStream.Length)
                        throw new InvalidDataException("Trailing shell data");
                }

                var pairs = records.Where(x => x.Core || x.Case).GroupBy(x => new { x.group, x.bone, x.index }).ToArray();
                if (pairs.Length != variant.Covers || pairs.Any(p => p.Count() != 2 || p.Count(x => x.Core) != 1) || records.Count(x => x.Core && x.bone == "ArmatureRoot") != (variant.Is89 ? 14 : 157) || records.Count(x => x.Core && x.bone == "bone_turret") != (variant.Is89 ? 29 : 67) || records.Count(x => x.Core && x.bone == "bone_gun") != (variant.Is89 ? 0 : 3) || records.Count(s => s.Belt) != 2 || records.Count(s => s.profile == "Wheel") != 22 || cfg.plates.Keys.Concat(cfg.physical.Keys).Any(k => !records.Any(s => s.profile == k)))
                    throw new InvalidDataException("Incomplete shell or ERA pairs");
                return records;
            }
            catch
            {
                Release();
                throw;
            }
        }

        static byte[] ReadFaces(BinaryReader r, string group, int count, bool permanent)
        {
            int n = r.ReadInt32();
            if (n < 1 || n > 50000 || count < 1)
                throw new InvalidDataException("Invalid face count " + group);
            var ids = r.ReadBytes(n);
            if (ids.Length != n || ids.Any(id => id >= count && !(permanent && id == 255)) || ids.Distinct().Count() != count + (permanent ? 1 : 0))
                throw new InvalidDataException("ERA face map " + group);
            return ids;
        }

        void Make(string label, float ke, float ce, bool ricochet)
        {
            var m = ScriptableObject.CreateInstance<ArmorCodexScriptable>();
            codices.Add(label, m);
            m.name = variant.Key + " " + label;
            m.ArmorType = new ArmorType
            {
                Name = label,
                ThicknessSource = ArmorType.RhaSource.Multipliers,
                RhaeMultiplierKe = ke,
                RhaeMultiplierCe = ce,
                CanRicochet = ricochet,
                CanShatterLongRods = false,
                NormalizesHits = false
            };
        }

        internal void Release()
        {
            foreach (var s in records)
                if (s.mesh)
                    U.Destroy(s.mesh);
            records.Clear();
            ExteriorOwners.Clear();
            InteriorOwners.Clear();
            foreach (var m in codices.Values)
                if (m)
                    U.Destroy(m);
            codices.Clear();
        }
    }
}
