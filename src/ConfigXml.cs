using System;
using System.IO;
using System.Xml.Serialization;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 設定 (Config) と XML の相互変換。要素名は COM3D2 版と同じで、COM3D2 版の設定ファイルも読める。
    /// ファイルの開閉とログは呼び出し側 (ConfigManager) が持つ
    /// </summary>
    public static class ConfigXml
    {
        private static readonly XmlSerializer _serializer = new XmlSerializer(typeof(Config));

        /// <summary>
        /// XML から設定を読む。未知の要素は無視し、欠けた要素は既定値のまま残す。
        /// 文法が壊れているときは例外を投げず、既定の Config を返して error に理由を入れる。成功時の error は null
        /// </summary>
        public static Config Load(TextReader reader, out string error)
        {
            try
            {
                var config = (Config)_serializer.Deserialize(reader);
                config.ConvertVersion();
                error = null;
                return config;
            }
            catch (InvalidOperationException e)
            {
                error = e.InnerException != null ? e.InnerException.Message : e.Message;
                return new Config();
            }
        }

        /// <summary>設定を XML として writer へ書く</summary>
        public static void Save(Config config, TextWriter writer)
        {
            _serializer.Serialize(writer, config);
        }
    }
}
