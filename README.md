# CRC3D3.PostEffects.Plugin

CRC 3D 3 のメインカメラにポストエフェクトを掛け、ウィンドウから調整・保存できる BepInEx プラグインです。
COM3D2 / COM3D2.5 向けの [COM3D25.PostEffects.Plugin](https://github.com/kidonaru/COM3D25.PostEffects.Plugin) を
CRC 3D 3（Unity 2022 / URP）へ移植したもので、同じ 40 種類以上のエフェクトと同じ形式のプリセットを使えます。

## 導入と使い方

導入方法・使い方・設定は、ドキュメントサイトにまとめています。

- [PostEffects のページ](https://kidonaru.github.io/CRC3D3.Docs/plugins/post-effects)
- [BepInEx の導入](https://kidonaru.github.io/CRC3D3.Docs/guide/bepinex)（はじめて MOD を入れるときはここから）

## URP の機能を使う設定

COM3D2 版に無い、URP の機能で画質を上げる設定です。

- **レンダースケール**（エフェクトの「その他」）: 描画の解像度を 0.5〜2.0 倍に変えます。1.0 を超えると高い解像度で描いてから縮めるので、輪郭や植物の葉のギザギザが減ります（既定 1.5 倍。GPU の負荷は増えます）。1.0 未満では低い解像度で描いて「拡大の方法」（自動・バイリニア・ニアレストネイバー・FSR 1.0）で広げ、GPU の負荷が減ります
- **アンチエイリアスの手法**: 「ポストエフェクト」（従来の方式）に加えて、URP の SMAA と TAA を選べます
  - TAA の間は MSAA が無効になります
  - TAA でぼやけた分を締めたいときは「シャープネス」を重ねてください（TAA の後に掛かります）
  - キャラクターのシェーダーは動きの情報を書かないので、キャラクター自身の動き（歩く・踊る）は TAA に伝わらず、尾を引くことがあります（カメラの移動では尾引きは見られませんでした。歩く・踊るキャラクターでは確かめていません）
- **法線の作り方**（設定タブ）: 環境遮蔽・輪郭検出・折り目・リムライトが使う法線を、深度からの復元（既定。従来の方式）と、URP の法線（キャラクターや家具の面の段が出ないが、平らな面がわずかに傾くことがある）から選べます

どれも URP アセットやカメラの値を書き換えます。書き換える前の値を覚えておき、エフェクトを OFF にする・プラグインを無効にする・ゲームを終えるときに元へ戻します。設定ファイルには書きません。

## 規約

### MOD規約

※MODはKISSサポート対象外です。
※MODを利用するに当たり、問題が発生してもKISSは一切の責任を負いかねます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」を購入されている方のみが利用できます。
※「カスタムメイド3D2」か「カスタムオーダーメイド3D2」か「CR EditSystem」（KCES以降を含む）か「カスタムロマンスシティ3D3」上で表示する目的以外の利用は禁止します。
※これらの事項は https://kisskiss.tv/kiss/diary.php?no=558 を優先します。

他の機能追加などをしたい場合は、リポジトリを公開しているのでこちらにPRをお願いします。
https://github.com/kidonaru/CRC3D3.PostEffects.Plugin

質問、要望などは@kidonaruまで (可能な範囲で対応します)
https://twitter.com/kidonaru

## ライセンス

このプラグイン本体は MIT ライセンスです。詳細は [LICENSE](LICENSE) を参照してください。
同梱のシェーダーバンドルと、複製したライブラリの出典とライセンスは [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) にあります。

## 開発者向け

- ビルド: `dotnet build -p:GameDir="<ゲームフォルダ>"`
- テスト: `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="<ゲームフォルダ>"`
- 配備（ゲーム停止中のみ）: `dotnet build -p:GameDir="<ゲームフォルダ>" -p:Deploy=true`
- 自前のシェーダーは `unity/Assets/Shaders/` にあり、`tools/build-shaders.ps1` で `crcposteffects` バンドルを作り直します
- 移植の経緯と CRC 3D 3 固有の事情は `docs/` にあります

### リリース

ゲームフォルダは環境変数 `GAME_DIR` か、リポジトリ直下の `.env` に `GAME_DIR=D:\CRC 3D 3` と書いて渡します。

1. `bump-version.bat <major|minor|patch|build>` でバージョンを上げます。下の変更履歴に `TODO` の見出しが入るので、内容を書いてコミットし、push します
2. `release.bat` でテスト・Release ビルドを行い、`output\` に配布用 zip を作ります（中身の確認用。公開時は deploy.bat が作り直します）
3. `deploy.bat -DryRun` で公開前チェックと Release Note を確認し、`deploy.bat` で GitHub Releases に公開します

## 変更履歴

### 2026/12/03 v0.2.0
- 環境遮蔽にCORTAOを追加
  - 「手法」でCORTAOと従来のKinoを切り替えられるようになりました
  - CORTAOは物陰や壁と床の角に、より正確な影を落とします
  - 品質/半径/画面上の最大半径/傾斜補正/裏面の強調を設定できます
- 環境遮蔽の既定を手法CORTAO、カラーモードONに変更
  - 「手法」を持たない古いプリセットもCORTAOで読み込みます
  - 以前の見た目に戻すときは「手法」をKinoにしてください
  - 同梱のサンプルCRCもCORTAOとカラーモードONにしました
- 鏡が画面に映っている間、エフェクトが効かない問題を修正

### v0.1.0
- 初回リリース
