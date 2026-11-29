using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// セピア調エフェクト (シェーダーは imageeffects バンドル)
    /// </summary>
    public class SepiaToneEffect : CharacterMaskableEffect
    {
        public Shader shader;
        private Material _material;

        private void OnDisable()
        {
            if (_material != null)
            {
                DestroyImmediate(_material);
                _material = null;
            }
        }

        protected override void RenderEffect(RenderTexture source, RenderTexture destination)
        {
            if (shader == null || !shader.isSupported)
            {
                Graphics.Blit(source, destination);
                return;
            }

            if (_material == null)
            {
                _material = new Material(shader);
                _material.hideFlags = HideFlags.DontSave;
            }

            Graphics.Blit(source, destination, _material);
        }
    }
}
