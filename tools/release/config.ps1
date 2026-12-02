<#
.SYNOPSIS
    リリース用スクリプトのリポジトリ固有の設定。common.ps1 が読み込む。
    tools\release\ の他のファイルは 4 リポジトリで同じ内容にし、違いはこのファイルだけに置く。
#>

# zip 名・配備フォルダ名・DLL 名に使う
$PluginName = 'CRC3D3.PostEffects.Plugin'
# リポジトリ直下からの相対パス
$ProjectFile = 'CRC3D3.PostEffects.Plugin.csproj'
# テストが無いリポジトリでは $null
$TestProject = 'tests\CRC3D3.PostEffects.Plugin.Tests'
# バージョンを持つファイル。Pattern はバージョン文字列そのものだけに一致させる (前後は先読み・後読みで指定する)
$VersionFiles = @(
    @{ Path = 'src\PluginInfo.cs'; Pattern = '(?<=PluginVersion\s*=\s*")[\d.]+(?=")' },
    @{ Path = 'CRC3D3.PostEffects.Plugin.csproj'; Pattern = '(?<=<Version>)[\d.]+(?=</Version>)' }
)
# zip のルートに置く文書 (リポジトリ直下からの相対パス)
$RootFiles = @('README.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md')
# zip に必ず入っているべきファイル (プラグインフォルダからの相対パス。DLL は常に確かめるので書かない)
$RequiredPaths = @(
    'PostEffects\Shaders\cinematic',
    'PostEffects\Shaders\crcposteffects',
    'PostEffects\Shaders\filmic',
    'PostEffects\Shaders\imageeffects',
    'PostEffects\Shaders\kino',
    'PostEffects\Shaders\lightshafts',
    'PostEffects\Shaders\posteffects',
    'PostEffects\License'
)
# Release Note から張るドキュメントサイトのページ
$DocsUrl = 'https://kidonaru.github.io/CRC3D3.Docs/plugins/post-effects'
