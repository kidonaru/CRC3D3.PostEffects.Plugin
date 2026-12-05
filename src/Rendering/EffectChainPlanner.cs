using System;
using System.Collections.Generic;
using System.Reflection;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>カメラ上のコンポーネントから、1 つの描画位置で呼ぶエフェクトの並びを決める</summary>
    public static class EffectChainPlanner
    {
        /// <summary>
        /// result を空にしてから、components のうち「有効・故障していない・assembly に属する型で、
        /// OnRenderImage を持ち、描画位置が stage と一致する」ものを入力の順で入れる。
        /// components は GetComponents の戻り順 (= 旧来の OnRenderImage の呼び出し順) を渡す
        /// </summary>
        public static void Plan<T>(IList<T> components, EffectStage stage, Func<T, Type> typeOf,
            Func<T, bool> isEnabled, Func<T, bool> isFaulted, Assembly assembly, List<T> result)
        {
            result.Clear();
            for (var i = 0; i < components.Count; i++)
            {
                var component = components[i];
                if (!isEnabled(component) || isFaulted(component))
                {
                    continue;
                }

                var type = typeOf(component);
                if (type.Assembly != assembly)
                {
                    continue;
                }

                var entry = LegacyEffectInvoker.Get(type);
                if (entry.renderImage == null || entry.stage != stage)
                {
                    continue;
                }

                result.Add(component);
            }
        }
    }
}
