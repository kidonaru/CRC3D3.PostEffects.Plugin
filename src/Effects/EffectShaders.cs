using System;
using System.Collections.Generic;
using System.IO;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// シェーダー AssetBundle (プラグインフォルダの PostEffects\Shaders\*) を遅延読込して
    /// シェーダーを提供する。バンドルは Unity 5.6 世代ビルドだが、COM3D2.5 (Unity 2022.3) では全シェーダーの動作を確認済み
    /// </summary>
    public static class EffectShaders
    {
        public const string ImageEffects = "imageeffects";
        public const string Kino = "kino";
        public const string Cinematic = "cinematic";
        public const string LightShafts = "lightshafts";
        public const string Filmic = "filmic";
        // 本プラグイン自前のシェーダー (UnityProject でビルド)
        public const string PostEffects = "posteffects";
        // CRC 向けに足したシェーダー (unity/ でビルド)
        public const string CrcPostEffects = "crcposteffects";

        private static readonly string ShaderDir =
            Path.Combine(PluginUtils.UserDataPath, Path.Combine("PostEffects", "Shaders"));

        private static readonly Dictionary<string, AssetBundle> _bundles = new Dictionary<string, AssetBundle>();
        // 読込失敗したバンドルを毎フレーム再試行しないための記録
        private static readonly HashSet<string> _failedBundles = new HashSet<string>();
        // 呼び出し側 (ApplySetting) はシェーダーが取れない限り毎フレーム再要求してくるため、
        // 失敗 (null) も含めて結果をキャッシュし、再試行とログスパムを防ぐ
        private static readonly Dictionary<string, UnityEngine.Object> _assetCache = new Dictionary<string, UnityEngine.Object>();

        public static Shader GetShader(string bundleName, string assetName)
        {
            return GetAsset<Shader>(bundleName, assetName);
        }

        public static ComputeShader GetComputeShader(string bundleName, string assetName)
        {
            return GetAsset<ComputeShader>(bundleName, assetName);
        }

        private static T GetAsset<T>(string bundleName, string assetName) where T : UnityEngine.Object
        {
            var cacheKey = typeof(T).Name + ":" + bundleName + "/" + assetName;
            UnityEngine.Object cached;
            if (_assetCache.TryGetValue(cacheKey, out cached))
            {
                return cached as T;
            }

            var bundle = GetBundle(bundleName);
            if (bundle == null)
            {
                return null;
            }

            var asset = bundle.LoadAsset<T>(assetName);
            if (asset == null)
            {
                MTEUtils.LogError("シェーダーが見つかりません: {0}/{1}", bundleName, assetName);
            }
            _assetCache[cacheKey] = asset;
            return asset;
        }

        private static AssetBundle GetBundle(string name)
        {
            AssetBundle bundle;
            if (_bundles.TryGetValue(name, out bundle))
            {
                // 共用元プラグインが Unload するとバンドルは破棄済みになる。
                // 破棄済みバンドルへの LoadAsset は例外を投げるため、捨てて読み直す
                if (bundle != null)
                {
                    return bundle;
                }
                _bundles.Remove(name);
            }
            if (_failedBundles.Contains(name))
            {
                return null;
            }

            var path = Path.Combine(ShaderDir, name);
            bundle = AssetBundle.LoadFromFile(path);
            if (bundle == null)
            {
                // 他プラグイン (ShaderChange 等) が同一内容のバンドルを先に読み込んでいると
                // Unity が二重ロードを拒否するため、ロード済みのものを探して共用する
                bundle = FindLoadedBundle(name);
            }
            if (bundle == null)
            {
                // ファイル自体が無いケースは原因が全く違うので切り分けられるようにする
                if (!File.Exists(path))
                {
                    MTEUtils.LogError(
                        "シェーダーバンドルが見つかりません: {0} (プラグインフォルダの PostEffects をコピーし忘れていませんか?)", path);
                }
                else
                {
                    MTEUtils.LogError("シェーダーバンドルの読込に失敗しました: {0}", path);
                }
                _failedBundles.Add(name);
                return null;
            }

            _bundles[name] = bundle;
            return bundle;
        }

        /// <summary>
        /// ロード済みの AssetBundle から同名のものを探す。
        /// Unity 5.6 (COM3D2) には AssetBundle.GetAllLoadedAssetBundles が無いため
        /// 両バージョンで動く Resources.FindObjectsOfTypeAll で代用している
        /// </summary>
        /// <remarks>
        /// 戻り値は他プラグインの所有物なので、呼び出し側で Unload してはいけない。
        /// 二重ロードを拒否されたバンドルは中身が同一＝バンドル名も同一なので、
        /// 名前一致だけで判定する (アセット名で探すと無関係なバンドルを掴む恐れがある)
        /// </remarks>
        private static AssetBundle FindLoadedBundle(string name)
        {
            var loaded = Resources.FindObjectsOfTypeAll<AssetBundle>();
            foreach (var candidate in loaded)
            {
                if (candidate == null)
                {
                    continue;
                }
                if (string.Equals(candidate.name, name, StringComparison.OrdinalIgnoreCase))
                {
                    MTEUtils.LogWarning("シェーダーバンドルは他プラグインが読込済みのため共用します: {0}", name);
                    return candidate;
                }
            }
            return null;
        }
    }
}
