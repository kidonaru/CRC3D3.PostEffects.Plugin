using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class CortaoParametersTests
    {
        private const float Near = 0.3f;
        private const float Far = 50f;

        // 対称な視錐台は採らない。射影のオフセットの取り違えを見分けられない
        private static readonly Matrix4x4 OffCenter = Frustum(-0.2f, 0.4f, -0.1f, 0.25f);

        // Matrix4x4.Frustum は採らない。ネイティブ呼び出しを要するためテストから使えない
        private static Matrix4x4 Frustum(float left, float right, float bottom, float top)
        {
            var m = Matrix4x4.zero;
            m.m00 = 2f * Near / (right - left);
            m.m02 = (right + left) / (right - left);
            m.m11 = 2f * Near / (top - bottom);
            m.m12 = (top + bottom) / (top - bottom);
            m.m22 = -(Far + Near) / (Far - Near);
            m.m23 = -2f * Far * Near / (Far - Near);
            m.m32 = -1f;
            return m;
        }

        private static CortaoParameters Compute(bool reversedZ, ObscuranceSetting setting = null)
        {
            var s = setting ?? new ObscuranceSetting();
            return CortaoParameters.Compute(
                OffCenter, 1920, 1080, Near, Far, reversedZ,
                s.cortaoRadius, s.cortaoScreenRadius, s.cortaoSlopeCompensation, s.cortaoBackfaceBoost, s.cortaoIntensity);
        }

        private static float LinearDepth(CortaoParameters p, float depth)
        {
            return 1f / (depth * p.depthScale + p.depthOffset);
        }

        /// <summary>D3D 形式の 0〜1 の深度バッファ値を返す</summary>
        private static float HardwareDepth(float viewDistance, bool reversedZ)
        {
            var standard = Far / (Far - Near) * (1f - Near / viewDistance);
            return reversedZ ? 1f - standard : standard;
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void 深度バッファの値からカメラからの距離に戻せる(bool reversedZ)
        {
            var p = Compute(reversedZ);
            foreach (var distance in new[] { Near, 1f, 5f, Far })
            {
                Assert.Equal(distance, LinearDepth(p, HardwareDepth(distance, reversedZ)), distance * 1e-4f);
            }
        }

        [Theory]
        [InlineData(false, 1f)]
        [InlineData(true, 0f)]
        public void 空の深度の符号は原本の判定と合う(bool reversedZ, float skyDepth)
        {
            var p = Compute(reversedZ);
            Assert.Equal(skyDepth, p.depthScale < 0f ? 1f : 0f);
        }

        [Fact]
        public void 射影の定数で求めたUVがUnityの射影と一致する()
        {
            var p = Compute(false);
            var view = new Vector3(0.7f, -0.4f, -3f);
            var clip = OffCenter * new Vector4(view.x, view.y, view.z, 1f);
            var expected = new Vector2(clip.x / clip.w * 0.5f + 0.5f, clip.y / clip.w * 0.5f + 0.5f);

            var pp = p.projectionParams;
            var actual = new Vector2(
                (pp.x * view.x + pp.z * view.z) / -view.z,
                (pp.y * view.y + pp.w * view.z) / -view.z);

            Assert.Equal(expected.x, actual.x, 4);
            Assert.Equal(expected.y, actual.y, 4);
        }

        [Fact]
        public void 逆射影の定数でUVと距離からビュー空間の位置に戻せる()
        {
            var p = Compute(false);
            var view = new Vector3(0.7f, -0.4f, -3f);
            var clip = OffCenter * new Vector4(view.x, view.y, view.z, 1f);
            var uv = new Vector2(clip.x / clip.w * 0.5f + 0.5f, clip.y / clip.w * 0.5f + 0.5f);

            var up = p.unprojectParams;
            var depth = -view.z;
            Assert.Equal(view.x, (uv.x * up.x + up.z) * depth, 4);
            Assert.Equal(view.y, (uv.y * up.y + up.w) * depth, 4);
        }

        [Fact]
        public void ミップのバイアスは画面の高さと縦の画角から求める()
        {
            var p = Compute(false);
            Assert.Equal(Mathf.Log(OffCenter.m11 * 1080f * 0.5f, 2f) - 4f, p.mipBias, 4);
        }

        [Fact]
        public void 範囲外の設定値は収める()
        {
            var setting = new ObscuranceSetting
            {
                cortaoSlopeCompensation = 0f,
                cortaoRadius = -1f,
                cortaoBackfaceBoost = 3f,
                cortaoIntensity = 100f,
            };
            var p = Compute(false, setting);
            Assert.Equal(1f, p.inverseMaxSlopeCompensation);
            Assert.Equal(0.01f, p.radius);
            Assert.Equal(1f, p.backfaceBoost);
            Assert.Equal(10f, p.intensity);
        }

        [Fact]
        public void 非有限の設定値は既定値にする()
        {
            var setting = new ObscuranceSetting
            {
                cortaoRadius = float.NaN,
                cortaoScreenRadius = float.PositiveInfinity,
                cortaoIntensity = float.NegativeInfinity,
            };
            var p = Compute(false, setting);
            var defaults = Compute(false);
            Assert.Equal(CortaoParameters.DefaultRadius, p.radius);
            Assert.Equal(defaults.maxApparentCircleRadiusCoefficient, p.maxApparentCircleRadiusCoefficient);
            Assert.Equal(CortaoParameters.DefaultIntensity, p.intensity);
        }

        [Theory]
        [InlineData(ObscuranceEffect.CortaoQuality.Minimal, 4)]
        [InlineData(ObscuranceEffect.CortaoQuality.VeryLow, 6)]
        [InlineData(ObscuranceEffect.CortaoQuality.Low, 8)]
        [InlineData(ObscuranceEffect.CortaoQuality.Medium, 12)]
        [InlineData(ObscuranceEffect.CortaoQuality.High, 16)]
        [InlineData(ObscuranceEffect.CortaoQuality.VeryHigh, 24)]
        [InlineData(ObscuranceEffect.CortaoQuality.Ultra, 32)]
        [InlineData((ObscuranceEffect.CortaoQuality)99, 12)]
        public void 品質の段階からサンプル数とカーネル名を引ける(ObscuranceEffect.CortaoQuality quality, int count)
        {
            Assert.Equal(count, CortaoParameters.SampleCountOf(quality));
            Assert.Equal("Main" + count, CortaoParameters.MainKernelName(quality));
        }
    }
}
