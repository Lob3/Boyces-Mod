using System;

namespace SkyTrio
{
    internal static class EndlessProgress
    {
        // The next representable float is 2^31, which would wrap the game's integer level.
        internal const int SafeLevel = 2147483520;
        internal const int TowerCap = 9999;

        internal static float TowerLevel(float coefficient)
        {
            if (!(coefficient > 1f)) return 1f;
            return Math.Min(SafeLevel, (coefficient - 1f) / .33f + 1f);
        }

        // Level 1 begins segment zero. Finish the last named segment before counting.
        internal static int Tier(float level, int segments, float width, out float progress)
        {
            progress = 0f;
            if (!(level >= 1f) || float.IsInfinity(level) || segments < 1 ||
                !(width > 0f) || float.IsInfinity(width)) return 0;

            double pastEnd = ((double)level - 1d) / width - segments;
            if (pastEnd < 0d) return 0;
            double completed = Math.Floor(pastEnd);
            progress = Math.Min(.99999994f, (float)(pastEnd - completed));
            return completed >= int.MaxValue ? int.MaxValue : (int)completed + 1;
        }
    }
}
