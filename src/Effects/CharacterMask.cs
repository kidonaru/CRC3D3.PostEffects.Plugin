using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// メインカメラのキャラ除外マスクをフレーム単位で共有する。
    /// 要求が途絶えて 2 フレームたつと共有リソースを解放する
    /// </summary>
    public static class CharacterMask
    {
        private const string WhiteShaderAsset = "charmaskwhiteurp";

        private static readonly CharacterMaskRequest _request = new CharacterMaskRequest();

        private static RenderTexture _maskRT;
        private static Material _whiteMaterial;
        private static Material _compositeMaterial;
        private static Shader _whiteShader;
        private static bool _whiteShaderLookedUp;
        private static int _renderedFrame = -1;
        private static int _renderedCameraId;

        // CRC ではメイド・男性・プレイヤーとも Charactor (6) に置かれる。Face (10) は COM3D2 の顔の移動先として残す
        internal static readonly int characterLayerMask = ToLayerMask("Charactor", 6) | ToLayerMask("Face", 10);

        /// <summary>
        /// ゲームが Maid と NpcController の全レンダラーに立てる renderingLayerMask の bit (RenderingLayerMask.OcclusionCutExclude)。
        /// フィールドのモブは BackGround レイヤーにいて characterLayerMask では拾えないため、この bit で見分ける
        /// </summary>
        internal const uint characterRenderingLayer = 8u;

        private static int ToLayerMask(string layerName, int fallbackLayer)
        {
            var layer = LayerMask.NameToLayer(layerName);
            return 1 << (layer >= 0 ? layer : fallbackLayer);
        }

        /// <summary>
        /// キャラ除外マスクを描けるか。マスク用のシェーダーが読めて、この GPU で使え、
        /// 深度テクスチャで遮蔽を見るパス (パス 1) を持つときだけ true。毎フレーム呼んでも割り当てない
        /// </summary>
        public static bool isAvailable
        {
            get
            {
                // 呼ぶたびに EffectShaders.GetShader で引く形は採らない。キャッシュのキーの文字列が呼ぶたびに割り当てられる。
                // 見つからなかったときに引き直す形も採らない。EffectShaders は失敗も覚えて同じ結果を返すので、割り当てだけが増える
                if (!_whiteShaderLookedUp)
                {
                    _whiteShader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, WhiteShaderAsset);
                    _whiteShaderLookedUp = true;
                }
                // パス 1 の無い古いバンドルをパス 0 で代用する形は採らない。隠れたキャラの形のまま GI やレターボックスに穴が開く
                return _whiteShader != null && _whiteShader.isSupported && _whiteShader.passCount >= 2;
            }
        }

        // マスクのような単チャンネル RT に使うフォーマット (AO の遮蔽 RT とも共用)
        public static RenderTextureFormat preferredR8Format =>
            SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
                ? RenderTextureFormat.R8
                : RenderTextureFormat.Default;

        // 2 チャンネルマスク RT (頭部マスクの R=顔 / G=髪 塗り分け) に使うフォーマット
        public static RenderTextureFormat preferredRGFormat =>
            SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RG16)
                ? RenderTextureFormat.RG16
                : RenderTextureFormat.Default;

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
        /// targetCamera のこのフレームにマスクが要ることを登録する (描くのは描画ホストが積む CharacterMaskPass)。
        /// メインカメラ以外の要求は無視する。各エフェクトの OnPreCull から呼ぶこと
        /// </summary>
        public static void Render(Camera targetCamera, bool includeOccluders = false)
        {
            if (targetCamera == null || targetCamera != MainCameraOrNull() || !isAvailable)
            {
                return;
            }
            _request.Request(targetCamera.GetInstanceID(), Time.frameCount, includeOccluders);
        }

        internal static bool IsRequested(Camera camera)
        {
            return camera != null && _request.IsRequested(camera.GetInstanceID(), Time.frameCount);
        }

        internal static bool IncludeOccluders(Camera camera)
        {
            return camera != null && _request.IncludeOccluders(camera.GetInstanceID(), Time.frameCount);
        }

        /// <summary>
        /// width x height のマスク RT と上書きマテリアルを用意して返す。大きさが変わったら作り直す。
        /// シェーダーが使えなければ false (CharacterMaskPass は何も描かない)
        /// </summary>
        internal static bool EnsureResources(int width, int height,
            out RenderTexture target, out Material white)
        {
            target = null;
            white = null;
            if (!EnsureMaterial(ref _whiteMaterial, WhiteShaderAsset))
            {
                return false;
            }

            width = Mathf.Max(1, width);
            height = Mathf.Max(1, height);
            if (_maskRT == null || _maskRT.width != width || _maskRT.height != height)
            {
                ReleaseTexture();
                // 深度なしの RT は採らない。重なったキャラの画素を奥の分まで全部塗ることになる
                // Linear 以外は採らない。利用側 RT と色空間が揃わなくなる
                _maskRT = new RenderTexture(width, height, 24, preferredR8Format, RenderTextureReadWrite.Linear);
                _maskRT.name = "PostEffectsCharMask";
                _maskRT.hideFlags = HideFlags.DontSave;
            }

            target = _maskRT;
            white = _whiteMaterial;
            return true;
        }

        /// <summary>CharacterMaskPass が camera の今フレームのマスクを描き終えたことを記録する</summary>
        internal static void MarkRendered(Camera camera)
        {
            _renderedFrame = Time.frameCount;
            _renderedCameraId = camera.GetInstanceID();
        }

        private static bool EnsureMaterial(ref Material material, string asset)
        {
            if (material != null)
            {
                return true;
            }
            var shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, asset);
            if (shader == null || !shader.isSupported)
            {
                return false;
            }
            material = new Material(shader);
            material.hideFlags = HideFlags.HideAndDontSave;
            return true;
        }

        private static Camera MainCameraOrNull()
        {
            var mainCamera = GameMain.MainCamera;
            return mainCamera != null ? mainCamera.camera : null;
        }

        /// <summary>
        /// エフェクト適用結果 (effected) と元画像 (original) をマスクで合成して destination へ出力する。
        /// spread はマスク境界の膨張幅 (px)。ブラー系でキャラ輪郭に背景ボケが回り込むのを防ぐ。
        /// マスクや合成シェーダーが無いときは false を返す (呼び出し側で素通しすること)
        /// </summary>
        public static bool Composite(RenderTexture effected, RenderTexture original,
            RenderTexture destination, float spread = 0f)
        {
            var mask = texture;
            if (mask == null)
            {
                return false;
            }

            if (_compositeMaterial == null)
            {
                var shader = EffectShaders.GetShader(EffectShaders.PostEffects, "CharMaskComposite");
                if (shader == null)
                {
                    return false;
                }
                _compositeMaterial = new Material(shader);
                _compositeMaterial.hideFlags = HideFlags.DontSave;
            }

            _compositeMaterial.SetTexture("_SrcTex", original);
            _compositeMaterial.SetTexture("_MaskTex", mask);
            _compositeMaterial.SetFloat("_Spread", spread);
            Graphics.Blit(effected, destination, _compositeMaterial, spread > 0f ? 1 : 0);
            _compositeMaterial.SetTexture("_SrcTex", null);
            _compositeMaterial.SetTexture("_MaskTex", null);
            return true;
        }

        /// <summary>最後の要求から 2 フレームたったら共有リソースを返す。毎フレーム呼ぶこと</summary>
        public static void Tick()
        {
            if ((_maskRT != null || _whiteMaterial != null || _compositeMaterial != null) &&
                _request.ShouldRelease(Time.frameCount))
            {
                Release();
            }
        }

        public static void Release()
        {
            DestroyMaterial(ref _compositeMaterial);
            DestroyMaterial(ref _whiteMaterial);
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

        private static void DestroyMaterial(ref Material material)
        {
            if (material != null)
            {
                Object.DestroyImmediate(material);
                material = null;
            }
        }
    }

    /// <summary>
    /// キャラ除外に対応した画面エフェクトの基底クラス。
    /// excludeCharacters が有効なとき、エフェクト適用結果と元画像をキャラマスクで合成する
    /// </summary>
    public abstract class CharacterMaskableEffect : MonoBehaviour
    {
        // キャラ (Charactor / Face レイヤー) にエフェクトを適用しない
        public bool excludeCharacters = false;

        // マスク境界の膨張幅 (px)。ブラー系エフェクトはキャラ輪郭への背景ボケ回り込み対策で正値にする
        protected virtual float maskSpread => 0f;

        // 背景に隠れたキャラ部分を除外対象から外す。不透明に覆うエフェクトで穴が開くのを防ぐ
        protected virtual bool maskIncludeOccluders => false;

        // エフェクト本体の描画を実装する
        protected abstract void RenderEffect(RenderTexture source, RenderTexture destination);

        private void OnPreCull()
        {
            if (excludeCharacters)
            {
                CharacterMask.Render(GetComponent<Camera>(), maskIncludeOccluders);
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (!excludeCharacters || !CharacterMask.isAvailable)
            {
                RenderEffect(source, destination);
                return;
            }

            var effected = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
            try
            {
                RenderEffect(source, effected);
                if (!CharacterMask.Composite(effected, source, destination, maskSpread))
                {
                    // マスク未描画 (シェーダー欠落等) 時はエフェクトをそのまま出す
                    Graphics.Blit(effected, destination);
                }
            }
            finally
            {
                RenderTexture.ReleaseTemporary(effected);
            }
        }
    }
}
