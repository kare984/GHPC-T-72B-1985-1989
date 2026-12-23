using System;
using System.Collections.Generic;

namespace T72B1985Mod
{
    // Pure planning. The mission's saved key array and Unity's random state
    // are left alone. Only a new list passed to the spawner can change.
    internal static class PlatoonPlan
    {
        // Exact source keys only. M and M1 belong to the independent B3A
        // policy, even if a pre-0.2.1 preferences file still lists them.
        internal static readonly string[] Keys =
        {
            "T72",
            "T72GILLS",
            "T72ULEM",
            "T72UV1",
            "T72UV2"
        };
        internal static readonly string[] Labels =
        {
            "KPz T-72",
            "KPz T-72 LEM",
            "KPz T-72 LEM mod",
            "KPz T-72 ÜV1",
            "KPz T-72 ÜV2"
        };
        internal const int DefaultChance = 100;
        internal static int Row(string key) => Array.IndexOf(Keys, key);
        internal static bool Has(int[, ] settings, int row) => row >= 0 && (settings[row, 0] > 0 || settings[row, 1] > 0);
        internal static int Clamp(int value) => Math.Max(0, Math.Min(100, value));
        internal static string[] Assign(string[] input, int[, ] settings, Random random)
        {
            if (input == null || input.Length == 0)
                return input;
            string[] result = null;
            List<int> flexible = null;
            string a = VehicleVariant.Early.Key, b = VehicleVariant.Late.Key;
            bool haveA = false, haveB = false;
            for (int i = 0; i < input.Length; i++)
            {
                string key = input[i];
                if (key == a)
                {
                    haveA = true;
                    continue;
                }

                if (key == b)
                {
                    haveB = true;
                    continue;
                }

                int row = Row(key);
                if (!Has(settings, row))
                    continue;
                // Independent chances per source model. When both rolls
                // succeed this slot can supply either year, never two units.
                bool early = random.Next(100) < Clamp(settings[row, 0]);
                bool late = random.Next(100) < Clamp(settings[row, 1]);
                if (!early && !late)
                    continue;
                if (result == null)
                    result = (string[])input.Clone();
                if (early && late)
                {
                    if (flexible == null)
                        flexible = new List<int>();
                    flexible.Add(i);
                }
                else
                {
                    result[i] = early ? a : b;
                    haveA |= early;
                    haveB |= late;
                }
            }

            if (flexible != null)
            {
                // Draw without replacement to avoid tying the force leader to
                // a specific model. Credit explicit choices and one-sided rolls.
                int left = flexible.Count;
                int Take()
                {
                    int i = random.Next(left);
                    int selected = flexible[i];
                    flexible[i] = flexible[--left];
                    return selected;
                }

                if (!haveA && !haveB && left == 1)
                    result[Take()] = random.Next(2) == 0 ? a : b;
                else
                {
                    if (!haveA && left > 0)
                        result[Take()] = a;
                    if (!haveB && left > 0)
                        result[Take()] = b;
                    while (left > 0)
                        result[Take()] = random.Next(2) == 0 ? a : b;
                }
            }

            return result ?? input;
        }
    }
}
