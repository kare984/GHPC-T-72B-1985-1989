using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using MelonLoader;
using MelonLoader.Utils;
using Tomlet;
using Tomlet.Models;

namespace T72B1985Mod
{
    // Keep the 0.2.1 replacement section. Existing ammunition values from
    // the single-year section are read only when a new key has no value.
    internal static class PairPreferences
    {
        const string Section = "T-72B 1985-1989", Legacy = "T-72B 1985";
        static string FilePath => Path.Combine(MelonEnvironment.UserDataDirectory, "MelonPreferences.cfg");

        static MelonPreferences_Category category;
        static MelonPreferences_Entry<bool> summerNet, winterNet, winterPaint;
        internal static bool WinterPaintEnabled => winterPaint?.Value ?? true;
        internal static bool NetEnabled => SeasonFinish.Winter ? (winterNet?.Value ?? true) : (summerNet?.Value ?? true);

        static readonly List<MelonPreferences_Entry> entries = new List<MelonPreferences_Entry>();
        internal static void Register()
        {
            if (category != null)
                return;
            category = MelonPreferences.CreateCategory(Section);
            MagazinePlan.Register(category);
            ReplacementSettings.Register(category);
            summerNet = category.CreateEntry("Summer Camouflage Net", true, description: "1985 和 1989 春夏伪装网。");
            winterNet = category.CreateEntry("Winter Camouflage Net", true, description: "雪地自动改用灰白伪装网。关闭后雪地不挂网。");
            winterPaint = category.CreateEntry("Winter Paint", true, description: "雪地使用斑驳灰白冬季涂装。关闭后保留原车绿漆。");
            entries.AddRange(category.Entries);
            try
            {
                var file = File.Exists(FilePath) ? TomlParser.ParseFile(FilePath) : TomlDocument.CreateEmpty();
                var current = file.ContainsKey(Section) ? file.GetSubTable(Section) : null;
                var legacy = file.ContainsKey(Legacy) ? file.GetSubTable(Legacy) : null;
                int missing = 0, migrated = 0;
                foreach (var entry in entries)
                {
                    string key = entry.Identifier;
                    if (current != null && current.ContainsKey(key))
                        continue;
                    missing++;
                    if (legacy == null || !legacy.ContainsKey(key) || key.Contains(" to "))
                        continue;
                    try
                    {
                        if (entry is MelonPreferences_Entry<int> number)
                            number.Value = legacy.GetInteger(key);
                        else if (entry is MelonPreferences_Entry<string> text)
                            text.Value = legacy.GetString(key);
                        else
                            continue;
                        migrated++;
                    }
                    catch (Exception ex)
                    {
                        MelonLogger.Warning("[T72B] Ignoring invalid legacy setting " + key + " (" + ex.Message + ")");
                    }
                }

                if (missing > 0)
                    Write(false);
                MelonLogger.Msg("[T72B] MelonPreferences.cfg [" + Section + "] entries=" + entries.Count + " added=" + missing + " migrated=" + migrated);
            }
            catch (Exception ex)
            {
                // A malformed or read-only shared file must not abort vehicle registration.
                MelonLogger.Warning("[T72B] Cannot initialize settings in " + FilePath + " (" + ex.Message + ")");
            }
        }

        internal static void Save(MagazinePlan.Settings loadout, int[, ] chances)
        {
            MagazinePlan.ApplySettings(loadout);
            ReplacementSettings.ApplySettings(chances);
            Write(true);
        }

        static void Write(bool checkValues)
        {
            // MelonLoader can log an I/O error without throwing. Only report
            // success to the menu if both sets of values reached the file.
            category.SaveToFile(false);
            var table = TomlParser.ParseFile(FilePath).GetSubTable(Section);
            foreach (var entry in entries)
            {
                if (!table.TryGetValue(entry.Identifier, out var value) || (checkValues && !string.Equals(value.StringValue, Convert.ToString(entry.BoxedValue, CultureInfo.InvariantCulture), entry is MelonPreferences_Entry<bool> ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
                    throw new IOException("Setting was not saved: " + entry.Identifier);
            }
        }
    }
}
