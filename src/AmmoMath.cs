using System;

namespace InvokyrHostArmory
{
    internal static class AmmoMath
    {
        public const float MinMultiplier = 0.1f;
        public const float MaxMultiplier = 50f;

        public static readonly float[] MultiplierPresets = new float[]
        {
            0.5f, 1f, 2f, 3f, 5f, 10f, 20f
        };

        public static float ScaledCapacity(float baseCapacity, float multiplier, bool discrete)
        {
            if (baseCapacity <= 0f || float.IsNaN(multiplier))
            {
                return baseCapacity;
            }
            float m = Math.Clamp(multiplier, MinMultiplier, MaxMultiplier);
            float scaled = baseCapacity * m;
            return discrete
                ? Math.Max(1f, (float)Math.Round(scaled, MidpointRounding.AwayFromZero))
                : scaled;
        }

        public static float ClientCapacity(float localCapacity, float syncedLevel)
        {
            return syncedLevel > localCapacity ? syncedLevel : localCapacity;
        }

        public static float StepPreset(float current, int direction)
        {
            int closest = 0;
            float bestDist = float.MaxValue;
            for (int i = 0; i < MultiplierPresets.Length; i++)
            {
                float dist = Math.Abs(MultiplierPresets[i] - current);
                if (dist < bestDist)
                {
                    bestDist = dist;
                    closest = i;
                }
            }
            int next = (closest + direction + MultiplierPresets.Length) % MultiplierPresets.Length;
            return MultiplierPresets[next];
        }
    }
}
