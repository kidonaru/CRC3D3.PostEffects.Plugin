using System.Xml.Serialization;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 環境遮蔽 (SSAO) (Kino/Obscurance)。2.5 のゲームアセンブリに型が存在しないため、
    /// SceneCapture 同梱実装を自己完結な形で移植したもの (シェーダーは kino バンドル)。
    /// 移植元の ambientOnly (G-Buffer 合成) は移植元でも機能しておらず、未移植
    /// </summary>
    public partial class ObscuranceEffect : MonoBehaviour, IDepthInputConsumer
    {
        public Shader shader;

        public float intensity = 0.5f;
        public Color tint = Color.gray;
        public float radius = 0.1f;
        public SampleCount sampleCount = SampleCount.Medium;
        // sampleCount が Variable のときだけ使うサンプル数
        public int variableSampleCount = 24;
        public bool downsampling = false;
        public OcclusionSource occlusionSource = OcclusionSource.DepthTexture;
        // 遮蔽を単色ではなく 2 色のグラデーションで塗る
        public bool colorMode = true;
        public Color subTint = Color.gray;
        public Color subTint2 = Color.gray;
        public float blend = 0f;
        // キャラ (Charactor / Face レイヤー) に AO を適用しない。
        // キャラマスクをサブカメラで描き、ぼかし後の遮蔽 RT から消し込む方式のため、
        // キャラが背景へ AO を落とす挙動は維持される (docs/scenecapture-ui-diff.md §5.1)
        public bool excludeCharacters = true;
        /// <summary>深度を書く不透明の水 (噴水の水しぶきなど) を AO の適用対象から除く</summary>
        public bool excludeWater = true;

        public Method method = Method.Cortao;
        public CortaoQuality cortaoQuality = CortaoQuality.Medium;
        public float cortaoIntensity = CortaoParameters.DefaultIntensity;
        public float cortaoRadius = CortaoParameters.DefaultRadius;
        public float cortaoScreenRadius = CortaoParameters.DefaultScreenRadius;
        public float cortaoSlopeCompensation = CortaoParameters.DefaultSlopeCompensation;
        public float cortaoBackfaceBoost = CortaoParameters.DefaultBackfaceBoost;

        private Material _material;
        private CortaoRenderer _cortao;
        private Material _maskEraseMaterial;

        private Camera targetCamera => GetComponent<Camera>();

        // 単チャンネル (R8) は採らない。遮蔽を作るパスは R に遮蔽量・GBA に法線を詰めて返し、横ぼかしは隣の画素の法線をそこから読む。
        // 法線が捨てられると隣の画素をすべて別の面と見なして重みが 0 になり、何もぼかさずにノイズが縞として残る
        private const RenderTextureFormat OcclusionTextureFormat = RenderTextureFormat.ARGB32;

        // G-Buffer はディファードレンダリング時しか使えないので、その場合は深度＋法線へ落とす
        private OcclusionSource effectiveOcclusionSource =>
            occlusionSource == OcclusionSource.GBuffer &&
            targetCamera.actualRenderingPath != RenderingPath.DeferredShading
                ? OcclusionSource.DepthNormalsTexture
                : occlusionSource;

        private int effectiveSampleCount
        {
            get
            {
                switch (sampleCount)
                {
                    case SampleCount.Lowest: return 3;
                    case SampleCount.Low: return 6;
                    case SampleCount.Medium: return 12;
                    case SampleCount.High: return 20;
                    default: return Mathf.Clamp(variableSampleCount, 1, 256);
                }
            }
        }

        /// <summary>
        /// どの遮蔽の元でも深度法線を読む (参照元も DepthTexture のときに深度と深度法線の両方を立てていた)。
        /// CRC は Forward なので GBuffer も深度法線へ落ちる
        /// </summary>
        public DepthInput depthInput => DepthInput.DepthNormals;

        private void OnDisable()
        {
            if (_cortao != null)
            {
                _cortao.Dispose();
                _cortao = null;
            }
            if (_material != null)
            {
                DestroyImmediate(_material);
                _material = null;
            }
            if (_maskEraseMaterial != null)
            {
                DestroyImmediate(_maskEraseMaterial);
                _maskEraseMaterial = null;
            }
        }

        // マスクは CharacterMask (共有プロバイダ) が描く。
        // OnRenderImage の最中に Camera.Render を呼ぶのは非サポートのためここで要求する
        private void OnPreCull()
        {
            if (excludeCharacters)
            {
                CharacterMask.Render(targetCamera);
            }
            if (excludeWater)
            {
                WaterMask.Request(targetCamera);
            }
        }

        // マスクの立っている画素の遮蔽量を 0 にした RT を返す。失敗時は入力をそのまま返す
        private RenderTexture ApplyMask(RenderTexture occlusionRT, RenderTexture maskRT)
        {
            if (maskRT == null)
            {
                return occlusionRT;
            }

            if (_maskEraseMaterial == null)
            {
                var eraseShader = EffectShaders.GetShader(EffectShaders.PostEffects, "ObscuranceMask");
                if (eraseShader == null)
                {
                    return occlusionRT;
                }
                _maskEraseMaterial = new Material(eraseShader);
                _maskEraseMaterial.hideFlags = HideFlags.DontSave;
            }

            var maskedRT = RenderTexture.GetTemporary(
                occlusionRT.width, occlusionRT.height, 0, CharacterMask.preferredR8Format, RenderTextureReadWrite.Linear);
            _maskEraseMaterial.SetTexture("_MaskTex", maskRT);
            Graphics.Blit(occlusionRT, maskedRT, _maskEraseMaterial);
            RenderTexture.ReleaseTemporary(occlusionRT);
            return maskedRT;
        }

        private void UpdateMaterialProperties()
        {
            _material.SetFloat("_Intensity", intensity);
            _material.SetColor("_Color", tint);
            _material.SetColor("_Color2", subTint);
            _material.SetColor("_Color3", subTint2);
            _material.SetFloat("_Blend", blend);
            _material.SetFloat("_Radius", radius);
            _material.SetFloat("_Downsample", downsampling ? 0.5f : 1f);
            _material.SetInt("_SampleCount", effectiveSampleCount);
        }

        /// <summary>CORTAO の遮蔽量の一時 RT を返す。Kino で描く場合は null を返す</summary>
        private RenderTexture RenderCortaoOcclusion(RenderTexture source)
        {
            if (method != Method.Cortao)
            {
                return null;
            }
            if (_cortao == null)
            {
                _cortao = new CortaoRenderer();
            }
            return _cortao.Render(targetCamera, source.width, source.height, cortaoQuality,
                cortaoRadius, cortaoScreenRadius, cortaoSlopeCompensation, cortaoBackfaceBoost, cortaoIntensity);
        }

        // 不透明部だけを対象にするため ImageEffectOpaque を付ける (移植元と同じ)
        [ImageEffectOpaque]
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

            UpdateMaterialProperties();

            var occlusion = effectiveOcclusionSource;
            var format = OcclusionTextureFormat;
            var readWrite = RenderTextureReadWrite.Linear;
            var scale = downsampling ? 2 : 1;

            RenderTexture occlusionRT = null;
            RenderTexture blurRT = null;
            try
            {
                occlusionRT = RenderCortaoOcclusion(source);
                if (occlusionRT == null)
                {
                    occlusionRT = RenderTexture.GetTemporary(
                        source.width / scale, source.height / scale, 0, format, readWrite);
                    Graphics.Blit(source, occlusionRT, _material, (int)occlusion);

                    blurRT = RenderTexture.GetTemporary(source.width, source.height, 0, format, readWrite);
                    Graphics.Blit(occlusionRT, blurRT, _material, occlusion == OcclusionSource.GBuffer ? 4 : 3);
                    RenderTexture.ReleaseTemporary(occlusionRT);
                    occlusionRT = null;

                    occlusionRT = RenderTexture.GetTemporary(source.width, source.height, 0, format, readWrite);
                    Graphics.Blit(blurRT, occlusionRT, _material, 5);
                }

                if (excludeCharacters)
                {
                    occlusionRT = ApplyMask(occlusionRT, CharacterMask.texture);
                }
                if (excludeWater)
                {
                    occlusionRT = ApplyMask(occlusionRT, WaterMask.texture);
                }

                _material.SetTexture("_OcclusionTexture", occlusionRT);
                Graphics.Blit(source, destination, _material, colorMode ? 8 : 6);
            }
            finally
            {
                _material.SetTexture("_OcclusionTexture", null);
                if (blurRT != null)
                {
                    RenderTexture.ReleaseTemporary(blurRT);
                }
                if (occlusionRT != null)
                {
                    RenderTexture.ReleaseTemporary(occlusionRT);
                }
            }
        }
    }
}
