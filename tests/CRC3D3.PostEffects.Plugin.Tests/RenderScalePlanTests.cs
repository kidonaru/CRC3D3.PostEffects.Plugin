using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class RenderScalePlanTests
    {
        [Fact]
        public void 無効なら何も所有しない()
        {
            var setting = new RenderScaleSetting { enabled = true, scale = 0.5f, filter = RenderUpscaleFilter.Fsr };
            var plan = RenderScalePlan.From(setting, false);

            Assert.False(plan.ownsScale);
            Assert.False(plan.ownsFilter);
        }

        [Fact]
        public void 拡大するときは倍率と拡大の方法を所有する()
        {
            var setting = new RenderScaleSetting { scale = 0.5f, filter = RenderUpscaleFilter.Fsr };
            var plan = RenderScalePlan.From(setting, true);

            Assert.True(plan.ownsScale);
            Assert.True(plan.ownsFilter);
            Assert.Equal(0.5f, plan.scale);
            Assert.Equal(RenderUpscaleFilter.Fsr, plan.filter);
        }

        [Theory]
        [InlineData(1f)]
        [InlineData(1.5f)]
        [InlineData(2f)]
        public void 等倍以上では倍率だけを所有し拡大の方法は所有しない(float scale)
        {
            var setting = new RenderScaleSetting { scale = scale, filter = RenderUpscaleFilter.Point };
            var plan = RenderScalePlan.From(setting, true);

            Assert.True(plan.ownsScale);
            Assert.False(plan.ownsFilter);
            Assert.Equal(scale, plan.scale);
        }

        [Theory]
        [InlineData(0.96f)]
        [InlineData(1.04f)]
        public void URPが等倍として扱う倍率は1にそろえ拡大の方法を所有しない(float scale)
        {
            var setting = new RenderScaleSetting { scale = scale, filter = RenderUpscaleFilter.Fsr };
            var plan = RenderScalePlan.From(setting, true);

            Assert.Equal(1f, plan.scale);
            Assert.False(plan.ownsFilter);
        }

        [Theory]
        [InlineData(0.94f, 0.94f)]
        [InlineData(1.06f, 1.06f)]
        [InlineData(0.1f, 0.5f)]
        [InlineData(-3f, 0.5f)]
        [InlineData(2.5f, 2f)]
        [InlineData(100f, 2f)]
        public void 倍率は範囲へ収める(float scale, float expected)
        {
            var plan = RenderScalePlan.From(new RenderScaleSetting { scale = scale }, true);

            Assert.Equal(expected, plan.scale);
        }

        [Theory]
        [InlineData(float.NaN)]
        [InlineData(float.PositiveInfinity)]
        [InlineData(float.NegativeInfinity)]
        public void 数でない倍率は1にする(float scale)
        {
            var plan = RenderScalePlan.From(new RenderScaleSetting { scale = scale }, true);

            Assert.Equal(1f, plan.scale);
            Assert.False(plan.ownsFilter);
        }

        [Fact]
        public void 未定義の拡大の方法は既定値にする()
        {
            var setting = new RenderScaleSetting { scale = 0.5f, filter = (RenderUpscaleFilter)99 };
            var plan = RenderScalePlan.From(setting, true);

            Assert.Equal(RenderUpscaleFilter.Auto, plan.filter);
        }
    }
}
