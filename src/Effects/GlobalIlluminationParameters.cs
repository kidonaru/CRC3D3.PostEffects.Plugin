using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 間接光 (GI) の設定値をシェーダーへ渡せる範囲へ収める純粋関数と、その範囲・既定値。
    /// XML は UI を通らずに読めるので、描画のたびにここを通す
    /// </summary>
    public static class GlobalIlluminationParameters
    {
        public const float DefaultIntensity = 1f;
        public const float DefaultRadius = 5f;
        public const float DefaultDarkSuppression = 1f;

        public const float MinIntensity = 0f;
        public const float MaxIntensity = 4f;
        public const float MinRadius = 0.1f;
        public const float MaxRadius = 20f;
        public const float MinDarkSuppression = 0f;
        public const float MaxDarkSuppression = 1f;

        /// <summary>1 画素の収集で歩く量。slices はスライスの本数、steps は 1 本の片側の歩数</summary>
        public struct SampleCount
        {
            public int slices;
            public int steps;
        }

        private static readonly SampleCount[] SampleCounts =
        {
            new SampleCount { slices = 4, steps = 4 },
            new SampleCount { slices = 4, steps = 8 },
            new SampleCount { slices = 8, steps = 8 },
        };

        /// <summary>品質の段階が使うスライス数と歩数。範囲外の値は Medium の数を返す</summary>
        public static SampleCount SampleCountOf(GlobalIlluminationEffect.Quality quality)
        {
            var index = (int)quality;
            return index >= 0 && index < SampleCounts.Length
                ? SampleCounts[index]
                : SampleCounts[(int)GlobalIlluminationEffect.Quality.Medium];
        }

        public static float SanitizeIntensity(float value)
        {
            return Sanitize(value, MinIntensity, MaxIntensity, DefaultIntensity);
        }

        public static float SanitizeRadius(float value)
        {
            return Sanitize(value, MinRadius, MaxRadius, DefaultRadius);
        }

        public static float SanitizeDarkSuppression(float value)
        {
            return Sanitize(value, MinDarkSuppression, MaxDarkSuppression, DefaultDarkSuppression);
        }

        /// <summary>
        /// 収集・ぼかしの RT の大きさ。width・height は色バッファの大きさ (px)。
        /// 半解像度は 2 で割って切り捨て、どちらの辺も 1 以上にする
        /// </summary>
        public static Vector2Int GatherSize(int width, int height, bool halfResolution)
        {
            var divisor = halfResolution ? 2 : 1;
            return new Vector2Int(Mathf.Max(1, width / divisor), Mathf.Max(1, height / divisor));
        }

        private static float Sanitize(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }
            return Mathf.Clamp(value, min, max);
        }
    }
}
