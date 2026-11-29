using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 深度の段差 (物の重なりの縁) を暗くする折り目の強調。旧 Standard Assets の Crease と同じ公開フィールドを持つ
    /// (シェーダーは imageeffects バンドルの separableblurshader・depthfetchshader・creaseapplyshader)
    /// </summary>
    public class Crease : MonoBehaviour, IDepthInputConsumer
    {
        // ぼかしの 1 段の長さの基準 (旧 Standard Assets と同じ 512 px 基準)
        private const float BlurBaseSize = 512f;
        private const int MaxSoftness = 8;

        public float intensity = 0.5f;
        public int softness = 1;
        public float spread = 1f;

        public Shader blurShader;
        public Shader depthFetchShader;
        public Shader creaseApplyShader;

        private Material _blurMaterial;
        private Material _depthFetchMaterial;
        private Material _creaseApplyMaterial;

        /// <summary>深度だけを読む (カメラの depthTextureMode は描画ホストが ConfigureInput で代わりに頼む)</summary>
        public DepthInput depthInput => DepthInput.Depth;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _blurMaterial);
            ImageEffectMaterials.Release(ref _depthFetchMaterial);
            ImageEffectMaterials.Release(ref _creaseApplyMaterial);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var blurMaterial = ImageEffectMaterials.Ensure(ref _blurMaterial, blurShader);
            var depthFetchMaterial = ImageEffectMaterials.Ensure(ref _depthFetchMaterial, depthFetchShader);
            var applyMaterial = ImageEffectMaterials.Ensure(ref _creaseApplyMaterial, creaseApplyShader);
            if (blurMaterial == null || depthFetchMaterial == null || applyMaterial == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var width = source.width;
            var height = source.height;
            var aspect = (float)width / height;
            var step = spread / BlurBaseSize;

            RenderTexture highResDepth = null;
            RenderTexture lowResDepth = null;
            RenderTexture work = null;
            try
            {
                highResDepth = ImageEffectMaterials.GetTemporary(width, height, RenderTextureFormat.Default);
                lowResDepth = ImageEffectMaterials.GetTemporary(width / 2, height / 2, RenderTextureFormat.Default);
                Graphics.Blit(source, highResDepth, depthFetchMaterial);
                Graphics.Blit(highResDepth, lowResDepth);

                // 回数の上限を外すことは採らない。XML の値でぼかしの回数が際限なく増える
                var iterations = Mathf.Clamp(softness, 0, MaxSoftness);
                for (var i = 0; i < iterations; i++)
                {
                    work = ImageEffectMaterials.GetTemporary(width / 2, height / 2, RenderTextureFormat.Default);
                    blurMaterial.SetVector("offsets", new Vector4(0f, step, 0f, 0f));
                    Graphics.Blit(lowResDepth, work, blurMaterial);
                    RenderTexture.ReleaseTemporary(lowResDepth);
                    lowResDepth = work;
                    work = null;

                    work = ImageEffectMaterials.GetTemporary(width / 2, height / 2, RenderTextureFormat.Default);
                    blurMaterial.SetVector("offsets", new Vector4(step / aspect, 0f, 0f, 0f));
                    Graphics.Blit(lowResDepth, work, blurMaterial);
                    RenderTexture.ReleaseTemporary(lowResDepth);
                    lowResDepth = work;
                    work = null;
                }

                applyMaterial.SetTexture("_HrDepthTex", highResDepth);
                applyMaterial.SetTexture("_LrDepthTex", lowResDepth);
                applyMaterial.SetFloat("intensity", intensity);
                Graphics.Blit(source, destination, applyMaterial);
            }
            finally
            {
                applyMaterial.SetTexture("_HrDepthTex", null);
                applyMaterial.SetTexture("_LrDepthTex", null);
                if (highResDepth != null)
                {
                    RenderTexture.ReleaseTemporary(highResDepth);
                }
                if (lowResDepth != null)
                {
                    RenderTexture.ReleaseTemporary(lowResDepth);
                }
                if (work != null)
                {
                    RenderTexture.ReleaseTemporary(work);
                }
            }
        }
    }
}
