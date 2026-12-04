using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class BandingPlanTests
    {
        [Theory]
        [InlineData(true, true, true, true, true)]
        [InlineData(true, true, false, true, false)]
        [InlineData(true, false, true, false, true)]
        [InlineData(true, false, false, false, false)]
        [InlineData(false, true, true, false, false)]
        [InlineData(false, true, false, false, false)]
        [InlineData(false, false, true, false, false)]
        [InlineData(false, false, false, false, false)]
        public void 有効なときだけ選んだ項目を扱う(
            bool enabled, bool highPrecision, bool dither, bool expectedPrecision, bool expectedDither)
        {
            var setting = new BandingSetting { enabled = true, highPrecision = highPrecision, dither = dither };
            var plan = BandingPlan.From(setting, enabled);

            Assert.Equal(expectedPrecision, plan.ownsPrecision);
            Assert.Equal(expectedDither, plan.dither);
        }

        [Fact]
        public void 既定の設定で有効にすると精度とディザの両方を扱う()
        {
            var plan = BandingPlan.From(new BandingSetting(), true);

            Assert.True(plan.ownsPrecision);
            Assert.True(plan.dither);
        }
    }
}
