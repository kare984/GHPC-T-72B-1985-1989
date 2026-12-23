namespace T72B1985Mod
{
    // Local Z runs along the hinge. Use absolute progress, including reverse playback.
    internal static class CoverPose
    {
        internal const float OpenAngle = -95f;
        public static float Degrees(float progress)
        {
            if (!(progress > 0))
                return 0f;
            return progress >= 1 ? OpenAngle : progress * OpenAngle;
        }
    }
}
