using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 輝度をランプテクスチャで引き直すグレースケール。旧 Standard Assets の GrayscaleEffect と同じ公開フィールドを持つ
    /// (シェーダーは imageeffects バンドルの grayscaleeffect_shader)
    /// </summary>
    public class GrayscaleEffect : MonoBehaviour
    {
        public Shader shader;

        /// <summary>輝度 → 出力色のランプ。null なら黒→白の直線ランプを使う</summary>
        public Texture textureRamp;

        public float rampOffset;

        private Material _material;
        private static Texture2D _linearRamp;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
        }

        // シェーダー既定の "grayscaleRamp" は実行時に解決されず灰色一色になるので採らない
        private static Texture2D GetLinearRamp()
        {
            if (_linearRamp != null)
            {
                return _linearRamp;
            }

            const int width = 256;
            _linearRamp = new Texture2D(width, 1, TextureFormat.RGBA32, false, true);
            _linearRamp.hideFlags = HideFlags.DontSave;
            _linearRamp.wrapMode = TextureWrapMode.Clamp;
            for (var x = 0; x < width; x++)
            {
                var v = x / (float)(width - 1);
                _linearRamp.SetPixel(x, 0, new Color(v, v, v, 1f));
            }
            _linearRamp.Apply();
            return _linearRamp;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, shader);
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            material.SetTexture("_RampTex", textureRamp != null ? textureRamp : GetLinearRamp());
            material.SetFloat("_RampOffset", rampOffset);
            Graphics.Blit(source, destination, material);
        }
    }
}
