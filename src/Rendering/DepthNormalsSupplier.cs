using System;
using System.Collections.Generic;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// URP に無い _CameraDepthNormalsTexture を、_CameraDepthTexture と (頼まれれば) URP の _CameraNormalsTexture から
    /// 旧来と同じ符号化で作ってグローバルに渡す。1 フレームに 1 回だけ作り、両段で共有する
    /// </summary>
    public static class DepthNormalsSupplier
    {
        private const string ShaderAsset = "depthnormalsfromdepth";
        private const string TextureName = "PostEffects_DepthNormals";

        private static readonly int DepthNormalsId = Shader.PropertyToID("_CameraDepthNormalsTexture");
        private static readonly int InvProjectionId = Shader.PropertyToID("_InvProjection");
        private static readonly int CameraNormalsId = Shader.PropertyToID("_CameraNormalsTexture");
        private static readonly int WorldToViewId = Shader.PropertyToID("_WorldToView");
        private static readonly int UseUrpNormalsId = Shader.PropertyToID("_UseUrpNormals");

        private static Material _material;
        private static RenderTexture _texture;
        private static int _suppliedFrame = -1;
        private static Camera _suppliedCamera;
        private static readonly HashSet<string> _reportedFailures = new HashSet<string>();

        /// <summary>最後に作った Time.frameCount (実機確認用)</summary>
        internal static int lastSuppliedFrame = -1;

        /// <summary>
        /// 逆投影に使う GL.GetGPUProjectionMatrix の renderIntoTexture。深度テクスチャの UV と合う値を実機で決めた
        /// </summary>
        internal static bool renderIntoTexture = false;

        /// <summary>
        /// camera の今フレームの深度法線を作り、_CameraDepthNormalsTexture に渡す。
        /// _CameraDepthTexture が用意されていること (Depth を ConfigureInput 済み) が前提。
        /// useUrpNormals なら _CameraNormalsTexture (Normal を ConfigureInput 済み) の法線を使い、それが無いフレームは深度から復元する。
        /// 1 フレームに 1 回だけ作るので、同じフレームの 2 回目以降の useUrpNormals は効かない。
        /// 作れなかったら false を返す (例外は出さず、原因ごとに 1 回だけログを出す)
        /// </summary>
        public static bool Supply(Camera camera, RenderTextureDescriptor colorDesc, bool useUrpNormals)
        {
            try
            {
                if (_texture != null && _suppliedFrame == Time.frameCount && _suppliedCamera == camera &&
                    _texture.width == colorDesc.width && _texture.height == colorDesc.height)
                {
                    return true;
                }
                ReleaseTexture();

                var shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, ShaderAsset);
                if (shader == null || !shader.isSupported)
                {
                    ReportOnce("shader", "深度法線のシェーダーが使えないため、法線を使うエフェクトを飛ばします");
                    return false;
                }
                if (_material == null || _material.shader != shader)
                {
                    ReleaseMaterial();
                    _material = new Material(shader);
                    _material.hideFlags = HideFlags.HideAndDontSave;
                }

                // 色の RT と同じ既定の読み書きは採らない。Linear 色空間では sRGB 変換が入り、BA に分けた深度の精度が崩れる
                _texture = RenderTexture.GetTemporary(
                    Mathf.Max(1, colorDesc.width), Mathf.Max(1, colorDesc.height), 0,
                    RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                _texture.name = TextureName;

                var projection = GL.GetGPUProjectionMatrix(camera.projectionMatrix, renderIntoTexture);
                _material.SetMatrix(InvProjectionId, projection.inverse);
                var urpNormalsReady = useUrpNormals && Shader.GetGlobalTexture(CameraNormalsId) != null;
                _material.SetFloat(UseUrpNormalsId, urpNormalsReady ? 1f : 0f);
                _material.SetMatrix(WorldToViewId, camera.worldToCameraMatrix);
                Graphics.Blit(Texture2D.blackTexture, _texture, _material);
                Shader.SetGlobalTexture(DepthNormalsId, _texture);

                _suppliedFrame = Time.frameCount;
                _suppliedCamera = camera;
                lastSuppliedFrame = _suppliedFrame;
                return true;
            }
            catch (Exception e)
            {
                ReleaseTexture();
                ReportOnce("exception:" + e.GetType().Name, "深度法線を作れませんでした: " + e.Message);
                return false;
            }
        }

        /// <summary>camera の今フレームの深度法線を作れていて、_CameraDepthNormalsTexture に入っているか</summary>
        public static bool IsSupplied(Camera camera)
        {
            return _texture != null && _suppliedFrame == Time.frameCount && _suppliedCamera == camera;
        }

        /// <summary>作った深度法線を返し、グローバルを黒に戻す。何度呼んでもよい</summary>
        public static void Release()
        {
            ReleaseTexture();
        }

        /// <summary>Release に加えてマテリアルも破棄する (プラグインの後始末用)</summary>
        public static void ReleaseAll()
        {
            ReleaseTexture();
            ReleaseMaterial();
        }

        private static void ReleaseTexture()
        {
            if (_texture != null)
            {
                RenderTexture.ReleaseTemporary(_texture);
                _texture = null;
                Shader.SetGlobalTexture(DepthNormalsId, Texture2D.blackTexture);
            }
            _suppliedFrame = -1;
            _suppliedCamera = null;
        }

        private static void ReleaseMaterial()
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
