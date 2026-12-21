using System;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public static class SkyFogColor
    {
        /// <summary>
        /// 空に指定色を混ぜ、開始と終了のアルファには時間帯ごとの濃さを使う。
        /// 濃さは 0〜1 に収め、有限でない欄はその欄の既定値として扱う
        /// </summary>
        public static void Resolve(Color sky, SkyFogDensity density, TimeOfDayWeights weights, out Color first, out Color last)
        {
            var mix = Sanitize(density.colorMix, 0f);
            if (mix > 0f)
            {
                var tint = TimeOfDayBlend.Blend(density.dayColor, density.twilightColor, density.nightColor, weights);
                sky = Color.Lerp(sky, tint, mix);
            }
            first = WithAlpha(sky, TimeOfDayBlend.Blend(
                Sanitize(density.dayFirst, SkyFogDensity.DefaultFirst),
                Sanitize(density.twilightFirst, SkyFogDensity.DefaultFirst),
                Sanitize(density.nightFirst, SkyFogDensity.DefaultFirst),
                weights));
            last = WithAlpha(sky, TimeOfDayBlend.Blend(
                Sanitize(density.dayLast, SkyFogDensity.DefaultDayLast),
                Sanitize(density.twilightLast, SkyFogDensity.DefaultTwilightLast),
                Sanitize(density.nightLast, SkyFogDensity.DefaultNightLast),
                weights));
        }

        private static float Sanitize(float density, float fallback)
        {
            if (float.IsNaN(density) || float.IsInfinity(density))
            {
                return fallback;
            }
            return Math.Max(0f, Math.Min(1f, density));
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, alpha);
        }
    }
}
