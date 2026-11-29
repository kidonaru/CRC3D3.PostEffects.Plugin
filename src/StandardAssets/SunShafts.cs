using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 光源から放射状に伸びる光芒。旧 Standard Assets の SunShafts と同じ公開フィールドを持つ
    /// (シェーダーは imageeffects バンドルの sunshaftsshader = Hidden/SunShaftsComposite と simpleclearshader)
    /// </summary>
    public class SunShafts : MonoBehaviour, IDepthInputConsumer
    {
        // シェーダーのパス
        private const int ScreenBlendPass = 0;
        private const int RadialBlurPass = 1;
        private const int DepthMaskPass = 2;
        private const int ColorMaskPass = 3;
        private const int AddBlendPass = 4;

        // 放射状ぼかしの 1 段の長さの基準 (旧 Standard Assets と同じ 768 px 基準)
        private const float BlurBaseSize = 768f;

        public SunShaftsResolution resolution = SunShaftsResolution.Normal;
        public ShaftsScreenBlendMode screenBlendMode = ShaftsScreenBlendMode.Screen;
        public Transform sunTransform;
        public int radialBlurIterations = 2;
        public Color sunColor = Color.white;
        public float sunShaftBlurRadius = 2.5f;
        public float sunShaftIntensity = 1.15f;
        /// <summary>光源とみなす明るさの敷居を下げる量 (0〜1)。大きいほど暗い空も光芒の元になる</summary>
        public float useSkyBoxAlpha = 0.75f;
        public float maxRadius = 0.75f;
        /// <summary>true なら深度で空 (遠端) だけを光芒の元にする。false なら画面の色が空の色に近い画素を元にする</summary>
        public bool useDepthTexture = true;

        public Shader sunShaftsShader;
        public Shader simpleClearShader;

        private Material _material;
        private Material _clearMaterial;
        private Camera _camera;

        private Camera targetCamera
        {
            get
            {
                if (_camera == null)
                {
                    _camera = GetComponent<Camera>();
                }
                return _camera;
            }
        }

        /// <summary>
        /// 常に深度を読む。CRC のカメラの色はアルファを持たないので、空かどうかの判断に色のアルファを使えない
        /// </summary>
        public DepthInput depthInput => DepthInput.Depth;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
            ImageEffectMaterials.Release(ref _clearMaterial);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, sunShaftsShader);
            var clearMaterial = ImageEffectMaterials.Ensure(ref _clearMaterial, simpleClearShader);
            var camera = targetCamera;
            if (material == null || clearMaterial == null || camera == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var divider = resolution == SunShaftsResolution.High ? 1 : resolution == SunShaftsResolution.Normal ? 2 : 4;
            var sun = sunTransform != null ? camera.WorldToViewportPoint(sunTransform.position) : new Vector3(0.5f, 0.5f, 0f);
            var width = source.width / divider;
            var height = source.height / divider;
            var threshold = 1f - Mathf.Clamp01(useSkyBoxAlpha);

            RenderTexture shafts = null;
            RenderTexture work = null;
            RenderTexture skybox = null;
            try
            {
                shafts = ImageEffectMaterials.GetTemporary(width, height, RenderTextureFormat.Default);
                material.SetVector("_BlurRadius4", new Vector4(1f, 1f, 0f, 0f) * sunShaftBlurRadius);
                material.SetVector("_SunPosition", new Vector4(sun.x, sun.y, sun.z, maxRadius));
                material.SetVector("_SunThreshold", new Vector4(threshold, threshold, threshold, threshold));
                if (useDepthTexture)
                {
                    Graphics.Blit(source, shafts, material, DepthMaskPass);
                }
                else
                {
                    skybox = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
                    RenderTexture.active = skybox;
                    GL.ClearWithSkybox(false, camera);
                    material.SetTexture("_Skybox", skybox);
                    Graphics.Blit(source, shafts, material, ColorMaskPass);
                }
                DrawBorder(shafts, clearMaterial);

                // 段数の上限を外すことは採らない。XML の値でぼかしの回数が際限なく増える
                var iterations = Mathf.Clamp(radialBlurIterations, 1, 4);
                var offset = sunShaftBlurRadius / BlurBaseSize;
                material.SetVector("_BlurRadius4", new Vector4(offset, offset, 0f, 0f));
                for (var i = 0; i < iterations; i++)
                {
                    work = ImageEffectMaterials.GetTemporary(width, height, RenderTextureFormat.Default);
                    Graphics.Blit(shafts, work, material, RadialBlurPass);
                    RenderTexture.ReleaseTemporary(shafts);
                    shafts = null;
                    offset = sunShaftBlurRadius * ((i * 2f + 1f) * 6f) / BlurBaseSize;
                    material.SetVector("_BlurRadius4", new Vector4(offset, offset, 0f, 0f));

                    shafts = ImageEffectMaterials.GetTemporary(width, height, RenderTextureFormat.Default);
                    Graphics.Blit(work, shafts, material, RadialBlurPass);
                    RenderTexture.ReleaseTemporary(work);
                    work = null;
                    offset = sunShaftBlurRadius * ((i * 2f + 2f) * 6f) / BlurBaseSize;
                    material.SetVector("_BlurRadius4", new Vector4(offset, offset, 0f, 0f));
                }

                // 光源がカメラの後ろにあるときに光芒を出すことは採らない。画面の反対側へ逆向きに投影される
                material.SetVector("_SunColor", sun.z >= 0f ? (Vector4)sunColor * sunShaftIntensity : Vector4.zero);
                material.SetTexture("_ColorBuffer", shafts);
                Graphics.Blit(source, destination, material,
                    screenBlendMode == ShaftsScreenBlendMode.Screen ? ScreenBlendPass : AddBlendPass);
            }
            finally
            {
                material.SetTexture("_ColorBuffer", null);
                material.SetTexture("_Skybox", null);
                if (shafts != null)
                {
                    RenderTexture.ReleaseTemporary(shafts);
                }
                if (work != null)
                {
                    RenderTexture.ReleaseTemporary(work);
                }
                if (skybox != null)
                {
                    RenderTexture.ReleaseTemporary(skybox);
                }
            }
        }

        // 縁の 1 画素を黒く塗る。放射状ぼかしが画面端の色を引き延ばすのを防ぐ
        private static void DrawBorder(RenderTexture target, Material clearMaterial)
        {
            RenderTexture.active = target;
            GL.PushMatrix();
            GL.LoadOrtho();
            var x1 = 1f / target.width;
            var y1 = 1f / target.height;
            for (var pass = 0; pass < clearMaterial.passCount; pass++)
            {
                clearMaterial.SetPass(pass);
                GL.Begin(GL.QUADS);
                DrawRect(0f, 0f, x1, 1f);
                DrawRect(1f - x1, 0f, 1f, 1f);
                DrawRect(0f, 0f, 1f, y1);
                DrawRect(0f, 1f - y1, 1f, 1f);
                GL.End();
            }
            GL.PopMatrix();
        }

        private static void DrawRect(float x0, float y0, float x1, float y1)
        {
            GL.TexCoord2(0f, 0f);
            GL.Vertex3(x0, y0, 0.1f);
            GL.TexCoord2(1f, 0f);
            GL.Vertex3(x1, y0, 0.1f);
            GL.TexCoord2(1f, 1f);
            GL.Vertex3(x1, y1, 0.1f);
            GL.TexCoord2(0f, 1f);
            GL.Vertex3(x0, y1, 0.1f);
        }
    }
}
