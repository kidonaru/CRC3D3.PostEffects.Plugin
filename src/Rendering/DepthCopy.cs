using System;
using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// カメラの深度テクスチャを自前の RT の深度バッファへ写す。写した深度で深度テストして、
    /// 本体の内側や壁越しの物を描かないために使う
    /// </summary>
    public static class DepthCopy
    {
        private const string ShaderAsset = "copydepthurp";

        private static Material _material;
        private static readonly HashSet<string> _reportedFailures = new HashSet<string>();

        /// <summary>
        /// _CameraDepthTexture を depthTarget の深度バッファへ写す (色は変えない)。
        /// depthTarget は深度バッファ付きで、深度を Depth で申告済みのパスの中から呼ぶこと。
        /// シェーダーが無い・例外のときは false を返し、原因ごとに 1 回だけログを出す
        /// </summary>
        public static bool Blit(RenderTexture depthTarget)
        {
            if (depthTarget == null || depthTarget.depth == 0)
            {
                ReportOnce("target", "深度の写し先に深度バッファがありません");
                return false;
            }

            var previousActive = RenderTexture.active;
            try
            {
                if (_material == null)
                {
                    var shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, ShaderAsset);
                    if (shader == null || !shader.isSupported)
                    {
                        ReportOnce("shader", "深度を写すシェーダーが使えないため、深度で隠す描画を飛ばします");
                        return false;
                    }
                    _material = new Material(shader);
                    _material.hideFlags = HideFlags.HideAndDontSave;
                }

                Graphics.Blit(Texture2D.blackTexture, depthTarget, _material);
                return true;
            }
            catch (Exception e)
            {
                ReportOnce("exception:" + e.GetType().Name, "深度を写せませんでした: " + e.Message);
                return false;
            }
            finally
            {
                RenderTexture.active = previousActive;
            }
        }

        /// <summary>マテリアルを破棄する (プラグインの後始末用)</summary>
        public static void Release()
        {
            if (_material != null)
            {
                UnityEngine.Object.DestroyImmediate(_material);
                _material = null;
            }
        }

        private static void ReportOnce(string kind, string message)
        {
            if (_reportedFailures.Add(kind))
            {
                MTEUtils.LogError(message);
            }
        }
    }
}
