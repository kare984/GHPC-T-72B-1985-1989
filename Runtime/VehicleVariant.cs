using System;

namespace T72B1985Mod
{
    // Only immutable model facts live here. Hit state, rack state and pose are
    // always owned by a particular spawned vehicle.
    internal sealed class VehicleVariant
    {
        internal static readonly VehicleVariant Early = new VehicleVariant(false);
        internal static readonly VehicleVariant Late = new VehicleVariant(true);
        internal static readonly VehicleVariant[] Both =
        {
            Early,
            Late
        };
        internal readonly bool Is89;
        internal readonly string Year, Key, Display;
        internal int MeshCount => Is89 ? 137 : 154;
        internal int JointCount => Is89 ? 236 : 255;
        internal int Groups => Is89 ? 30 : 46;
        internal int Covers => Is89 ? 43 : 227;
        internal string Era => Is89 ? "Kontakt-5" : "Kontakt-1";
        internal string Profile => Is89 ? "Kontakt5" : "Kontakt1";

        internal VehicleVariant(bool late)
        {
            Is89 = late;
            Year = late ? "1989" : "1985";
            Key = "T72B" + Year;
            Display = "T-72B " + Year;
        }

        internal static VehicleVariant Find(string key) => key == Early.Key ? Early : key == Late.Key ? Late : null;
        internal string CasingMesh(string key)
        {
            // The 8 glacis covers have a different naming convention from
            // their X-ray meshes. Never alias these to the six skirt panels.
            if (Is89 && key.StartsWith("ex_era_hull_", StringComparison.Ordinal) && int.TryParse(key.Substring(12), out int number) && number >= 7 && number <= 14)
                return "ex_armor_body_" + (number - 6).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
            return key;
        }
    }
}
