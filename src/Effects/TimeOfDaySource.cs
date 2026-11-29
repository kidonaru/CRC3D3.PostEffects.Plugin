using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>ゲームの時刻の状態を読む。書き換えない。</summary>
    public static class TimeOfDaySource
    {
        /// <summary>ゲームがいま使っているフォグの色（空に合わせて毎フレーム変わる）。</summary>
        public static Color skyFogColor => RenderSettings.fogColor;

        /// <summary>
        /// 昼・朝夕・夜の混ざり具合を返す。時刻を持つ場面でなければ false を返し、weights は既定値のまま。
        /// </summary>
        public static bool TryGetWeights(out TimeOfDayWeights weights)
        {
            weights = default;
            var gameManager = GameMain.GameManager;
            if (gameManager == null)
                return false;

            var cycle = gameManager.dayNightCycle;
            if (cycle == null)
                return false;

            weights = new TimeOfDayWeights
            {
                day = cycle.blendWeightDay,
                twilight = cycle.blendWeightSunrise + cycle.blendWeightSunset,
                night = cycle.blendWeightNight + cycle.blendWeightMidnight,
            };
            return true;
        }
    }
}
