using System;
using System.Collections.Generic;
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
        internal static bool StockFireControl { get; private set; }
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
            // Select the optional aiming hooks once at startup. Both modes use the 1A40.
            StockFireControl = category.CreateEntry("Use Stock T72 Fire Control", false, description: "两款 T-72B 共用。true 使用扰动式火控，false 保留稳相式。两种模式均用 1A40 炮镜。重启游戏生效。").Value;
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
                    catch (Exception ex) { MelonLogger.Warning("[T72B] Ignoring invalid legacy setting " + key + " (" + ex.Message + ")"); }
                }
                if (missing > 0)
                    Write();
                MelonLogger.Msg("[T72B] MelonPreferences.cfg [" + Section + "] fire control=" + (StockFireControl ? "stock" : "stabilized") + " entries=" + entries.Count + " added=" + missing + " migrated=" + migrated);
            }
            catch (Exception ex)
            {
                // A malformed or read-only shared file must not abort vehicle registration.
                MelonLogger.Warning("[T72B] Cannot initialize settings in " + FilePath + " (" + ex.Message + ")");
            }
        }

        static void Write()
        {
            category.SaveToFile(false);
            var table = TomlParser.ParseFile(FilePath).GetSubTable(Section);
            foreach (var entry in entries)
                if (!table.ContainsKey(entry.Identifier))
                    throw new IOException("Setting was not saved: " + entry.Identifier);
        }
    }
}
