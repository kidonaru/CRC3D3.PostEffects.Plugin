using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>旧来のイメージエフェクトをどの位置で描くか</summary>
    public enum EffectStage
    {
        /// <summary>不透明物とスカイボックスの直後 ([ImageEffectOpaque] 付き)</summary>
        AfterOpaque,
        /// <summary>URP のポスト処理の後</summary>
        AfterPostProcess,
    }

    /// <summary>
    /// 1 つの型について、Unity が URP で呼ばなくなったメッセージ関数の呼び出し口をまとめたもの。
    /// 該当メソッドが無い項目は null
    /// </summary>
    public sealed class LegacyEffectEntry
    {
        public Action<object, RenderTexture, RenderTexture> renderImage;
        public Action<object> preCull;
        public Action<object> preRender;
        public EffectStage stage = EffectStage.AfterPostProcess;
    }

    /// <summary>OnRenderImage / OnPreCull / OnPreRender を型ごとにデリゲートとして束縛し、キャッシュする</summary>
    public static class LegacyEffectInvoker
    {
        private static readonly Dictionary<Type, LegacyEffectEntry> _cache = new Dictionary<Type, LegacyEffectEntry>();

        private const BindingFlags MethodFlags =
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;

        private static readonly Type[] RenderImageParams = { typeof(RenderTexture), typeof(RenderTexture) };

        private static readonly MethodInfo BindRenderMethod =
            typeof(LegacyEffectInvoker).GetMethod(nameof(BindRender), BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly MethodInfo BindHookMethod =
            typeof(LegacyEffectInvoker).GetMethod(nameof(BindHook), BindingFlags.Static | BindingFlags.NonPublic);

        /// <summary>type の呼び出し口を返す。同じ型には同じインスタンスを返す。メインスレッドから呼ぶこと</summary>
        public static LegacyEffectEntry Get(Type type)
        {
            if (_cache.TryGetValue(type, out var entry))
            {
                return entry;
            }

            entry = new LegacyEffectEntry();

            var render = FindMethod(type, "OnRenderImage", RenderImageParams);
            if (render != null)
            {
                entry.renderImage = (Action<object, RenderTexture, RenderTexture>)
                    BindRenderMethod.MakeGenericMethod(render.DeclaringType).Invoke(null, new object[] { render });
                entry.stage = render.IsDefined(typeof(ImageEffectOpaque), false)
                    ? EffectStage.AfterOpaque
                    : EffectStage.AfterPostProcess;
            }

            entry.preCull = BindHookOrNull(FindMethod(type, "OnPreCull", Type.EmptyTypes));
            entry.preRender = BindHookOrNull(FindMethod(type, "OnPreRender", Type.EmptyTypes));

            _cache[type] = entry;
            return entry;
        }

        // Unity と同じく、private を含めて派生側から基底へ遡って最初に見つかったものを使う
        private static MethodInfo FindMethod(Type type, string name, Type[] parameters)
        {
            for (var t = type; t != null && t != typeof(object); t = t.BaseType)
            {
                var method = t.GetMethod(name, MethodFlags, null, parameters, null);
                if (method != null && method.ReturnType == typeof(void))
                {
                    return method;
                }
            }
            return null;
        }

        private static Action<object> BindHookOrNull(MethodInfo method)
        {
            if (method == null)
            {
                return null;
            }
            return (Action<object>)BindHookMethod.MakeGenericMethod(method.DeclaringType).Invoke(null, new object[] { method });
        }

        // object を第 1 引数に取るデリゲートへ直接束縛する形は採らない。開いたインスタンスデリゲートの第 1 引数は宣言型と互換でなければならず、束縛に失敗する
        // 毎フレーム MethodInfo.Invoke する形も採らない。引数配列の確保が毎フレーム起きる
        private static Action<object, RenderTexture, RenderTexture> BindRender<TDecl>(MethodInfo method) where TDecl : class
        {
            var typed = (Action<TDecl, RenderTexture, RenderTexture>)Delegate.CreateDelegate(
                typeof(Action<TDecl, RenderTexture, RenderTexture>), method);
            return (target, src, dst) => typed((TDecl)target, src, dst);
        }

        private static Action<object> BindHook<TDecl>(MethodInfo method) where TDecl : class
        {
            var typed = (Action<TDecl>)Delegate.CreateDelegate(typeof(Action<TDecl>), method);
            return target => typed((TDecl)target);
        }
    }
}
