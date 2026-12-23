using UnityEngine;

namespace T72B1985Mod
{
    // One ticket per loaded showcase. An additive UI scene cannot reopen a ticket.
    internal sealed class ShowcasePolicy
    {
        internal const string Scene = "TR01_showcase";
        internal const string Key = "T72B1985";
        internal const string Display = "T-72B 1985";
        internal const string Template = "T72M1";
        internal bool Loaded { get; private set; }
        internal int Generation { get; private set; }

        bool issued;
        internal bool Enter(string name)
        {
            if (Loaded || name != Scene)
                return false;
            Generation++;
            Loaded = true;
            issued = false;
            return true;
        }

        internal bool Leave(string name)
        {
            if (!Loaded || name != Scene)
                return false;
            Loaded = false;
            return true;
        }

        internal bool Current(int generation, string loadedScene) => Loaded && generation == Generation && loadedScene == Scene;
        internal bool Claim(int generation, string loadedScene, bool alreadyPresent)
        {
            if (!Current(generation, loadedScene) || issued)
                return false;
            // Mark even a failed native request as issued. A native exception can occur
            // after Instantiate and retrying then would create a second vehicle.
            issued = true;
            return !alreadyPresent;
        }

        // World-space display bay set from a recorded TR01_showcase session.
        // Only height may follow the terrain. Neither an anchor nor a vacant bay is required.
        internal const float X = 1190.056f;
        internal const float Z = 1577.949f;
        internal const float FallbackY = 23.179f;
        internal const float Heading = 256.8f;
        internal static Vector3 DisplayPoint(float? terrainHeight, bool second = false)
        {
            float y = terrainHeight ?? FallbackY;
            if (float.IsNaN(y) || float.IsInfinity(y))
                y = FallbackY;
            return second ? new Vector3(1188.412f, y, 1584.96f) : new Vector3(X, y, Z);
        }
    }
}
