using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class WithRender
    {
        public int calls;
        private void OnRenderImage(RenderTexture s, RenderTexture d) { calls++; }
    }

    public class WithHooks
    {
        public string log = "";
        private void OnPreCull() { log += "c"; }
        private void OnPreRender() { log += "r"; }
        private void OnRenderImage(RenderTexture s, RenderTexture d) { }
    }

    public class Opaque
    {
        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture s, RenderTexture d) { }
    }

    public class NoRender { }

    public class Derived : WithRender { }

    // 並列実行は採らない。LegacyEffectInvoker のキャッシュはメインスレッド専用で、同時に呼ぶと同じ型の項目が二重に作られる
    [Collection("LegacyEffectInvoker")]
    public class LegacyEffectInvokerTests
    {
        [Fact]
        public void Get_InvokesPrivateOnRenderImage()
        {
            var o = new WithRender();
            LegacyEffectInvoker.Get(typeof(WithRender)).renderImage(o, null, null);
            Assert.Equal(1, o.calls);
        }

        [Fact]
        public void Get_FindsHooks()
        {
            var o = new WithHooks();
            var e = LegacyEffectInvoker.Get(typeof(WithHooks));
            e.preCull(o);
            e.preRender(o);
            Assert.Equal("cr", o.log);
        }

        [Fact]
        public void Get_OpaqueAttribute_SetsAfterOpaqueStage()
        {
            Assert.Equal(EffectStage.AfterOpaque, LegacyEffectInvoker.Get(typeof(Opaque)).stage);
        }

        [Fact]
        public void Get_NoAttribute_IsAfterPostProcess()
        {
            Assert.Equal(EffectStage.AfterPostProcess, LegacyEffectInvoker.Get(typeof(WithRender)).stage);
        }

        [Fact]
        public void Get_NoRenderMethod_AllHooksNull()
        {
            var e = LegacyEffectInvoker.Get(typeof(NoRender));
            Assert.Null(e.renderImage);
            Assert.Null(e.preCull);
            Assert.Null(e.preRender);
        }

        [Fact]
        public void Get_PrivateMethodOnBaseClass_IsFoundAndInvokedOnDerivedInstance()
        {
            var o = new Derived();
            LegacyEffectInvoker.Get(typeof(Derived)).renderImage(o, null, null);
            Assert.Equal(1, o.calls);
        }

        [Fact]
        public void Get_SameType_ReturnsCachedEntry()
        {
            Assert.Same(LegacyEffectInvoker.Get(typeof(WithRender)), LegacyEffectInvoker.Get(typeof(WithRender)));
        }
    }
}
