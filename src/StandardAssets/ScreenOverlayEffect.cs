using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 画面に画像を合成するオーバーレイ。旧 Standard Assets の ScreenOverlay と同じ公開フィールド・列挙型を持つ
    /// (シェーダーは imageeffects バンドルの overlayshader)。texture が null なら素通しする
    /// </summary>
    public class ScreenOverlayEffect : MonoBehaviour
    {
        /// <summary>XML に名前で保存されるので、名前と並びを変えない。値は overlayshader のパス番号</summary>
        public enum OverlayBlendMode
        {
            Additive,
            ScreenBlend,
            Multiply,
            Overlay,
            AlphaBlend,
        }

        // 画像の UV をそのまま使う (回転・反転なし)
        private static readonly Vector4 IdentityUvTransform = new Vector4(1f, 0f, 0f, 1f);

        public OverlayBlendMode blendMode = OverlayBlendMode.Overlay;
        public float intensity = 1f;
        public Texture2D texture;
        public Shader overlayShader;

        private Material _material;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, overlayShader);
            if (material == null || texture == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            material.SetVector("_UV_Transform", IdentityUvTransform);
            material.SetFloat("_Intensity", intensity);
            material.SetTexture("_Overlay", texture);
            Graphics.Blit(source, destination, material, (int)blendMode);
        }
    }
}
