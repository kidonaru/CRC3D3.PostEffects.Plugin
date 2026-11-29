using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 画面を樽型に歪める魚眼レンズ。旧 Standard Assets の Fisheye と同じ公開フィールドを持つ
    /// (シェーダーは imageeffects バンドルの fisheyeshader)
    /// </summary>
    public class Fisheye : MonoBehaviour
    {
        // 歪みの強さを画面サイズに依らない値にするための基準 (512 px あたり 80 px)
        private const float StrengthScale = 80f / 512f;

        public float strengthX = 0.05f;
        public float strengthY = 0.05f;

        public Shader fishEyeShader;

        private Material _material;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, fishEyeShader);
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var aspect = source.width / (float)source.height;
            var x = strengthX * aspect * StrengthScale;
            var y = strengthY * StrengthScale;
            material.SetVector("intensity", new Vector4(x, y, x, y));
            Graphics.Blit(source, destination, material);
        }
    }
}
