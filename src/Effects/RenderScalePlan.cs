using System;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// レンダースケールの設定から決めた、URP アセットへ書く値と、書き換える (所有する) 項目。Unity には依存しない
    /// </summary>
    public struct RenderScalePlan
    {
        public const float MinScale = 0.5f;
        public const float MaxScale = 2f;

        /// <summary>URP が等倍として扱う、1.0 との差の上限 (UniversalRenderPipeline の kRenderScaleThreshold と同じ)</summary>
        public const float UnityScaleThreshold = 0.05f;

        /// <summary>URP アセットの renderScale へ書く値</summary>
        public float scale;

        /// <summary>URP アセットの upscalingFilter へ書く値。ownsFilter が false なら使わない</summary>
        public RenderUpscaleFilter filter;

        /// <summary>renderScale を書き換えるか</summary>
        public bool ownsScale;

        /// <summary>upscalingFilter を書き換えるか。拡大するとき (倍率が 1.0 未満) だけ</summary>
        public bool ownsFilter;

        /// <summary>
        /// setting から URP アセットへ書く値を決める。XML は UI を通らないので、ここで範囲へ収め、NaN・無限大は 1.0 に、
        /// 未定義の列挙値は既定値にする。URP が等倍として扱う倍率は 1.0 にそろえる。enabled が false なら何も所有しない
        /// </summary>
        public static RenderScalePlan From(RenderScaleSetting setting, bool enabled)
        {
            if (!enabled)
            {
                return new RenderScalePlan { scale = 1f, filter = RenderUpscaleFilter.Auto };
            }

            var scale = SanitizeScale(setting.scale);
            return new RenderScalePlan
            {
                scale = scale,
                // Enum.IsDefined は採らない。有効な間は毎フレーム呼ばれ、そのたびに列挙値のボックス化で割り当てが出る
                filter = setting.filter >= RenderUpscaleFilter.Auto && setting.filter <= RenderUpscaleFilter.Fsr
                    ? setting.filter
                    : RenderUpscaleFilter.Auto,
                ownsScale = true,
                ownsFilter = scale < 1f,
            };
        }

        private static float SanitizeScale(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return 1f;
            }
            var clamped = Math.Min(Math.Max(value, MinScale), MaxScale);
            return Math.Abs(clamped - 1f) < UnityScaleThreshold ? 1f : clamped;
        }
    }
}
