using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    public class AntialiasingSetting
    {
        public bool enabled = false;
        public AAMode mode = AAMode.FXAA3Console;
        public float edgeThresholdMin = 0.05f;
        public float edgeThreshold = 0.2f;
        public float edgeSharpness = 4f;
        public float offsetScale = 0.2f;
        public float blurRadius = 18f;
        public bool showGeneratedNormals = false;
        public bool dlaaSharp = false;

        public AntialiasingMethod method = AntialiasingMethod.PostEffect;
        // SMAA・TAA の既定値は URP 14 の UniversalAdditionalCameraData と TemporalAA.Settings.Create() に合わせる
        public SmaaQuality smaaQuality = SmaaQuality.High;
        public TaaQuality taaQuality = TaaQuality.High;
        /// <summary>今のフレームを混ぜる割合 (URP の baseBlendFactor = 1 - これ)。0.01〜1</summary>
        public float taaFrameInfluence = 0.1f;
        public float taaJitterScale = 1f;
        public float taaMipBias = 0f;
        public float taaVarianceClampScale = 0.9f;
        /// <summary>URP の contrastAdaptiveSharpening。0〜1</summary>
        public float taaSharpening = 0f;
    }

    /// <summary>アンチエイリアスの手法。PostEffect は AAMode の自前の描画、Smaa・Taa は URP のカメラの機能を使う</summary>
    [XmlType("AntialiasingMethod")]
    public enum AntialiasingMethod
    {
        PostEffect,
        Smaa,
        Taa,
    }

    /// <summary>SMAA の品質。URP の AntialiasingQuality を XML に出さないための自前の型</summary>
    [XmlType("AntialiasingSmaaQuality")]
    public enum SmaaQuality
    {
        Low,
        Medium,
        High,
    }

    /// <summary>TAA の品質。URP の TemporalAAQuality を XML に出さないための自前の型</summary>
    [XmlType("AntialiasingTaaQuality")]
    public enum TaaQuality
    {
        VeryLow,
        Low,
        Medium,
        High,
        VeryHigh,
    }
}
