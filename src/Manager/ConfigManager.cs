using System;
using System.IO;
using System.Text;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class ConfigManager : ManagerBase
    {
        private Config _config = new Config();
        public new Config config => _config;

        private static ConfigManager _instance = null;
        public static ConfigManager instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = new ConfigManager();
                }
                return _instance;
            }
        }

        private bool _isLoaded = false;

        private ConfigManager()
        {
        }

        public override void Init()
        {
            if (!_isLoaded)
            {
                LoadConfigXml();
                SaveConfigXml();
            }
        }

        public override void Update()
        {
            if (config.dirty && Input.GetMouseButtonUp(0))
            {
                SaveConfigXml();
            }
        }

        /// <summary>
        /// 設定ファイルを読む。ファイルが無ければ既定値のまま。
        /// 文法が壊れていればエラーログを出して全体を既定値にする
        /// </summary>
        public void LoadConfigXml()
        {
            try
            {
                var path = PluginUtils.ConfigPath;
                if (!File.Exists(path))
                {
                    return;
                }

                using (var reader = new StreamReader(path, Encoding.UTF8))
                {
                    _config = ConfigXml.Load(reader, out var error);
                    if (error != null)
                    {
                        MTEUtils.LogError("設定ファイルを読めなかったため、既定の設定で起動します: {0} ({1})", path, error);
                    }
                }

                _isLoaded = true;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        public void SaveConfigXml()
        {
            MTEUtils.LogDebug("設定保存中...");
            try
            {
                SafeFile.WriteText(PluginUtils.ConfigPath, writer => ConfigXml.Save(config, writer));
                // 保存前に下ろす形は採らない。失敗したときに dirty が消え、障害が直っても保存し直されない
                config.dirty = false;
            }
            catch (Exception e)
            {
                MTEUtils.LogException(e);
            }
        }

        public void ResetConfig()
        {
            _config = new Config();
            SaveConfigXml();
        }
    }
}
