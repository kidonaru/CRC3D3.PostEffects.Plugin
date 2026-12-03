using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// CORTAO の compute shader に渡す定数。CORTAO (https://github.com/theagentd/CORTAO) の
    /// CORTAOParameters.h の populate*Parameters を、透視投影・flipY なしに絞って移植したもの。
    /// MipBiasOffset・BackfaceThreshold・FilterDepthSensitivity・FilterNormalSensitivity は CORTAO の README の既定値
    /// </summary>
    public struct CortaoParameters
    {
        public const float DefaultIntensity = 1f;
        public const float DefaultRadius = 0.5f;
        public const float DefaultScreenRadius = 0.2f;
        public const float DefaultSlopeCompensation = 4f;
        public const float DefaultBackfaceBoost = 0f;

        public const float MipBiasOffset = -4f;
        public const float BackfaceThreshold = 0.5f;
        public const float FilterDepthSensitivity = 512f;
        public const float FilterNormalSensitivity = 128f;

        /// <summary>詰めたデータのミップの段数。前処理のカーネルが 8 枚の UAV を前提にしている</summary>
        public const int MipCount = 8;

        /// <summary>ミップを MipCount 段取れる最小の短辺 (px)</summary>
        public const int MinScreenSize = 1 << (MipCount - 1);

        public uint packedResolution;
        public float depthScale;
        public float depthOffset;
        public float normalBias;
        public float radius;
        public Vector4 unprojectParams;
        public Vector4 projectionParams;
        public float maxApparentCircleRadiusCoefficient;
        public float mipBias;
        public float inverseMaxSlopeCompensation;
        public float backfaceBoost;
        public float intensity;

        private static readonly int[] SampleCounts = { 4, 6, 8, 12, 16, 24, 32 };

        /// <summary>範囲外の品質の値を Medium にして返す</summary>
        public static ObscuranceEffect.CortaoQuality Normalize(ObscuranceEffect.CortaoQuality quality)
        {
            var index = (int)quality;
            return index >= 0 && index < SampleCounts.Length ? quality : ObscuranceEffect.CortaoQuality.Medium;
        }

        /// <summary>品質の段階が使う 1 画素あたりのサンプル数。範囲外の値は Medium の数を返す</summary>
        public static int SampleCountOf(ObscuranceEffect.CortaoQuality quality)
        {
            return SampleCounts[(int)Normalize(quality)];
        }

        /// <summary>品質の段階に対応する本処理のカーネル名 (CortaoAO.compute の #pragma kernel)</summary>
        public static string MainKernelName(ObscuranceEffect.CortaoQuality quality)
        {
            return "Main" + SampleCountOf(quality);
        }

        /// <summary>
        /// projection は GL 形式の透視投影 (Camera.projectionMatrix)。near/far はカメラの値で、
        /// reversedZ のときは深度バッファが near で 1 になる前提で入れ替える。
        /// width・height は 1〜65535。設定値は有効な範囲へ収め、NaN・無限大は既定値にする。
        /// 原本の列優先の projectionMatrix[2][0]・[2][1] は Unity の m02・m12、逆行列の [3][0]・[3][1] は m03・m13 に対応する
        /// </summary>
        public static CortaoParameters Compute(
            Matrix4x4 projection, int width, int height, float near, float far, bool reversedZ,
            float radius, float screenRadius, float slopeCompensation, float backfaceBoost, float intensity)
        {
            var p = new CortaoParameters();
            p.packedResolution = (uint)width | ((uint)height << 16);

            var nearPlane = reversedZ ? far : near;
            var farPlane = reversedZ ? near : far;
            p.depthScale = (nearPlane - farPlane) / (nearPlane * farPlane);
            p.depthOffset = 1f / nearPlane;

            // Matrix4x4.inverse は採らない。ネイティブ呼び出しを要するためテストから使えない
            var invX = 1f / projection.m00;
            var invY = 1f / projection.m11;
            var invOffsetX = projection.m02 / projection.m00;
            var invOffsetY = projection.m12 / projection.m11;
            p.normalBias = invX / width * Mathf.Sqrt(2f);
            p.radius = Sanitize(radius, 0.01f, 100f, DefaultRadius);
            p.unprojectParams = new Vector4(
                2f * invX, 2f * invY, -invX + invOffsetX, -invY + invOffsetY);
            p.projectionParams = new Vector4(
                0.5f * projection.m00, 0.5f * projection.m11,
                -0.5f + 0.5f * projection.m02, -0.5f + 0.5f * projection.m12);

            var safeScreenRadius = Sanitize(screenRadius, 0.01f, 1f, DefaultScreenRadius);
            var maxApparentCircleRadius = invY * safeScreenRadius * 2f;
            p.maxApparentCircleRadiusCoefficient =
                maxApparentCircleRadius / Mathf.Sqrt(maxApparentCircleRadius * maxApparentCircleRadius + 1f);
            p.mipBias = Mathf.Log(projection.m11 * height * 0.5f, 2f) + MipBiasOffset;
            p.inverseMaxSlopeCompensation =
                1f / Sanitize(slopeCompensation, 1f, 16f, DefaultSlopeCompensation);
            p.backfaceBoost = Sanitize(backfaceBoost, 0f, 1f, DefaultBackfaceBoost);
            p.intensity = Sanitize(intensity, 0f, 10f, DefaultIntensity);
            return p;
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
