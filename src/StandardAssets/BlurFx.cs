using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 縮小した画像を縦横に繰り返しぼかすブラー。COM3D2 の内蔵 Blur と同じ公開フィールド・列挙型を持つ。
    /// 元の FastBlur 系シェーダーは同梱バンドルに無いので、imageeffects の separableblurshader で組み立てる。
    /// StandardGauss は縦横の 2 方向、SgxGauss は縦横に斜め 2 方向を足した 4 方向で、半分の幅ずつぼかす
    /// </summary>
    public class BlurFx : MonoBehaviour
    {
        /// <summary>XML には bool (sgxGauss) で保存されるが、名前と並びは元の Blur.BlurType に合わせる</summary>
        public enum BlurType
        {
            StandardGauss,
            SgxGauss,
        }

        private const int MaxDownsample = 4;
        private const int MaxIterations = 8;
        // GUI の上限は 10。XML で極端な値を書かれても 1 フレームの Blit 回数を抑える
        private const float MaxBlurSize = 20f;
        // これより広いタップ間隔は複数回に分ける (ピクセル単位)
        private const float MaxTapSpacing = 2f;
        private static readonly float InvSqrt2 = 1f / Mathf.Sqrt(2f);

        public int downsample = 1;
        public float blurSize = 3f;
        public int blurIterations = 2;
        public BlurType blurType = BlurType.StandardGauss;

        public Shader blurShader;

        private Material _material;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, blurShader);
            if (material == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var shift = Mathf.Clamp(downsample, 0, MaxDownsample);
            var widthMod = 1f / (1 << shift);
            var iterations = Mathf.Clamp(blurIterations, 1, MaxIterations);
            var size = float.IsNaN(blurSize) ? 0f : Mathf.Clamp(blurSize, 0f, MaxBlurSize);
            RenderTexture a = null;
            RenderTexture b = null;
            try
            {
                a = ImageEffectMaterials.GetTemporary(source.width >> shift, source.height >> shift, source.format);
                b = ImageEffectMaterials.GetTemporary(a.width, a.height, source.format);
                Graphics.Blit(source, a);
                var texel = new Vector2(1f / a.width, 1f / a.height);
                for (var i = 0; i < iterations; i++)
                {
                    var spread = size * widthMod + i;
                    if (blurType == BlurType.SgxGauss)
                    {
                        spread *= 0.5f;
                        Pass(material, a, b, new Vector2(spread, 0f), texel);
                        Pass(material, b, a, new Vector2(0f, spread), texel);
                        Pass(material, a, b, new Vector2(spread * InvSqrt2, spread * InvSqrt2), texel);
                        Pass(material, b, a, new Vector2(spread * InvSqrt2, -spread * InvSqrt2), texel);
                    }
                    else
                    {
                        Pass(material, a, b, new Vector2(spread, 0f), texel);
                        Pass(material, b, a, new Vector2(0f, spread), texel);
                    }
                }
                Graphics.Blit(a, destination);
            }
            finally
            {
                if (a != null)
                {
                    RenderTexture.ReleaseTemporary(a);
                }
                if (b != null)
                {
                    RenderTexture.ReleaseTemporary(b);
                }
            }
        }

        /// <summary>
        /// direction（ピクセル単位のタップ間隔）の向きにぼかし、結果を to へ書く。
        /// from の内容も作業用に上書きされる。
        /// </summary>
        private static void Pass(Material material, RenderTexture from, RenderTexture to, Vector2 direction, Vector2 texel)
        {
            // 1 回で広い間隔をとることは採らない。7 タップの間が埋まらず、輪郭が間隔ごとに何重にも写る
            var count = Mathf.Max(1, Mathf.CeilToInt(direction.magnitude / MaxTapSpacing));
            // 偶数回は採らない。最終結果が from に戻り、呼び出し側が期待する to に残らない
            if (count % 2 == 0)
            {
                count++;
            }
            var step = direction / Mathf.Sqrt(count);
            material.SetVector("offsets", new Vector4(step.x * texel.x, step.y * texel.y, 0f, 0f));
            var src = from;
            for (var i = 0; i < count; i++)
            {
                var dst = i % 2 == 0 ? to : from;
                Graphics.Blit(src, dst, material);
                src = dst;
            }
        }
    }
}
