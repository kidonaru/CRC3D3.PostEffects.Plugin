using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>深度法線 (_CameraDepthNormalsTexture) の作り方。オンオフを持たず、法線を使うエフェクトが有効な間だけ効く</summary>
    public class NormalsSetting
    {
        public NormalSource source = NormalSource.Depth;
    }

    /// <summary>深度法線 (_CameraDepthNormalsTexture) の法線の作り方</summary>
    [XmlType("NormalSource")]
    public enum NormalSource
    {
        /// <summary>URP の法線プリパスを使い、法線の無い画素だけ深度から復元する</summary>
        Urp,
        /// <summary>全画素を深度から復元する</summary>
        Depth,
    }
}
