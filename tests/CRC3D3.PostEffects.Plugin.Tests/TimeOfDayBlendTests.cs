using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class TimeOfDayBlendTests
    {
        [Fact]
        public void 時間帯の重みで色を混ぜる()
        {
            var weights = new TimeOfDayWeights { day = 1f, twilight = 2f, night = 1f };
            var color = TimeOfDayBlend.Blend(Color.red, Color.green, Color.blue, weights);
            Assert.Equal(new Color(0.25f, 0.5f, 0.25f), color);
        }

        [Fact]
        public void 時刻が不明なら昼の色になる()
        {
            Assert.Equal(Color.red, TimeOfDayBlend.Blend(Color.red, Color.green, Color.blue, default));
        }

        [Fact]
        public void 昼だけなら昼の値()
        {
            var actual = TimeOfDayBlend.Blend(day: 10f, twilight: 40f, night: -30f,
                weights: new TimeOfDayWeights { day = 1f, twilight = 0f, night = 0f });
            Assert.Equal(10f, actual, 4);
        }

        [Fact]
        public void 朝夕だけなら朝夕の値()
        {
            var actual = TimeOfDayBlend.Blend(day: 10f, twilight: 40f, night: -30f,
                weights: new TimeOfDayWeights { day = 0f, twilight = 1f, night = 0f });
            Assert.Equal(40f, actual, 4);
        }

        [Fact]
        public void 夜だけなら夜の値()
        {
            var actual = TimeOfDayBlend.Blend(day: 10f, twilight: 40f, night: -30f,
                weights: new TimeOfDayWeights { day = 0f, twilight = 0f, night = 1f });
            Assert.Equal(-30f, actual, 4);
        }

        [Fact]
        public void 昼と朝夕が半々ならその中間()
        {
            var actual = TimeOfDayBlend.Blend(day: 10f, twilight: 40f, night: -30f,
                weights: new TimeOfDayWeights { day = 0.5f, twilight = 0.5f, night = 0f });
            Assert.Equal(25f, actual, 4);
        }

        [Fact]
        public void 重みの和が1でなくても加重平均になる()
        {
            var actual = TimeOfDayBlend.Blend(day: 10f, twilight: 40f, night: -30f,
                weights: new TimeOfDayWeights { day = 0.2f, twilight = 0.2f, night = 0f });
            Assert.Equal(25f, actual, 4);
        }

        [Fact]
        public void 重みが全部0なら昼の値()
        {
            var actual = TimeOfDayBlend.Blend(day: 10f, twilight: 40f, night: -30f,
                weights: new TimeOfDayWeights { day = 0f, twilight = 0f, night = 0f });
            Assert.Equal(10f, actual, 4);
        }

        [Fact]
        public void 負の重みは0として扱う()
        {
            var actual = TimeOfDayBlend.Blend(day: 10f, twilight: 40f, night: -30f,
                weights: new TimeOfDayWeights { day = 1f, twilight = -5f, night = 0f });
            Assert.Equal(10f, actual, 4);
        }

        [Fact]
        public void NaNの重みは0として扱う()
        {
            var actual = TimeOfDayBlend.Blend(day: 10f, twilight: 40f, night: -30f,
                weights: new TimeOfDayWeights { day = 1f, twilight = float.NaN, night = 0f });
            Assert.Equal(10f, actual, 4);
        }

        [Fact]
        public void 無限大の重みは0として扱う()
        {
            var actual = TimeOfDayBlend.Blend(day: 10f, twilight: 40f, night: -30f,
                weights: new TimeOfDayWeights { day = 1f, twilight = float.PositiveInfinity, night = 0f });
            Assert.Equal(10f, actual, 4);
        }
    }
}
