using MelonLoader;

namespace T72B1985Mod
{
    internal static class ReplacementSettings
    {
        static readonly MelonPreferences_Entry<int>[, ] chances = new MelonPreferences_Entry<int>[PlatoonPlan.Keys.Length, 2];
        internal static void Register(MelonPreferences_Category category)
        {
            for (int i = 0; i < PlatoonPlan.Keys.Length; i++)
                for (int col = 0; col < 2; col++)
                {
                    string year = VehicleVariant.Both[col].Year;
                    chances[i, col] = category.CreateEntry(PlatoonPlan.Keys[i] + " to " + year, PlatoonPlan.DefaultChance, description: PlatoonPlan.Labels[i] + " 替换为 T-72B " + year + " 的任务概率（0 到 100%，0 关闭）。" + (i == 0 && col == 0 ? "T-72M、T-72M1 排除。两个年份均为 100% 且同排有至少两个可替换名额时，两款各至少一辆。" : ""));
                }
        }

        internal static int[, ] Read()
        {
            int[, ] values = new int[PlatoonPlan.Keys.Length, 2];
            for (int i = 0; i < PlatoonPlan.Keys.Length; i++)
                for (int c = 0; c < 2; c++)
                    values[i, c] = PlatoonPlan.Clamp(chances[i, c].Value);
            return values;
        }

        internal static bool Enabled(int row) => row >= 0 && (chances[row, 0].Value > 0 || chances[row, 1].Value > 0);
        internal static void ApplySettings(int[, ] settings)
        {
            for (int i = 0; i < PlatoonPlan.Keys.Length; i++)
                for (int c = 0; c < 2; c++)
                    chances[i, c].Value = PlatoonPlan.Clamp(settings[i, c]);
        }
    }
}
