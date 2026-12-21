using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class SkyFogColorTests
    {
        private static readonly Color Sky = new Color(1f, 0.48f, 0.11f, 0.4f);

        private static readonly TimeOfDayWeights Day = new TimeOfDayWeights { day = 1f };
        private static readonly TimeOfDayWeights Twilight = new TimeOfDayWeights { twilight = 1f };
        private static readonly TimeOfDayWeights Night = new TimeOfDayWeights { night = 1f };

        private static SkyFogDensity Density()
        {
            return new SkyFogDensity
            {
                dayFirst = 0.1f, dayLast = 0.9f,
                twilightFirst = 0.2f, twilightLast = 0.7f,
                nightFirst = 0.05f, nightLast = 0.3f,
            };
        }

        [Fact]
        public void 空に時間帯別の指定色を混ぜても濃さは変わらない()
        {
            var density = Density();
            density.colorMix = 0.5f;
            density.dayColor = Color.red;
            density.twilightColor = Color.blue;
            var weights = new TimeOfDayWeights { day = 1f, twilight = 1f };
            SkyFogColor.Resolve(Color.white, density, weights, out var first, out var last);
            Assert.Equal(0.75f, first.r, 4);
            Assert.Equal(0.5f, first.g, 4);
            Assert.Equal(0.75f, first.b, 4);
            Assert.Equal(0.15f, first.a, 4);
            Assert.Equal(0.8f, last.a, 4);
        }

        [Fact]
        public void 指定色の割合が一なら夜は空の色に依存しない()
        {
            var density = Density();
            density.colorMix = 1f;
            density.nightColor = Color.blue;
            SkyFogColor.Resolve(Sky, density, Night, out _, out var last);
            Assert.Equal(new Color(0f, 0f, 1f, 0.3f), last);
        }

        [Fact]
        public void 色は空のRGBのまま()
        {
            SkyFogColor.Resolve(Sky, Density(), Night, out var first, out var last);
            Assert.Equal(new Color(1f, 0.48f, 0.11f, 0.05f), first);
            Assert.Equal(new Color(1f, 0.48f, 0.11f, 0.3f), last);
        }

        [Fact]
        public void 昼は昼の濃さ()
        {
            SkyFogColor.Resolve(Sky, Density(), Day, out var first, out var last);
            Assert.Equal(0.1f, first.a, 4);
            Assert.Equal(0.9f, last.a, 4);
        }

        [Fact]
        public void 朝夕は朝夕の濃さ()
        {
            SkyFogColor.Resolve(Sky, Density(), Twilight, out var first, out var last);
            Assert.Equal(0.2f, first.a, 4);
            Assert.Equal(0.7f, last.a, 4);
        }

        [Fact]
        public void 夜は夜の濃さ()
        {
            SkyFogColor.Resolve(Sky, Density(), Night, out var first, out var last);
            Assert.Equal(0.05f, first.a, 4);
            Assert.Equal(0.3f, last.a, 4);
        }

        [Fact]
        public void 朝夕と夜の途中はその間の濃さ()
        {
            SkyFogColor.Resolve(Sky, Density(), new TimeOfDayWeights { twilight = 0.5f, night = 0.5f },
                out var first, out var last);
            Assert.Equal(0.125f, first.a, 4);
            Assert.Equal(0.5f, last.a, 4);
        }

        [Fact]
        public void 重みが全部0なら昼の濃さ()
        {
            SkyFogColor.Resolve(Sky, Density(), new TimeOfDayWeights(), out var first, out var last);
            Assert.Equal(0.1f, first.a, 4);
            Assert.Equal(0.9f, last.a, 4);
        }

        [Fact]
        public void 濃さは0から1に収める()
        {
            var density = new SkyFogDensity { nightFirst = -0.5f, nightLast = 2f };
            SkyFogColor.Resolve(Sky, density, Night, out var first, out var last);
            Assert.Equal(0f, first.a, 4);
            Assert.Equal(1f, last.a, 4);
        }

        [Theory]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        [InlineData(float.NegativeInfinity)]
        public void 濃さが有限でなければその欄の既定値として扱う(float value)
        {
            var density = new SkyFogDensity { nightFirst = value, nightLast = value };
            SkyFogColor.Resolve(Sky, density, Night, out var first, out var last);
            Assert.Equal(SkyFogDensity.DefaultFirst, first.a, 4);
            Assert.Equal(SkyFogDensity.DefaultNightLast, last.a, 4);
        }

        [Fact]
        public void 有限でない欄があっても他の時間帯の濃さと混ぜられる()
        {
            var density = new SkyFogDensity { dayLast = 0.4f, nightLast = float.NaN };
            SkyFogColor.Resolve(Sky, density, new TimeOfDayWeights { day = 0.5f, night = 0.5f },
                out _, out var last);
            Assert.Equal(0.575f, last.a, 4);
        }
    }
}
