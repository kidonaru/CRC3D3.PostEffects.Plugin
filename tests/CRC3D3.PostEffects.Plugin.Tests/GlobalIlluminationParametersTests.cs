using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class GlobalIlluminationParametersTests
    {
        [Theory]
        [InlineData(GlobalIlluminationEffect.Quality.Low, 4, 4)]
        [InlineData(GlobalIlluminationEffect.Quality.Medium, 4, 8)]
        [InlineData(GlobalIlluminationEffect.Quality.High, 8, 8)]
        [InlineData((GlobalIlluminationEffect.Quality)99, 4, 8)]
        [InlineData((GlobalIlluminationEffect.Quality)(-1), 4, 8)]
        public void 品質の段階からスライス数と片側の歩数を引ける(GlobalIlluminationEffect.Quality quality, int slices, int steps)
        {
            var count = GlobalIlluminationParameters.SampleCountOf(quality);
            Assert.Equal(slices, count.slices);
            Assert.Equal(steps, count.steps);
        }

        [Fact]
        public void 品質の値の番号はコンボの位置と同じ連番()
        {
            Assert.Equal(0, (int)GlobalIlluminationEffect.Quality.Low);
            Assert.Equal(1, (int)GlobalIlluminationEffect.Quality.Medium);
            Assert.Equal(2, (int)GlobalIlluminationEffect.Quality.High);
            Assert.Equal(0, (int)GlobalIlluminationEffect.CompositeMode.ReceiverTint);
            Assert.Equal(1, (int)GlobalIlluminationEffect.CompositeMode.Additive);
        }

        [Theory]
        [InlineData(-1f, 0f)]
        [InlineData(0f, 0f)]
        [InlineData(2.5f, 2.5f)]
        [InlineData(4f, 4f)]
        [InlineData(100f, 4f)]
        public void 強度は0から4へ収める(float value, float expected)
        {
            Assert.Equal(expected, GlobalIlluminationParameters.SanitizeIntensity(value));
        }

        [Theory]
        [InlineData(0f, 0.1f)]
        [InlineData(-5f, 0.1f)]
        [InlineData(3f, 3f)]
        [InlineData(20f, 20f)]
        [InlineData(1000f, 20f)]
        public void 半径は0点1から20へ収める(float value, float expected)
        {
            Assert.Equal(expected, GlobalIlluminationParameters.SanitizeRadius(value));
        }

        [Theory]
        [InlineData(-0.5f, 0f)]
        [InlineData(0.3f, 0.3f)]
        [InlineData(1f, 1f)]
        [InlineData(2f, 1f)]
        public void 暗い面を抑える強さは0から1へ収める(float value, float expected)
        {
            Assert.Equal(expected, GlobalIlluminationParameters.SanitizeDarkSuppression(value));
        }

        [Theory]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        [InlineData(float.NegativeInfinity)]
        public void 非有限の値は既定値にする(float value)
        {
            Assert.Equal(GlobalIlluminationParameters.DefaultIntensity, GlobalIlluminationParameters.SanitizeIntensity(value));
            Assert.Equal(GlobalIlluminationParameters.DefaultRadius, GlobalIlluminationParameters.SanitizeRadius(value));
            Assert.Equal(GlobalIlluminationParameters.DefaultDarkSuppression, GlobalIlluminationParameters.SanitizeDarkSuppression(value));
        }

        [Fact]
        public void 設定の既定値は収める範囲の中にあり収めても変わらない()
        {
            var s = new GlobalIlluminationSetting();
            Assert.Equal(s.intensity, GlobalIlluminationParameters.SanitizeIntensity(s.intensity));
            Assert.Equal(s.radius, GlobalIlluminationParameters.SanitizeRadius(s.radius));
            Assert.Equal(s.darkSuppression, GlobalIlluminationParameters.SanitizeDarkSuppression(s.darkSuppression));
        }

        [Theory]
        [InlineData(1920, 1080, false, 1920, 1080)]
        [InlineData(1920, 1080, true, 960, 540)]
        [InlineData(1281, 721, true, 640, 360)]
        [InlineData(1, 1, true, 1, 1)]
        [InlineData(1, 1, false, 1, 1)]
        [InlineData(3, 1, true, 1, 1)]
        public void 収集の解像度は半解像度で2で割って切り捨て1以上にする(int width, int height, bool half, int expectedWidth, int expectedHeight)
        {
            Assert.Equal(new Vector2Int(expectedWidth, expectedHeight), GlobalIlluminationParameters.GatherSize(width, height, half));
        }
    }
}
