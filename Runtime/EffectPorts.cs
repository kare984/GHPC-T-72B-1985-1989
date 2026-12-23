using System;

namespace T72B1985Mod
{
    internal static class EffectPorts
    {
        public const int Main = 0, Coax = 1, Roof = 2, Exhaust = 3;
        public static readonly string[] Names =
        {
            "emtr_gun_flame",
            "emtr_mg_flame_01",
            "emtr_mg_aa_flame_01",
            "emtr_exhaust_01",
            "emtr_exhaust_02"
        };
        public static int Closest(float main, float coax, float roof)
        {
            if (!Motion.Finite(main) || !Motion.Finite(coax) || !Motion.Finite(roof))
                return -1;
            if (main <= coax && main <= roof)
                return Main;
            return coax <= roof ? Coax : Roof;
        }

        public static int Label(string name)
        {
            if (string.IsNullOrEmpty(name))
                return -1;
            string s = name.ToLowerInvariant().Replace("_", " ").Replace("-", " ");
            if (s.Contains("coax") || s.Contains("mg twin"))
                return Coax;
            if (s.Contains("roof") || s.Contains("pintle") || s.Contains("hmg") || s.Contains("aa mg") || s.Contains("mg aa"))
                return Roof;
            if (s.Contains("main gun") || s.Contains("maingun") || s.Contains("cannon"))
                return Main;
            return -1;
        }
    }
}
