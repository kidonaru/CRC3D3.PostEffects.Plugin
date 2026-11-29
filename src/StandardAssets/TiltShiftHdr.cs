using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 画面の上下 (または周辺) をぼかすチルトシフト。旧 Standard Assets の TiltShiftHdr と同じ公開フィールド・列挙型を持つ
    /// (シェーダーは imageeffects バンドルの tiltshiftshader)
    /// </summary>
    public class TiltShiftHdr : MonoBehaviour
    {
        /// <summary>XML に名前で保存されるので、名前と並びを変えない</summary>
        public enum TiltShiftMode
        {
            TiltShiftMode,
            IrisMode,
        }

        /// <summary>XML に名前で保存されるので、名前と並びを変えない。値はシェーダーのパスの組を選ぶ</summary>
        public enum TiltShiftQuality
        {
            Preview,
            Normal,
            High,
        }

        // パス 0〜5 は (品質 × 2 + 形状) のぼかし、6 は縮小したぼかしとの合成
        private const int CompositePass = 6;
        private const int MaxDownsample = 4;

        public TiltShiftMode mode = TiltShiftMode.TiltShiftMode;
        public TiltShiftQuality quality = TiltShiftQuality.Normal;
        public float blurArea = 1f;
        public float maxBlurSize = 5f;
        public int downsample = 0;

        public Shader tiltShiftShader;

        private Material _material;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, tiltShiftShader);
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            material.SetFloat("_BlurSize", Mathf.Max(0f, maxBlurSize));
            material.SetFloat("_BlurArea", blurArea);
            source.filterMode = FilterMode.Bilinear;

            var blurPass = (int)quality * 2 + (mode == TiltShiftMode.IrisMode ? 1 : 0);
            var shift = Mathf.Clamp(downsample, 0, MaxDownsample);
            if (shift == 0)
            {
                Graphics.Blit(source, destination, material, blurPass);
                return;
            }

            var blurred = ImageEffectMaterials.GetTemporary(source.width >> shift, source.height >> shift, source.format);
            try
            {
                blurred.filterMode = FilterMode.Bilinear;
                Graphics.Blit(source, blurred, material, blurPass);
                material.SetTexture("_Blurred", blurred);
                Graphics.Blit(source, destination, material, CompositePass);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(blurred);
            }
        }
    }
}
