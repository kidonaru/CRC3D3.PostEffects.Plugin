using System.Xml.Serialization;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 深度・法線・輝度から輪郭線を抽出する。ゲーム側にも同名の EdgeDetectEffectNormals が居るが、
    /// そちらには線の色・濃さのフィールドが無い (imageeffects バンドルのシェーダーは
    /// _EdgeColor / _EdgePower を持つ) ため、SceneCapture 同梱実装の方を移植している
    /// </summary>
    public partial class EdgeDetectEffect : CharacterMaskableEffect, IDepthInputConsumer
    {
        public Shader shader;

        public EdgeDetectMode mode = EdgeDetectMode.SobelDepthThin;
        public float sensitivityDepth = 1f;
        public float sensitivityNormals = 1f;
        public float lumThreshhold = 0.2f;
        public float edgeExp = 1f;
        public float sampleDist = 1f;
        public float edgesOnly = 0f;
        public float edgePower = 0.5f;
        public Color edgesOnlyBgColor = Color.white;
        public Color edgeColor = Color.black;

        private Material _material;

        private void OnDisable()
        {
            if (_material != null)
            {
                DestroyImmediate(_material);
                _material = null;
            }
        }

        /// <summary>モードが読む深度入力。輝度・色のモードは深度を読まない (描画ホストが毎フレーム問い合わせる)</summary>
        public DepthInput depthInput
        {
            get
            {
                switch (mode)
                {
                    case EdgeDetectMode.SobelDepth:
                    case EdgeDetectMode.SobelDepthThin:
                        return DepthInput.Depth;
                    case EdgeDetectMode.TriangleDepthNormals:
                    case EdgeDetectMode.RobertsCrossDepthNormals:
                        return DepthInput.DepthNormals;
                    default:
                        return DepthInput.None;
                }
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

            // シェーダーは (深度感度, 法線感度, 1, 法線感度) の並びで受け取る
            _material.SetVector("_Sensitivity",
                new Vector4(sensitivityDepth, sensitivityNormals, 1f, sensitivityNormals));
            _material.SetFloat("_BgFade", edgesOnly);
            _material.SetFloat("_SampleDistance", sampleDist);
            _material.SetVector("_BgColor", edgesOnlyBgColor);
            _material.SetVector("_EdgeColor", edgeColor);
            _material.SetFloat("_EdgePower", edgePower);
            _material.SetFloat("_Exponent", edgeExp);
            _material.SetFloat("_Threshold", lumThreshhold);

            Graphics.Blit(source, destination, _material, (int)mode);
        }
    }
}
