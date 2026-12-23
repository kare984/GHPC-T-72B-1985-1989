using System;
using System.IO;
using System.Linq;
using System.Globalization;
using Newtonsoft.Json;

namespace T72B1985Mod
{
    // User-authored GHPC game values. The game's native components consume them.
    internal static class ArmorValueCatalog
    {
        [Serializable]
        internal sealed class Catalog
        {
            public int schema;
            public string profile;
            public Entry[] entries;
            public ImportInfo importedB3A;
            public SharedReference b3aCompositeGameReference;
        }

        [Serializable]
        internal sealed class ImportInfo
        {
            public string build, bindingStatus;
            public int verifiedGameMeshes, fixedValuePieces, variablePieces, displayOnlyPieces, userOverrides;
        }

        [Serializable]
        internal sealed class Entry
        {
            public string section, category, status, source;
            public int? meshCount;
            public double? ke, ce;
            public PartValue[] partGameValues;
        }

        [Serializable]
        internal sealed class PartValue
        {
            public string file, sourceId, sourceMode, configuredMode, sharedGameReference;
            public double? ke, ce;
        }

        [Serializable]
        internal sealed class SharedReference
        {
            public string referenceId;
            public GameMaterial sourceMaterial;
        }

        [Serializable]
        internal sealed class GameMaterial
        {
            public string ThicknessSource;
            public float RhaeMultiplierKe, RhaeMultiplierCe;
            public bool CanShatterLongRods, CanRicochet, NormalizesHits;
        }

        internal static Catalog Read(bool late = false)
        {
            using (var stream = typeof(ArmorValueCatalog).Assembly.GetManifestResourceStream("T72B1985.armor_config.json"))
            using (var reader = new StreamReader(stream))
            {
                var c = JsonConvert.DeserializeObject<Catalog>(reader.ReadToEnd());
                if (c == null || c.schema != 1 || c.profile != "b3a-parity" || c.entries == null || c.entries.Length < 16 || c.entries.Any(x => x == null || string.IsNullOrEmpty(x.section) || x.ke.HasValue != x.ce.HasValue || (x.ke.HasValue && (x.ke.Value < 0 || x.ce.Value < 0 || double.IsNaN(x.ke.Value) || double.IsNaN(x.ce.Value) || double.IsInfinity(x.ke.Value) || double.IsInfinity(x.ce.Value)))))
                    throw new InvalidDataException("Invalid armor value status catalog");
                if (late)
                {
                    var entry = c.entries.Single(e => e.category == "reactive");
                    entry.meshCount = 30;
                    entry.section = "接触五";
                    entry.ke = 140;
                    entry.ce = 550;
                    entry.source = "T-72B 1989";
                }

                return c;
            }
        }

        internal static string Caption(bool compositeBound = false, bool late = false)
        {
            var catalog = Read(late);
            var entries = catalog.entries;
            var reactive = entries.Single(x => x.category == "reactive");
            var guard = entries.SingleOrDefault(x => x.section == "轮盘装弹机护板");
            var caption = compositeBound ? (late ? "外壳、复合装甲与接触五已接入" : "外壳、复合装甲与接触一已接入") : catalog.importedB3A != null && catalog.importedB3A.verifiedGameMeshes == 78 ? "B3A配置已导入" : "数值待核实";
            if (guard != null && guard.ke.HasValue)
                caption += " · 护板 " + guard.ke.Value.ToString("0.###", CultureInfo.InvariantCulture) + "/" + guard.ce.Value.ToString("0.###", CultureInfo.InvariantCulture);
            if (reactive.ke.HasValue)
                caption += " · 爆反 " + reactive.ke.Value.ToString("0.###", CultureInfo.InvariantCulture) + "/" + reactive.ce.Value.ToString("0.###", CultureInfo.InvariantCulture);
            return caption + (compositeBound ? "" : "（未接入）");
        }
    }
}
