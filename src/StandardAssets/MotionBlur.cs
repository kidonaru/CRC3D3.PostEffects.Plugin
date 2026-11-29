using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 前フレームまでの蓄積画像に現在の画像を重ねる残像式モーションブラー。旧 Standard Assets の MotionBlur と同じ公開フィールドを持つ
    /// (シェーダーは imageeffects バンドルの motionblur_shader)。無効にすると蓄積を捨て、次の有効化は現在の画像から始める
    /// </summary>
    public class MotionBlur : MonoBehaviour
    {
        // 1 に近いと前の絵がほぼ消えず、画面が焼き付いたままになる
        private const float MaxBlurAmount = 0.92f;

        public float blurAmount = 0.8f;
        public bool extraBlur = false;

        public Shader shader;

        private Material _material;
        private RenderTexture _accumulation;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
            ReleaseAccumulation();
        }

        private void ReleaseAccumulation()
        {
            if (_accumulation != null)
            {
                DestroyImmediate(_accumulation);
                _accumulation = null;
            }
        }

        // カメラの色バッファと同じ形式は採らない。CRC の RGB111110Float は精度が低く、
        // 1 フレームに数 % ずつ近づく合成が途中で止まり、前の絵が薄く焼き付いたまま残る
        private static RenderTextureFormat AccumulationFormat(RenderTextureFormat sourceFormat)
        {
            return SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                ? RenderTextureFormat.ARGBHalf
                : sourceFormat;
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, shader);
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var format = AccumulationFormat(source.format);
            if (_accumulation != null &&
                (_accumulation.width != source.width || _accumulation.height != source.height || _accumulation.format != format))
            {
                ReleaseAccumulation();
            }
            if (_accumulation == null)
            {
                _accumulation = new RenderTexture(source.width, source.height, 0, format);
                _accumulation.hideFlags = HideFlags.HideAndDontSave;
                Graphics.Blit(source, _accumulation);
            }

            if (extraBlur)
            {
                var small = ImageEffectMaterials.GetTemporary(source.width / 4, source.height / 4, source.format);
                try
                {
                    Graphics.Blit(_accumulation, small);
                    Graphics.Blit(small, _accumulation);
                }
                finally
                {
                    RenderTexture.ReleaseTemporary(small);
                }
            }

            material.SetFloat("_AccumOrig", 1f - Mathf.Clamp(blurAmount, 0f, MaxBlurAmount));
            Graphics.Blit(source, _accumulation, material);
            Graphics.Blit(_accumulation, destination);
        }
    }
}
