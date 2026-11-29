using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class SkyFogColorTests
    {
        [Fact]
        public void 色は空から濃さは設定から取る()
        {
            var result = SkyFogColor.WithDensityOf(
                sky: new Color(1f, 0.48f, 0.11f, 0.4f),
                setting: new Color(0.2f, 0.3f, 0.4f, 0.75f),
                densityScale: 1f);
            Assert.Equal(new Color(1f, 0.48f, 0.11f, 0.75f), result);
        }

        [Fact]
        public void 設定の濃さに倍率を掛ける()
        {
            var result = SkyFogColor.WithDensityOf(
                sky: new Color(1f, 0.48f, 0.11f, 0.4f),
                setting: new Color(0.2f, 0.3f, 0.4f, 0.75f),
                densityScale: 0.4f);
            Assert.Equal(0.3f, result.a, 4);
            Assert.Equal(1f, result.r, 4);
        }

        [Fact]
        public void 夜だけなら夜の倍率()
        {
            var scale = SkyFogColor.NightDensityScale(
                nightScale: 0.3f,
                weights: new TimeOfDayWeights { day = 0f, twilight = 0f, night = 1f });
            Assert.Equal(0.3f, scale, 4);
        }

        [Fact]
        public void 昼は倍率を掛けない()
        {
            var scale = SkyFogColor.NightDensityScale(
                nightScale: 0.3f,
                weights: new TimeOfDayWeights { day = 1f, twilight = 0f, night = 0f });
            Assert.Equal(1f, scale, 4);
        }

        [Fact]
        public void 朝夕は倍率を掛けない()
        {
            var scale = SkyFogColor.NightDensityScale(
                nightScale: 0.3f,
                weights: new TimeOfDayWeights { day = 0f, twilight = 1f, night = 0f });
            Assert.Equal(1f, scale, 4);
        }

        [Fact]
        public void 朝夕と夜の途中はその間の倍率()
        {
            var scale = SkyFogColor.NightDensityScale(
                nightScale: 0.3f,
                weights: new TimeOfDayWeights { day = 0f, twilight = 0.5f, night = 0.5f });
            Assert.Equal(0.65f, scale, 4);
        }

        [Theory]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        [InlineData(float.NegativeInfinity)]
        public void 夜の倍率が有限でなければ1として扱う(float nightScale)
        {
            var day = SkyFogColor.NightDensityScale(
                nightScale: nightScale,
                weights: new TimeOfDayWeights { day = 1f, twilight = 0f, night = 0f });
            var night = SkyFogColor.NightDensityScale(
                nightScale: nightScale,
                weights: new TimeOfDayWeights { day = 0f, twilight = 0f, night = 1f });
            Assert.Equal(1f, day, 4);
            Assert.Equal(1f, night, 4);
        }

        [Theory]
        [InlineData(-0.5f, 0f)]
        [InlineData(2f, 1f)]
        public void 夜の倍率は0から1に収める(float nightScale, float expected)
        {
            var scale = SkyFogColor.NightDensityScale(
                nightScale: nightScale,
                weights: new TimeOfDayWeights { day = 0f, twilight = 0f, night = 1f });
            Assert.Equal(expected, scale, 4);
        }

        [Fact]
        public void 重みが全部0なら倍率を掛けない()
        {
            var scale = SkyFogColor.NightDensityScale(
                nightScale: 0.3f,
                weights: new TimeOfDayWeights());
            Assert.Equal(1f, scale, 4);
        }
    }
}
