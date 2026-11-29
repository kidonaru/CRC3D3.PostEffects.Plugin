using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 縮小してぼかした画像との差を強めて局所コントラストを上げる。旧 Standard Assets の ContrastEnhance と同じ公開フィールドを持つ
    /// (シェーダーは imageeffects バンドルの separableblurshader と contrastcompositeshader)
    /// </summary>
    public class ContrastEnhance : MonoBehaviour
    {
        public float intensity = 0.5f;
        public float threshhold = 0f;
        public float blurSpread = 1f;

        public Shader separableBlurShader;
        public Shader contrastCompositeShader;

        private Material _blurMaterial;
        private Material _compositeMaterial;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _blurMaterial);
            ImageEffectMaterials.Release(ref _compositeMaterial);
        }

        private static void ReleaseIfAllocated(RenderTexture rt)
        {
            if (rt != null)
            {
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var blur = ImageEffectMaterials.Ensure(ref _blurMaterial, separableBlurShader);
            var composite = ImageEffectMaterials.Ensure(ref _compositeMaterial, contrastCompositeShader);
            if (blur == null || composite == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var format = source.format;
            RenderTexture half = null;
            RenderTexture quarterA = null;
            RenderTexture quarterB = null;
            try
            {
                half = ImageEffectMaterials.GetTemporary(source.width / 2, source.height / 2, format);
                quarterA = ImageEffectMaterials.GetTemporary(source.width / 4, source.height / 4, format);
                quarterB = ImageEffectMaterials.GetTemporary(quarterA.width, quarterA.height, format);
                Graphics.Blit(source, half);
                Graphics.Blit(half, quarterA);

                blur.SetVector("offsets", new Vector4(0f, blurSpread / quarterA.height, 0f, 0f));
                Graphics.Blit(quarterA, quarterB, blur);
                blur.SetVector("offsets", new Vector4(blurSpread / quarterA.width, 0f, 0f, 0f));
                Graphics.Blit(quarterB, quarterA, blur);

                composite.SetTexture("_MainTexBlurred", quarterA);
                composite.SetFloat("intensity", intensity);
                composite.SetFloat("threshold", threshhold);
                Graphics.Blit(source, destination, composite);
            }
            finally
            {
                ReleaseIfAllocated(half);
                ReleaseIfAllocated(quarterA);
                ReleaseIfAllocated(quarterB);
            }
        }
    }
}
