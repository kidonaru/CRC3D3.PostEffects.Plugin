using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 画面全体に掛けるアンチエイリアス。旧 Standard Assets の AntialiasingAsPostEffect と同じ公開フィールドを持つ
    /// (シェーダーは imageeffects バンドルの FXAA・NFAA・SSAA・DLAA 系)。選んだ方式のシェーダーが無ければ素通しする
    /// </summary>
    public class AntialiasingAsPostEffect : MonoBehaviour
    {
        public AAMode mode = AAMode.FXAA3Console;

        public bool showGeneratedNormals = false;
        public float offsetScale = 0.2f;
        public float blurRadius = 18f;

        public float edgeThresholdMin = 0.05f;
        public float edgeThreshold = 0.2f;
        public float edgeSharpness = 4f;

        public bool dlaaSharp = false;

        public Shader ssaaShader;
        public Shader dlaaShader;
        public Shader nfaaShader;
        public Shader shaderFXAAPreset2;
        public Shader shaderFXAAPreset3;
        public Shader shaderFXAAII;
        public Shader shaderFXAAIII;

        private Material _material;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
        }

        private Shader ShaderFor(AAMode aaMode)
        {
            switch (aaMode)
            {
                case AAMode.FXAA2: return shaderFXAAII;
                case AAMode.FXAA3Console: return shaderFXAAIII;
                case AAMode.FXAA1PresetA: return shaderFXAAPreset2;
                case AAMode.FXAA1PresetB: return shaderFXAAPreset3;
                case AAMode.NFAA: return nfaaShader;
                case AAMode.SSAA: return ssaaShader;
                case AAMode.DLAA: return dlaaShader;
                default: return null;
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, ShaderFor(mode));
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            switch (mode)
            {
                case AAMode.FXAA3Console:
                    material.SetFloat("_EdgeThresholdMin", edgeThresholdMin);
                    material.SetFloat("_EdgeThreshold", edgeThreshold);
                    material.SetFloat("_EdgeSharpness", edgeSharpness);
                    Graphics.Blit(source, destination, material);
                    break;

                case AAMode.FXAA1PresetA:
                    source.anisoLevel = 4;
                    Graphics.Blit(source, destination, material);
                    source.anisoLevel = 0;
                    break;

                case AAMode.NFAA:
                    material.SetFloat("_OffsetScale", offsetScale);
                    material.SetFloat("_BlurRadius", blurRadius);
                    Graphics.Blit(source, destination, material, showGeneratedNormals ? 1 : 0);
                    break;

                case AAMode.DLAA:
                    var interim = ImageEffectMaterials.GetTemporary(source.width, source.height, source.format);
                    try
                    {
                        Graphics.Blit(source, interim, material, 0);
                        Graphics.Blit(interim, destination, material, dlaaSharp ? 2 : 1);
                    }
                    finally
                    {
                        RenderTexture.ReleaseTemporary(interim);
                    }
                    break;

                default:
                    Graphics.Blit(source, destination, material);
                    break;
            }
        }
    }
}
