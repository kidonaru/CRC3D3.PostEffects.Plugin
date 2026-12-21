using System;
using System.IO;
using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// プリセット (PostEffectsPreset) と XML の相互変換。要素名は COM3D2 版と同じで、COM3D2 版のプリセットも読める。
    /// ファイルの開閉とログは呼び出し側 (PresetManager) が持つ
    /// </summary>
    public static class PresetXml
    {
        private static readonly XmlSerializer _serializer = new XmlSerializer(typeof(PostEffectsPreset));

        /// <summary>
        /// XML からプリセットを読む。未知の要素 (未移植のエフェクト) は無視し、欠けた要素は既定値のまま残す。
        /// 文法が壊れているときは例外を投げず、null を返して error に理由を入れる。成功時の error は null
        /// </summary>
        public static PostEffectsPreset Load(TextReader reader, out string error)
        {
            try
            {
                var preset = (PostEffectsPreset)_serializer.Deserialize(reader);
                if (preset == null)
                {
                    error = "プリセットの中身が空です";
                    return null;
                }

                var gt = preset.gtToneMap;
                if (gt.useGT7 || gt.gt7Exposure != 0f)
                {
                    preset.gt7ToneMap.enabled = gt.enabled && gt.useGT7;
                    preset.gt7ToneMap.exposure = gt.gt7Exposure;
                    gt.enabled = gt.enabled && !gt.useGT7;
                    gt.useGT7 = false;
                    gt.gt7Exposure = 0f;
                }

                error = null;
                return preset;
            }
            catch (InvalidOperationException e)
            {
                error = e.InnerException != null ? e.InnerException.Message : e.Message;
                return null;
            }
        }

        /// <summary>プリセットを XML として writer へ書く</summary>
        public static void Save(PostEffectsPreset preset, TextWriter writer)
        {
            _serializer.Serialize(writer, preset);
        }
    }
}
