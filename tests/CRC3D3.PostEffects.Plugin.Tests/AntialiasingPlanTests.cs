using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class AntialiasingPlanTests
    {
        [Fact]
        public void ポストエフェクトはカメラの項目を何も所有せず自前で描く()
        {
            var plan = AntialiasingPlan.From(new AntialiasingSetting(), true);

            Assert.True(plan.drawsPostEffect);
            Assert.False(plan.ownsMode);
            Assert.False(plan.ownsSmaaQuality);
            Assert.False(plan.ownsAllowMsaa);
            Assert.False(plan.ownsTaa);
        }

        [Fact]
        public void SMAAは方式と品質だけを所有する()
        {
            var setting = new AntialiasingSetting { method = AntialiasingMethod.Smaa, smaaQuality = SmaaQuality.Low };
            var plan = AntialiasingPlan.From(setting, true);

            Assert.Equal(AntialiasingMethod.Smaa, plan.method);
            Assert.False(plan.drawsPostEffect);
            Assert.True(plan.ownsMode);
            Assert.True(plan.ownsSmaaQuality);
            Assert.False(plan.ownsAllowMsaa);
            Assert.False(plan.ownsTaa);
            Assert.Equal(SmaaQuality.Low, plan.smaaQuality);
        }

        [Fact]
        public void TAAは方式とallowMSAAとTAAの値を所有しSMAAの品質は所有しない()
        {
            var setting = new AntialiasingSetting
            {
                method = AntialiasingMethod.Taa,
                taaQuality = TaaQuality.VeryHigh,
                taaFrameInfluence = 0.25f,
                taaJitterScale = 0.5f,
                taaMipBias = -0.5f,
                taaVarianceClampScale = 2f,
                taaSharpening = 0.3f,
            };
            var plan = AntialiasingPlan.From(setting, true);

            Assert.Equal(AntialiasingMethod.Taa, plan.method);
            Assert.False(plan.drawsPostEffect);
            Assert.True(plan.ownsMode);
            Assert.False(plan.ownsSmaaQuality);
            Assert.True(plan.ownsAllowMsaa);
            Assert.True(plan.ownsTaa);
            Assert.Equal(TaaQuality.VeryHigh, plan.taa.quality);
            Assert.Equal(0.75f, plan.taa.baseBlendFactor, 5);
            Assert.Equal(0.5f, plan.taa.jitterScale);
            Assert.Equal(-0.5f, plan.taa.mipBias);
            Assert.Equal(2f, plan.taa.varianceClampScale);
            Assert.Equal(0.3f, plan.taa.contrastAdaptiveSharpening);
        }

        [Fact]
        public void 無効なら手法に関わらず何も所有しない()
        {
            var setting = new AntialiasingSetting { method = AntialiasingMethod.Taa };
            var plan = AntialiasingPlan.From(setting, false);

            Assert.Equal(AntialiasingMethod.PostEffect, plan.method);
            Assert.False(plan.ownsMode);
            Assert.False(plan.ownsAllowMsaa);
            Assert.False(plan.ownsTaa);
        }

        [Fact]
        public void 既定のTAAの値はURPのTemporalAASettingsCreateと同じ()
        {
            var plan = AntialiasingPlan.From(new AntialiasingSetting { method = AntialiasingMethod.Taa }, true);

            Assert.Equal(TaaQuality.High, plan.taa.quality);
            Assert.Equal(0.9f, plan.taa.baseBlendFactor, 5);
            Assert.Equal(1f, plan.taa.jitterScale);
            Assert.Equal(0f, plan.taa.mipBias);
            Assert.Equal(0.9f, plan.taa.varianceClampScale);
            Assert.Equal(0f, plan.taa.contrastAdaptiveSharpening);
            Assert.Equal(SmaaQuality.High, plan.smaaQuality);
        }

        [Fact]
        public void 範囲外の値は範囲へ収める()
        {
            var setting = new AntialiasingSetting
            {
                method = AntialiasingMethod.Taa,
                taaFrameInfluence = 0f,
                taaJitterScale = 3f,
                taaMipBias = -5f,
                taaVarianceClampScale = 100f,
                taaSharpening = -1f,
            };
            var plan = AntialiasingPlan.From(setting, true);

            Assert.Equal(1f - AntialiasingPlan.MinFrameInfluence, plan.taa.baseBlendFactor, 5);
            Assert.Equal(1f, plan.taa.jitterScale);
            Assert.Equal(-1f, plan.taa.mipBias);
            Assert.Equal(AntialiasingPlan.MaxVarianceClampScale, plan.taa.varianceClampScale);
            Assert.Equal(0f, plan.taa.contrastAdaptiveSharpening);
        }

        [Fact]
        public void NaNと無限大と未定義の列挙値は既定値にする()
        {
            var setting = new AntialiasingSetting
            {
                method = AntialiasingMethod.Taa,
                smaaQuality = (SmaaQuality)99,
                taaQuality = (TaaQuality)(-1),
                taaFrameInfluence = float.NaN,
                taaJitterScale = float.PositiveInfinity,
                taaMipBias = float.NegativeInfinity,
                taaVarianceClampScale = float.NaN,
                taaSharpening = float.NaN,
            };
            var plan = AntialiasingPlan.From(setting, true);

            Assert.Equal(SmaaQuality.High, plan.smaaQuality);
            Assert.Equal(TaaQuality.High, plan.taa.quality);
            Assert.Equal(0.9f, plan.taa.baseBlendFactor, 5);
            Assert.Equal(1f, plan.taa.jitterScale);
            Assert.Equal(0f, plan.taa.mipBias);
            Assert.Equal(0.9f, plan.taa.varianceClampScale);
            Assert.Equal(0f, plan.taa.contrastAdaptiveSharpening);
        }

        [Fact]
        public void 未定義の手法はポストエフェクトにする()
        {
            var plan = AntialiasingPlan.From(new AntialiasingSetting { method = (AntialiasingMethod)7 }, true);

            Assert.True(plan.drawsPostEffect);
            Assert.False(plan.ownsMode);
        }
    }
}
