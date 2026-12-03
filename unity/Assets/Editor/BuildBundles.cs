using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>crcposteffects シェーダーバンドルを AssetBundles/ に作る。tools/build-shaders.ps1 からバッチモードで呼ぶ</summary>
public static class BuildBundles
{
    private const string OutputDir = "AssetBundles";
    private const string BundleName = "crcposteffects";

    [MenuItem("CRC3D3/Build Shader Bundles")]
    public static void Build()
    {
        Directory.CreateDirectory(OutputDir);

        var build = new AssetBundleBuild
        {
            assetBundleName = BundleName,
            assetNames = Directory.GetFiles("Assets/Shaders", "*.shader")
                .Concat(Directory.GetFiles("Assets/Shaders", "*.compute"))
                .ToArray(),
        };

        AssetBundleManifest manifest;
        try
        {
            // 増分ビルドは採らない。キャッシュから古いシェーダーが混ざる
            manifest = BuildPipeline.BuildAssetBundles(
                OutputDir,
                new[] { build },
                BuildAssetBundleOptions.ForceRebuildAssetBundle,
                BuildTarget.StandaloneWindows64);
        }
        catch (System.Exception e)
        {
            Debug.LogError("AssetBundle のビルドで例外が発生しました: " + e);
            EditorApplication.Exit(1);
            return;
        }

        if (manifest == null)
        {
            Debug.LogError("AssetBundle のビルドに失敗しました");
            EditorApplication.Exit(1);
        }
    }
}
