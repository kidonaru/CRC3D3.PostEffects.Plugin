using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// メインカメラの URP のアンチエイリアス設定 (方式・SMAA の品質・allowMSAA・TAA の 6 値) を、
    /// AntialiasingPlan が所有する項目だけ書き換え、所有しなくなった項目は元へ戻す
    /// </summary>
    internal sealed class CameraAntialiasingOverride
    {
        private readonly OverrideTarget<UniversalAdditionalCameraData> _target =
            new OverrideTarget<UniversalAdditionalCameraData>(data => data != null);

        private readonly OverrideTarget<UniversalAdditionalCameraData>.Item<AntialiasingMode> _mode;
        private readonly OverrideTarget<UniversalAdditionalCameraData>.Item<AntialiasingQuality> _smaaQuality;
        private readonly OverrideTarget<UniversalAdditionalCameraData>.Item<bool> _allowMsaa;
        private readonly OverrideTarget<UniversalAdditionalCameraData>.Item<TemporalAAQuality> _taaQuality;
        private readonly OverrideTarget<UniversalAdditionalCameraData>.Item<float> _taaBaseBlendFactor;
        private readonly OverrideTarget<UniversalAdditionalCameraData>.Item<float> _taaJitterScale;
        private readonly OverrideTarget<UniversalAdditionalCameraData>.Item<float> _taaMipBias;
        private readonly OverrideTarget<UniversalAdditionalCameraData>.Item<float> _taaVarianceClampScale;
        private readonly OverrideTarget<UniversalAdditionalCameraData>.Item<float> _taaSharpening;

        public CameraAntialiasingOverride()
        {
            _mode = _target.Add(d => d.antialiasing, (d, v) => d.antialiasing = v);
            _smaaQuality = _target.Add(d => d.antialiasingQuality, (d, v) => d.antialiasingQuality = v);
            _allowMsaa = _target.Add(d => d.GetComponent<Camera>().allowMSAA, (d, v) => d.GetComponent<Camera>().allowMSAA = v);
            _taaQuality = _target.Add(d => d.taaSettings.quality, (d, v) => d.taaSettings.quality = v);
            _taaBaseBlendFactor = _target.Add(d => d.taaSettings.baseBlendFactor, (d, v) => d.taaSettings.baseBlendFactor = v);
            _taaJitterScale = _target.Add(d => d.taaSettings.jitterScale, (d, v) => d.taaSettings.jitterScale = v);
            _taaMipBias = _target.Add(d => d.taaSettings.mipBias, (d, v) => d.taaSettings.mipBias = v);
            _taaVarianceClampScale = _target.Add(d => d.taaSettings.varianceClampScale, (d, v) => d.taaSettings.varianceClampScale = v);
            _taaSharpening = _target.Add(d => d.taaSettings.contrastAdaptiveSharpening, (d, v) => d.taaSettings.contrastAdaptiveSharpening = v);
        }

        /// <summary>
        /// camera を対象に plan を書く。camera が前回と違えば前のカメラを元へ戻してから書く。
        /// camera が null (メインカメラが無い) か URP のカメラでなければ、前のカメラを元へ戻すだけ
        /// </summary>
        public void Apply(Camera camera, AntialiasingPlan plan)
        {
            UniversalAdditionalCameraData data = null;
            if (camera != null)
            {
                camera.TryGetComponent(out data);
            }
            if (!_target.Use(data))
            {
                return;
            }

            Sync(_mode, plan.ownsMode, plan.method == AntialiasingMethod.Taa
                ? AntialiasingMode.TemporalAntiAliasing
                : AntialiasingMode.SubpixelMorphologicalAntiAliasing);
            Sync(_smaaQuality, plan.ownsSmaaQuality, ToUrp(plan.smaaQuality));
            Sync(_allowMsaa, plan.ownsAllowMsaa, false);
            Sync(_taaQuality, plan.ownsTaa, ToUrp(plan.taa.quality));
            Sync(_taaBaseBlendFactor, plan.ownsTaa, plan.taa.baseBlendFactor);
            Sync(_taaJitterScale, plan.ownsTaa, plan.taa.jitterScale);
            Sync(_taaMipBias, plan.ownsTaa, plan.taa.mipBias);
            Sync(_taaVarianceClampScale, plan.ownsTaa, plan.taa.varianceClampScale);
            Sync(_taaSharpening, plan.ownsTaa, plan.taa.contrastAdaptiveSharpening);
        }

        /// <summary>書き換えた項目をすべて元へ戻す。何度呼んでもよい</summary>
        public void Restore()
        {
            _target.ReleaseAll();
        }

        private static void Sync<T>(OverrideTarget<UniversalAdditionalCameraData>.Item<T> item, bool owns, T value)
        {
            if (owns)
            {
                item.Apply(value);
            }
            else
            {
                item.Release();
            }
        }

        private static AntialiasingQuality ToUrp(SmaaQuality quality)
        {
            switch (quality)
            {
                case SmaaQuality.Low: return AntialiasingQuality.Low;
                case SmaaQuality.Medium: return AntialiasingQuality.Medium;
                default: return AntialiasingQuality.High;
            }
        }

        private static TemporalAAQuality ToUrp(TaaQuality quality)
        {
            switch (quality)
            {
                case TaaQuality.VeryLow: return TemporalAAQuality.VeryLow;
                case TaaQuality.Low: return TemporalAAQuality.Low;
                case TaaQuality.Medium: return TemporalAAQuality.Medium;
                case TaaQuality.VeryHigh: return TemporalAAQuality.VeryHigh;
                default: return TemporalAAQuality.High;
            }
        }
    }
}
