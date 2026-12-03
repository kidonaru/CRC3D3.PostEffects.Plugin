using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    public class RenderScaleSetting
    {
        public bool enabled = false;
        /// <summary>描画の解像度の倍率。0.5〜2.0 (URP の上限は 2.0)</summary>
        public float scale = 1.5f;
        /// <summary>倍率が 1.0 未満のときの拡大の方法</summary>
        public RenderUpscaleFilter filter = RenderUpscaleFilter.Auto;
    }

    /// <summary>拡大の方法。URP の UpscalingFilterSelection を XML に出さないための自前の型</summary>
    [XmlType("RenderUpscaleFilter")]
    public enum RenderUpscaleFilter
    {
        Auto,
        Linear,
        Point,
        Fsr,
    }
}
