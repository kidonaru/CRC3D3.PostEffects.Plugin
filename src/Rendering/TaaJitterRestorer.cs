using System;
using COM3D2.MotionTimelineEditor;
using HarmonyLib;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// CRC の影の描画パス (DirectionalLightCustomShadowRendererFeature の CustomRenderPass) は、影を描いた後に
    /// カメラの行列を camera.projectionMatrix で設定し直すので、URP が TAA のために掛けたジッターが不透明物の描画から外れ、
    /// TAA が輪郭を滑らかにできない。影を描いた直後に、URP のジッター付きの行列を設定し直す。
    /// ジッターが無いフレーム (TAA が動いていない) は何もしない
    /// </summary>
    internal static class TaaJitterRestorer
    {
        private static Harmony _harmony;
        private static bool _disabledAfterFailure;

        /// <summary>
        /// パッチを当てる。2 回目以降は何もしない。対象が見つからない・パッチに失敗したら警告かエラーを出し、
        /// 例外は投げない (TAA は動くが輪郭が滑らかにならない)
        /// </summary>
        public static void Install()
        {
            if (_harmony != null)
            {
                return;
            }

            var harmony = new Harmony(PluginInfo.PluginGuid + ".taajitter");
            try
            {
                var passType = AccessTools.Inner(typeof(DirectionalLightCustomShadowRendererFeature), "CustomRenderPass");
                var method = passType != null ? AccessTools.Method(passType, "RenderShadow") : null;
                if (method == null)
                {
                    MTEUtils.LogWarning("TAA: ゲームの影の描画パスが見つかりません。TAA で輪郭が滑らかにならないことがあります");
                    return;
                }
                harmony.Patch(method, postfix: new HarmonyMethod(typeof(TaaJitterRestorer), nameof(Postfix)));
                _harmony = harmony;
            }
            catch (Exception e)
            {
                // 例外を Initialize へ投げ返す形は採らない。初期化が途中で止まり、エフェクトとウィンドウまで動かなくなる
                harmony.UnpatchSelf();
                MTEUtils.LogError("TAA: ゲームの影の描画パスへのパッチに失敗しました。TAA で輪郭が滑らかにならないことがあります。" + e);
            }
        }

        public static void Uninstall()
        {
            if (_harmony == null)
            {
                return;
            }
            _harmony.UnpatchSelf();
            _harmony = null;
        }

        private static void Postfix(CommandBuffer cmd, ScriptableRenderContext context, ref RenderingData renderingData)
        {
            if (_disabledAfterFailure)
            {
                return;
            }
            try
            {
                var projection = renderingData.cameraData.GetProjectionMatrix();
                if (projection == renderingData.cameraData.camera.projectionMatrix)
                {
                    return;
                }
                cmd.SetViewProjectionMatrices(renderingData.cameraData.GetViewMatrix(), projection);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();
            }
            catch (Exception e)
            {
                // 例外をゲームへ投げ返す形は採らない。ゲームの影の描画が毎フレーム止まる
                _disabledAfterFailure = true;
                MTEUtils.LogError("TAA: ジッター付きの行列を設定し直せませんでした。以後は何もしません。" + e);
            }
        }
    }
}
