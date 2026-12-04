using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Xunit;

namespace CRC3D3.PostEffects.Plugin.Tests
{
    public class PlanA { private void OnRenderImage(RenderTexture s, RenderTexture d) { } }
    public class PlanB { private void OnRenderImage(RenderTexture s, RenderTexture d) { } }
    public class PlanC { private void OnRenderImage(RenderTexture s, RenderTexture d) { } }
    public class PlanOpaque { [ImageEffectOpaque] private void OnRenderImage(RenderTexture s, RenderTexture d) { } }
    public class PlanNoRender { }
    public class PlanFinal : IFinalEffect { private void OnRenderImage(RenderTexture s, RenderTexture d) { } }
    public class PlanFinal2 : IFinalEffect { private void OnRenderImage(RenderTexture s, RenderTexture d) { } }

    // 並列実行は採らない。LegacyEffectInvoker のキャッシュはメインスレッド専用で、同時に呼ぶと同じ型の項目が二重に作られる
    [Collection("LegacyEffectInvoker")]
    public class EffectChainPlannerTests
    {
        private record Item(Type type, bool enabled, bool faulted);

        private static List<Item> Plan(IList<Item> items, EffectStage stage, List<Item> result = null)
        {
            result ??= new List<Item>();
            EffectChainPlanner.Plan(items, stage, i => i.type, i => i.enabled, i => i.faulted,
                typeof(EffectChainPlannerTests).Assembly, result);
            return result;
        }

        private static Type[] Types(List<Item> items) => items.Select(i => i.type).ToArray();

        [Fact]
        public void Plan_KeepsComponentOrder_AndSkipsDisabled()
        {
            var items = new[] { new Item(typeof(PlanA), true, false), new Item(typeof(PlanB), false, false), new Item(typeof(PlanC), true, false) };
            Assert.Equal(new[] { typeof(PlanA), typeof(PlanC) }, Types(Plan(items, EffectStage.AfterPostProcess)));
        }

        [Fact]
        public void Plan_SplitsByStage()
        {
            var items = new[] { new Item(typeof(PlanOpaque), true, false), new Item(typeof(PlanA), true, false) };
            Assert.Equal(new[] { typeof(PlanOpaque) }, Types(Plan(items, EffectStage.AfterOpaque)));
            Assert.Equal(new[] { typeof(PlanA) }, Types(Plan(items, EffectStage.AfterPostProcess)));
        }

        [Fact]
        public void Plan_SkipsTypesFromOtherAssemblies()
        {
            var items = new[] { new Item(typeof(string), true, false), new Item(typeof(PlanA), true, false) };
            Assert.Equal(new[] { typeof(PlanA) }, Types(Plan(items, EffectStage.AfterPostProcess)));
        }

        [Fact]
        public void Plan_SkipsTypesWithoutOnRenderImage()
        {
            var items = new[] { new Item(typeof(PlanNoRender), true, false), new Item(typeof(PlanA), true, false) };
            Assert.Equal(new[] { typeof(PlanA) }, Types(Plan(items, EffectStage.AfterPostProcess)));
        }

        [Fact]
        public void Plan_Faulted_IsSkipped_OthersRemain()
        {
            var items = new[] { new Item(typeof(PlanA), true, false), new Item(typeof(PlanB), true, true), new Item(typeof(PlanC), true, false) };
            Assert.Equal(new[] { typeof(PlanA), typeof(PlanC) }, Types(Plan(items, EffectStage.AfterPostProcess)));
        }

        [Fact]
        public void Plan_ClearsResultBeforeFilling()
        {
            var result = new List<Item> { new Item(typeof(PlanB), true, false) };
            var items = new[] { new Item(typeof(PlanA), true, false) };
            Assert.Equal(new[] { typeof(PlanA) }, Types(Plan(items, EffectStage.AfterPostProcess, result)));
        }

        [Fact]
        public void Plan_FinalEffect_IsLast_OthersKeepInputOrder()
        {
            var items = new[]
            {
                new Item(typeof(PlanFinal2), true, false), new Item(typeof(PlanA), true, false),
                new Item(typeof(PlanFinal), true, false), new Item(typeof(PlanB), true, false),
                new Item(typeof(PlanC), true, false),
            };
            Assert.Equal(new[] { typeof(PlanA), typeof(PlanB), typeof(PlanC), typeof(PlanFinal2), typeof(PlanFinal) },
                Types(Plan(items, EffectStage.AfterPostProcess)));
        }

        [Fact]
        public void Plan_FinalEffect_DisabledOrFaulted_IsSkipped()
        {
            var items = new[]
            {
                new Item(typeof(PlanFinal), false, false), new Item(typeof(PlanFinal2), true, true), new Item(typeof(PlanA), true, false),
            };
            Assert.Equal(new[] { typeof(PlanA) }, Types(Plan(items, EffectStage.AfterPostProcess)));
        }

        [Fact]
        public void Plan_Empty_LeavesResultEmpty()
        {
            var result = new List<Item> { new Item(typeof(PlanB), true, false) };
            Assert.Empty(Plan(new Item[0], EffectStage.AfterPostProcess, result));
        }
    }
}
