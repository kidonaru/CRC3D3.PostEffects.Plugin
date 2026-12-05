using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 設定の「階調の段差を抑える」。今の URP アセットの hdrColorBufferPrecision を 64bit にし、所有しなくなったら元へ戻す。
    /// HDR を使わない URP アセットでは色バッファが 8bit になり効かないので所有しない
    /// </summary>
    public class BandingOverride
    {
        private readonly OverrideTarget<UniversalRenderPipelineAsset> _target =
            new OverrideTarget<UniversalRenderPipelineAsset>(asset => asset != null);

        private readonly OverrideTarget<UniversalRenderPipelineAsset>.Item<HDRColorBufferPrecision> _precision;

        public BandingOverride()
        {
            _precision = _target.Add(a => a.hdrColorBufferPrecision, (a, v) => a.hdrColorBufferPrecision = v);
        }

        /// <summary>毎フレーム呼ぶ。owns が true の間は 64bit にし、false になったら元へ戻す</summary>
        public void Apply(bool owns)
        {
            var asset = UniversalRenderPipeline.asset;
            if (!_target.Use(asset))
            {
                return;
            }

            if (owns && asset.supportsHDR)
            {
                _precision.Apply(HDRColorBufferPrecision._64Bits);
            }
            else
            {
                _precision.Release();
            }
        }

        /// <summary>元の精度へ戻す。何度呼んでもよい</summary>
        public void Restore()
        {
            _target.ReleaseAll();
        }
    }
}
