using System.IO;
using System.Reflection;
using COM3D2.MotionTimelineEditor;

namespace CRC3D3.PostEffects.Plugin
{
    public static class PluginUtils
    {
        /// <summary>プラグイン DLL のあるフォルダ。同梱データ (PostEffects\Shaders・Presets・Images) の親</summary>
        public static readonly string UserDataPath = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);

        public const string PluginVersion = PluginInfo.PluginVersion;

        /// <summary>設定ファイルのパス。BepInEx の config フォルダの PostEffects.xml</summary>
        public static string ConfigPath
        {
            get => MTEUtils.CombinePaths(BepInEx.Paths.ConfigPath, PluginInfo.PluginName + ".xml");
        }
    }
}
