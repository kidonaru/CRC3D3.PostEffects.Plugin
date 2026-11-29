using System;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public static class SkyFogColor
    {
        /// <summary>空の色の RGB と、設定の色のアルファに densityScale を掛けた値を組み合わせて返す。</summary>
        public static Color WithDensityOf(Color sky, Color setting, float densityScale)
        {
            return new Color(sky.r, sky.g, sky.b, setting.a * densityScale);
        }

        /// <summary>
        /// 濃さに掛ける倍率を返す。昼と朝夕は 1、夜は nightScale で、その間は重みで混ぜる。重みの扱いは TimeOfDayBlend.Blend と同じ。
        /// nightScale は 0〜1 に収め、有限でなければ 1 として扱う（プリセットの XML は UI の範囲を通らないため）
        /// </summary>
        public static float NightDensityScale(float nightScale, TimeOfDayWeights weights)
        {
            var safeNightScale = float.IsNaN(nightScale) || float.IsInfinity(nightScale)
                ? 1f
                : Math.Max(0f, Math.Min(1f, nightScale));
            return TimeOfDayBlend.Blend(1f, 1f, safeNightScale, weights);
        }
    }
}
