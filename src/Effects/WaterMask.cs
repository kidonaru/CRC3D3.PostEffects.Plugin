using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// メインカメラの水マスク (最前面に見えている水の画素を白にした RT) をフレーム単位で共有する。
    /// 要求のある間は水の材質のキューを WaterMaterialRule.TagQueue へ移し、要求が途絶えて 2 フレームたつと戻して資源を返す
    /// </summary>
    public static class WaterMask
    {
        private const string ShaderAsset = "watermaskurp";
        private const float ScanInterval = 2f;

        private static readonly CharacterMaskRequest _request = new CharacterMaskRequest();
        private static readonly WaterQueueTagger<Material> _tagger = new WaterQueueTagger<Material>(
            m => m.name, m => m.renderQueue, (m, q) => m.renderQueue = q, m => m != null);

        private static RenderTexture _maskRT;
        private static int _renderedFrame = -1;
        private static int _renderedCameraId;
        private static float _lastScanTime = float.NegativeInfinity;

        /// <summary>マスクのシェーダーが読めて、この GPU で使えるときだけ true</summary>
        public static bool isAvailable
        {
            get
            {
                var shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, ShaderAsset);
                return shader != null && shader.isSupported;
            }
        }

        /// <summary>このフレームにメインカメラで描いたマスク。まだ描いていなければ null</summary>
        public static RenderTexture texture
        {
            get
            {
                var camera = MainCameraOrNull();
                return _maskRT != null && camera != null &&
                    _renderedFrame == Time.frameCount && _renderedCameraId == camera.GetInstanceID()
                    ? _maskRT : null;
            }
        }

        /// <summary>
        /// targetCamera のこのフレームに水マスクが要ることを登録し、間隔が空いていれば水の材質を走査して印を付ける。
        /// メインカメラ以外の要求は無視する。各エフェクトの OnPreCull から呼ぶこと
        /// </summary>
        public static void Request(Camera targetCamera)
        {
            if (targetCamera == null || targetCamera != MainCameraOrNull() || !isAvailable)
            {
                return;
            }
            _request.Request(targetCamera.GetInstanceID(), Time.frameCount, false);

            var now = Time.realtimeSinceStartup;
            if (now - _lastScanTime >= ScanInterval)
            {
                _lastScanTime = now;
                _tagger.Tag(Resources.FindObjectsOfTypeAll<Material>());
            }
        }

        internal static bool IsRequested(Camera camera)
        {
            return camera != null && _request.IsRequested(camera.GetInstanceID(), Time.frameCount);
        }

        /// <summary>
        /// width x height のマスク RT と描画用シェーダーを用意して返す。大きさが変わったら作り直す。
        /// シェーダーが使えなければ false (WaterMaskPass は何も描かない)
        /// </summary>
        internal static bool EnsureResources(int width, int height, out RenderTexture target, out Shader shader)
        {
            target = null;
            shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, ShaderAsset);
            if (shader == null || !shader.isSupported)
            {
                return false;
            }

            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            if (_maskRT == null || _maskRT.width != width || _maskRT.height != height)
            {
                ReleaseTexture();
                _maskRT = new RenderTexture(width, height, 0, CharacterMask.preferredR8Format, RenderTextureReadWrite.Linear);
                _maskRT.name = "PostEffectsWaterMask";
                _maskRT.hideFlags = HideFlags.DontSave;
            }
            target = _maskRT;
            return true;
        }

        /// <summary>WaterMaskPass が camera の今フレームのマスクを描き終えたことを記録する</summary>
        internal static void MarkRendered(Camera camera)
        {
            _renderedFrame = Time.frameCount;
            _renderedCameraId = camera.GetInstanceID();
        }

        /// <summary>
        /// 最後の要求から 2 フレームたったら材質のキューを戻して資源を返す。毎フレーム呼ぶこと。
        /// LateUpdate が止まる設定でも走るよう、カメラの描画開始時から呼ぶ
        /// </summary>
        public static void Tick()
        {
            if ((_maskRT != null || _tagger.count > 0) && _request.ShouldRelease(Time.frameCount))
            {
                Release();
            }
        }

        /// <summary>材質のキューを元に戻し、マスク RT を破棄する。次の要求では即座に走査し直す</summary>
        public static void Release()
        {
            _tagger.RestoreAll();
            _lastScanTime = float.NegativeInfinity;
            ReleaseTexture();
        }

        private static void ReleaseTexture()
        {
            if (_maskRT != null)
            {
                _maskRT.Release();
                Object.DestroyImmediate(_maskRT);
                _maskRT = null;
            }
            _renderedFrame = -1;
        }

        private static Camera MainCameraOrNull()
        {
            var mainCamera = GameMain.MainCamera;
            return mainCamera != null ? mainCamera.camera : null;
        }
    }
}
