using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// ポスト処理後の段の最後で、各チャンネルに ±1/255 の三角分布のノイズを足し、8bit へ書き出すときの階調の段差を見えなくする。
    /// シェーダーは crcposteffects バンドルの DitherUrp。読めないか動かない環境では素通しで写す
    /// </summary>
    public class DitherEffect : MonoBehaviour, IFinalEffect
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

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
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

            Graphics.Blit(source, destination, _material, 0);
        }
    }
}
