using System;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>URP の TemporalAA.Settings へ書く 6 つの値</summary>
    public struct TaaValues
    {
        public TaaQuality quality;
        public float baseBlendFactor;
        public float jitterScale;
        public float mipBias;
        public float varianceClampScale;
        public float contrastAdaptiveSharpening;
    }

    /// <summary>
    /// アンチエイリアスの設定から決めた、メインカメラへ書く値と、書き換える (所有する) 項目。Unity には依存しない
    /// </summary>
    public struct AntialiasingPlan
    {
        public const float MinFrameInfluence = 0.01f;
        public const float MaxFrameInfluence = 1f;
        public const float MinVarianceClampScale = 0.001f;
        public const float MaxVarianceClampScale = 10f;

        /// <summary>手法。無効のときは PostEffect (カメラを触らない)</summary>
        public AntialiasingMethod method;
        public SmaaQuality smaaQuality;
        public TaaValues taa;

        /// <summary>自前の AntialiasingAsPostEffect で描くか</summary>
        public bool drawsPostEffect => method == AntialiasingMethod.PostEffect;

        /// <summary>カメラの AA の方式 (antialiasing) を書き換えるか</summary>
        public bool ownsMode => method != AntialiasingMethod.PostEffect;

        /// <summary>カメラの SMAA の品質 (antialiasingQuality) を書き換えるか</summary>
        public bool ownsSmaaQuality => method == AntialiasingMethod.Smaa;

        /// <summary>カメラの allowMSAA を false に書き換えるか。URP は MSAA が ON だと TAA を止める</summary>
        public bool ownsAllowMsaa => method == AntialiasingMethod.Taa;

        /// <summary>カメラの taaSettings の 6 値を書き換えるか</summary>
        public bool ownsTaa => method == AntialiasingMethod.Taa;

        // From のたびに既定値のインスタンスを作る形と Enum.IsDefined は採らない。有効な間は毎フレーム呼ばれ、そのたびに割り当てが出る
        private static readonly AntialiasingSetting Defaults = new AntialiasingSetting();

        /// <summary>
        /// setting からカメラへ書く値を決める。XML は UI を通らないので、ここで範囲へ収め、NaN・無限大・未定義の列挙値は既定値にする。
        /// enabled が false なら何も所有しない
        /// </summary>
        public static AntialiasingPlan From(AntialiasingSetting setting, bool enabled)
        {
            var defaults = Defaults;
            var method = enabled && setting.method >= AntialiasingMethod.PostEffect && setting.method <= AntialiasingMethod.Taa
                ? setting.method
                : AntialiasingMethod.PostEffect;

            return new AntialiasingPlan
            {
                method = method,
                smaaQuality = setting.smaaQuality >= SmaaQuality.Low && setting.smaaQuality <= SmaaQuality.High
                    ? setting.smaaQuality
                    : defaults.smaaQuality,
                taa = new TaaValues
                {
                    quality = setting.taaQuality >= TaaQuality.VeryLow && setting.taaQuality <= TaaQuality.VeryHigh
                        ? setting.taaQuality
                        : defaults.taaQuality,
                    baseBlendFactor = 1f - Sanitize(setting.taaFrameInfluence, defaults.taaFrameInfluence,
                        MinFrameInfluence, MaxFrameInfluence),
                    jitterScale = Sanitize(setting.taaJitterScale, defaults.taaJitterScale, 0f, 1f),
                    mipBias = Sanitize(setting.taaMipBias, defaults.taaMipBias, -1f, 0f),
                    varianceClampScale = Sanitize(setting.taaVarianceClampScale, defaults.taaVarianceClampScale,
                        MinVarianceClampScale, MaxVarianceClampScale),
                    // 設定から URP のシャープへ値を渡す形は採らない。URP の最終パスは入力をリニアとみなして sRGB へ変換するので、
                    // ガンマ色空間の CRC では画面全体が白っぽくなる。シャープは casSharpen (TAA の後に掛かる) を使う
                    contrastAdaptiveSharpening = 0f,
                },
            };
        }

        private static float Sanitize(float value, float fallback, float min, float max)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return fallback;
            }
            return Math.Min(Math.Max(value, min), max);
        }
    }
}
