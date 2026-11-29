namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>昼・朝夕・夜の混ざり具合。和が 1 とは限らない。</summary>
    public struct TimeOfDayWeights
    {
        public float day;
        public float twilight;
        public float night;
    }

    public static class TimeOfDayBlend
    {
        /// <summary>
        /// 3 つの有限な値を重みで加重平均する。負・NaN・無限大の重みは 0 として扱い、和が 0 なら昼の値を返す。
        /// </summary>
        public static float Blend(float day, float twilight, float night, TimeOfDayWeights weights)
        {
            double dayWeight = SanitizeWeight(weights.day);
            double twilightWeight = SanitizeWeight(weights.twilight);
            double nightWeight = SanitizeWeight(weights.night);
            double totalWeight = dayWeight + twilightWeight + nightWeight;

            if (totalWeight == 0)
                return day;

            return (float)((day * dayWeight + twilight * twilightWeight + night * nightWeight) / totalWeight);
        }

        private static float SanitizeWeight(float weight)
        {
            return weight > 0f && !float.IsInfinity(weight) ? weight : 0f;
        }
    }
}
