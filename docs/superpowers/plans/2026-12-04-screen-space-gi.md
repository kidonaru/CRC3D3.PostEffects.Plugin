# 間接光（画面空間 GI）を足す Implementation Plan

**Goal:** 画面に映っている面からの照り返し（間接光の色移り）を足す新しいエフェクト「間接光 (GI)」を作る。設定 `globalIllumination`（既定 OFF）と、エフェクトの「フォグ・遮蔽」の欄で使う。移植元の COM3D2 版には無い、CRC 版だけのエフェクト。

ユーザーの依頼は「GI を追加したい」の一文で、これを「PostEffects に画面空間の GI を足す」と読んだ。ユーザーはこの読みと計画を示されて、実装へ進めてよいと答えた（2026-12-04）。

**Architecture:** 不透明の後の段（`[ImageEffectOpaque]`。環境遮蔽と同じ段）で動く `MonoBehaviour` を 1 つ足す。描画ホスト（`LegacyEffectHost` / `LegacyEffectPass`）は変えない。シェーダーは自前で書き、`crcposteffects` バンドルに入れる。

1. 色の前処理: 入力（ガンマの値）を 2.2 乗でリニアにし、全解像度・`ARGBHalf`・ミップ 6 段・トリリニアの RT に写してミップを作る
2. 法線と距離: ビュー空間の法線と距離（ビュー空間の −Z。正の値）を、収集の解像度・`ARGBFloat`・ポイントの RT に詰める。空の画素は距離 10000。法線は `_CameraDepthNormalsTexture`（`DepthNormalsSupplier` が作る。設定タブの「法線の作り方」がそのまま効く）を `DecodeViewNormalStereo` で戻し、距離は `_CameraDepthTexture` から求める
3. 間接光の収集: 水平線スライス + 可視性ビットマスク（Therrien・Levesque・Gilet "Screen Space Indirect Lighting with Visibility Bitmask"、arXiv 2301.11376）。スライスごとに両側へ歩き、新しく見えたセクターの分だけ、その標本の色を足す。全解像度か半解像度。`ARGBHalf`・ポイント、アルファに距離
4. ぼかし: 距離と法線を見る縦横のぼかし（半径 4）。収集と同じ解像度
5. 合成: 収集の RT を距離で重みづけした 4 点で全解像度へ広げ、リニアで足してガンマへ戻す。間接光が 0 の画素は入力と同じ値を返す

時間方向の蓄積は使わない。キャラのシェーダーが動きベクトルを書かず（`docs/crc-porting-notes.md`）、尾を引くため。ノイズの種はフレームで変えない（`CortaoRenderer` と同じ。変えるとちらつく）。

**Tech Stack:** C# (netstandard2.1, BepInEx 5)、URP 14 (Unity 2022.3.62)、HLSL（`crcposteffects`、`tools/build-shaders.ps1`）、xunit。

## 試作で確かめたこと（2026-12-04、実機、1920×1080、レンダースケール 1.0、MSAA 8x、RTX 5080）

試作は捨て前提で、スクラッチにある（リポジトリには入れない。再起動で消えうる）。確かめた式は末尾の「付録: 試作で確かめた式と条件」に写してあり、実装は付録を手本にする。

- 手法は 3 つを同じ視点で比べた。間接光だけの画像で測った細かいむら（5×5 の平均との差 ÷ 平均輝度。小さいほど滑らか）と GPU 時間の増分（`GPU Frame Time` の 400 フレーム平均。屋外の基準 OFF は 10 回で 2.62〜2.80 ms）

  | 手法 | ぼかし前のむら | ぼかし後 | 全解像度 | 半解像度 | 目立つ破綻 |
  |---|---|---|---|---|---|
  | A 可視性ビットマスク（4 スライス × 片側 8 歩） | 0.108 | 0.006 | +2.0 ms | +0.6 ms | 半解像度で輪郭に 2 px の段 |
  | B 短いレイマーチ（8 本） | 0.974 | 0.018 | +1.6 ms | +0.5 ms | ぼかしても粒とまだらが残る。キャラの髪・腕の輪郭が明るく縁取られる。平らな床に粒 |
  | C SSDO 風の半球サンプル（32） | 0.144 | 0.004 | +1.1 ms | +0.4 ms | 屋内の壁と天井に粒。遮蔽を深度の範囲だけで決めるので、キャラにほぼ乗らない |

  A を採る。A の 4×4 は全 +1.2 ms・半 +0.3 ms で 2 割ほど暗く、8×8 は全 +3.8 ms・半 +1.0 ms
- 合成はリニアで行う。ガンマの値のまま足すと、同じ強度で 1.7〜1.8 倍強く出て中間調が持ち上がった
- 合成の式は「受け側の色味」（`入力 / max(輝度, ε)` を上限 2 で切った値を間接光に掛ける）と単純な加算を比べた。明るさの変化はほぼ同じで、受け側の色味のほうが照り返しを受け側の色相へ寄せる。「受け側の色をそのまま掛ける」は日陰でほぼ効かないので採らない
- 色バッファ（`RGB111110Float`）へ書き戻すと 0 の方向へ丸められる。2.2 乗と 1/2.2 乗の往復だけで全体が 2〜5% 暗くなった。合成の最後に `max(出力, 入力)` を取ると、強度 0 の画面が OFF と画素単位で一致した
- シェーダーの `Properties` に `_MainTex` が無いと、`Blit` が入力を結び付けず既定の灰色を読む
- `GL.GetGPUProjectionMatrix(camera.projectionMatrix, false)` で、uv の y が上・ビュー空間の y と同じ向きになる
- 法線を URP のものにしても深度から復元しても、間接光の画像はほぼ同じ（柱の平均 32.4 と 32.8）。試作は法線を自分で作った。`_CameraDepthNormalsTexture`（8 bit に詰めた法線）から読む形は試していないので、Unit 3 の 3-a で両方の「法線の作り方」を確かめる
- トゥーンの明るい陰影なので変化は控えめ（論文どおりの重みの強度 2 で、屋外の平均差 1.9/255）。キャラに乗せても、A では輪郭の破綻は見えなかった
- 暗い面の持ち上がり: アルベドが無いので、屋内で黒いソファが白い壁の照り返しで灰色に持ち上がった（+5/255）。受け側の色（リニア）の最大成分で効きを弱める式 `間接光 *= lerp(1, saturate(max(r, g, b) / 0.2), 強さ)` を採る。強さ 1 で、ソファは +1、天井（日陰の明るい面）は +3 のまま残った。輝度で弱める式は彩度の高い面を削りすぎ、広くぼかした色で弱める式は明るい背景の手前の暗い物（髪・ソファの縁）を弱めなかった
  - 代償: 暗い床への照り返しが半分になる（奥の壁と床の角 +19 → +9）。日陰の肌も +7 → +3
  - 基準 0.2 は明るさの絶対値なので、場面全体が暗いと一律に効きが落ちるはず（未確認。屋外の日陰と夜は Unit 3 の 3-l で撮る）
- 環境遮蔽との順序: GI を先、環境遮蔽を後にする。両方を撮って比べた差は接地部で 1〜2 階調で、目では見分けられなかった。先にすると、送り側の色が遮蔽で暗くなる前の色になり、上の式が遮蔽で暗くなった受け側を二重に削らない。どちらの順でも環境遮蔽の締まり（ソファの足元の床 −9）は残った
- 収集の式: 送り側の色を一様な 1 にして、色バッファを浮動小数の RT へ写して読んだ。全画素が 0 以上 1 以下で、符号とセクターの割り当ては論文の擬似コードと同じだった（符号を取り違えると開けた床が明るくなる）。違いは次の 3 つ
  - 厚みは視線に沿って奥へ取る。論文の式を字面どおり手前へ取ると、間接光が 1/10 に消えた
  - 送り側の法線の項は 0 で切る（論文は切らない。負の値で光を引かないため）
  - セクターは余弦の重みにする。論文どおり（角度で一様なセクター × 受け側の余弦）だと、半球が全部ふさがれても 0.64 にしかならない。GTAO の `cos(θ − n)·|sin θ|` の累積でセクターを区切り、スライスごとに `投影した法線の長さ × (cos n + n·sin n)` を掛けると、全スライスの平均で 1 になる。1 画素では 1 を超えうるので最後に 0〜1 へ収める。GPU 時間の差は揺れの中で見分けられなかった
  - 余弦の重みの版の実測（全解像度、ぼかしなし、厚み 0.5、強度 1）: 最大 0.461、平均 0.0334、開けた床 0.002〜0.008、ソファの足元の床 0.097、奥の壁と床の角 0.077、天井と壁の角 0.112。1 超え・負・NaN は 0 画素。強度 1.1 で、論文どおりの重みの強度 2 とほぼ同じ見た目になった

### 見送った案

- 既存の OSS（UnitySSGIURP、MIT）の移植は採らない。URP のレンダラー機能と Volume を足す必要があり、フォワード描画では GBuffer の表面データを要る。キャラのシェーダー `MyURP/MyURPShader` に GBuffer のパスは無い
- CORTAO の流用は採らない。可視性のビット列は出すが色を拾わず、色を拾うには原本のヘッダーを書き換えることになる

## Global Constraints

- 既存の XML の要素名と値の意味を変えない。新しい要素 `globalIllumination` を足すだけで、無い XML では OFF のまま今までどおりに動く
- 有効なエフェクトが 0 のフレームは描画パスを積まない。GI が OFF のときは何も確保しない
- 逆コンパイル結果をソースに取り込まない。シェーダーは論文の式から自前で書き、`THIRD-PARTY-NOTICES.md` の `crcposteffects` の行に出典（論文）を書く
- GI を使えないとき（シェーダーが無い・`isSupported` が false、`ARGBHalf` か `ARGBFloat` の RT が非対応、カメラが平行投影）は、そのフレームを素通しにする。理由は種類ごとに 1 回だけログに出す
- 関数・クラスの中のコメントは「却下した案は採らない。採ると起きる問題」の形だけ。コメントとログは日本語
- git worktree を使わない。`main` で直接作業し、Unit ごとにコミットする。`git push` はしない

## データの形

```csharp
public class GlobalIlluminationSetting
{
    public bool enabled = false;
    public GlobalIlluminationEffect.Quality quality = GlobalIlluminationEffect.Quality.Medium;   // XmlType("GlobalIlluminationQuality") { Low, Medium, High }
    public bool halfResolution = true;
    public float intensity = GlobalIlluminationParameters.DefaultIntensity;       // 1（一様な光に囲まれた面が受ける量を 1 とする倍率）
    public float radius = GlobalIlluminationParameters.DefaultRadius;             // 5（m）
    public GlobalIlluminationEffect.CompositeMode compositeMode = GlobalIlluminationEffect.CompositeMode.ReceiverTint;   // XmlType("GlobalIlluminationCompositeMode") { ReceiverTint, Additive }
    public float darkSuppression = GlobalIlluminationParameters.DefaultDarkSuppression;   // 1（暗い面を抑える強さ。0 で抑えない）
    public bool excludeCharacters = false;
}
```

- 品質の enum は連番（0〜2）にし、スライス数と歩数は別の表で引く（`GlobalIlluminationParameters.SampleCountOf`。Low 4×4、Medium 4×8、High 8×8）。コンボの位置と enum の値をずらさないため
- XML は UI を通らずに読めるので、描画時に値を収める: 強度 0〜4、半径 0.1〜20、暗い面を抑える強さ 0〜1。NaN・無限大は既定値にする（`GlobalIlluminationParameters` の純粋関数で行い、テストする）
- 奥行きの厚み（0.5 m）・画面上の最大半径（uv 0.4）・ぼかしの半径（4）・色味の上限（2）・暗い面の基準（0.2）は試作の値で固定し、UI に出さない
- 収集の解像度は `GlobalIlluminationParameters.GatherSize(width, height, halfResolution)`（半解像度は 2 で割って切り捨て、1 以上。試作と同じ）。純粋関数にしてテストする
- 確認用のスイッチを `GlobalIlluminationEffect` に `internal static` で 2 つ持つ（`LegacyEffectHost.debugForceOpaqueInput` と同じ扱い。XML にも UI にも出さない。既定は false で、false のとき描画に影響しない）
  - `debugUniformSender`: 送り側の色を一様な 1 にする
  - `debugShowIndirect`: 合成の代わりに、強度と暗い面の式を掛ける前の間接光の値をそのまま出す（空は 0）

## Unit の順序と依存

| Unit | 内容 | 依存 | 触るファイル（主なもの） |
|---|---|---|---|
| 1 | 設定・パラメーター計算・プリセット | なし | 新規 `src/Effects/GlobalIlluminationSetting.cs`・`GlobalIlluminationEffect.Enums.cs`・`GlobalIlluminationParameters.cs`、`src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`tests/…/PresetXmlTests.cs`、新規 `tests/…/GlobalIlluminationParametersTests.cs`、テストの csproj（リンク） |
| 2 | シェーダーとバンドル | なし（1 と同じファイルは触らない） | 新規 `unity/Assets/Shaders/ScreenSpaceGiUrp.shader`（と `.meta`）、`assets/PostEffects/Shaders/crcposteffects` |
| 3 | エフェクト・コントローラー・登録・UI | 1・2 | 新規 `src/Effects/GlobalIlluminationEffect.cs`・`GlobalIlluminationController.cs`、`src/Manager/PostEffectManager.cs` |
| 4 | キャラに適用しない | 3 | `src/Effects/GlobalIlluminationEffect.cs`・`GlobalIlluminationController.cs`、`unity/Assets/Shaders/ScreenSpaceGiUrp.shader`、`assets/PostEffects/Shaders/crcposteffects` |
| 5 | 文書 | 3・4 とユーザーの判断 | `README.md`、`THIRD-PARTY-NOTICES.md`、`docs/crc-porting-notes.md`、`docs/progress.md`、`D:\CRC 3D 3\work\CRC3D3.Docs\docs\plugins\post-effects.md`（別リポジトリ） |

1 人の担当が 1 → 2 → 3 → 4 → 5 の順に進める（実機は 1 つしか無い）。

**ユーザーの判断を待つ所:** Unit 3 は見た目を変える。Unit 4 まで終えたら、3-a・3-c・3-e・3-l と Unit 4 の画像をユーザーに見せ、次の 3 つを決めてもらう。決まるまで Unit 5 とリリースへ進まない。

1. 強度と「暗い面を抑える」の既定値（計画の値は 1 と 1）
2. 「キャラに適用しない」の既定値（計画の値は OFF）
3. 「未確認」と書いた場面（3-k・3-l で行けなかった所）を残したまま公開してよいか

## 実機確認の共通の条件（Unit 3・4）

- 場面: `D:\CRC 3D 3\SaveData\` で更新日時が最も新しいスロットをロードした屋内ラウンジ。1920×1080、レンダースケール 1.0、起動時プリセット「サンプルCRC」、プラグインのウィンドウは閉じる。ゲーム内でセーブしない
- 画素を比べる撮影の前に固定する: `Time.timeScale = 0`、カメラを動かす部品（`CameraMain`・`FPSCamera`）を止める、アンチエイリアスの手法は「ポストエフェクト」（TAA は前のフレームを混ぜるので、画素の一致には使わない）。変えた値は覚えておき、終わったら戻す
- 「差」は、同じ視点の 2 枚のスクリーンショット（PNG、8 bit）の、決めた矩形の RGB の平均の差（3 チャンネルの平均）。矩形の座標と視点（カメラの位置・向き）は `docs/progress.md` に書き、同じ矩形を全項目で使う
- 代表点: 黒いソファの正面、開けた床の中央、奥の壁と床の角、木の台、天井、キャラの顔
- 「間接光の値を読む」項目は、他のエフェクトを全部 OFF にし、`debugShowIndirect` を立てて撮る。このとき画面の値 ÷ 255 が間接光の値になる（URP のトーンマップは None）

## 性能の測り方（Unit 3・4）

- 場面と固定の条件は上と同じ（`timeScale` は 1 に戻して測る）
- 測るもの: `ProfilerRecorder` の `GPU Frame Time`。60 フレーム捨てた後の 400 フレーム平均（ms）。この場面は CPU が律速で、フレーム時間では差が見えない。値が 0 しか返らないときは、フレーム時間で代用せず、止めて報告する
- 作業前に、その時点の `main` の DLL で基準（GI OFF）を 5 回測り、中央値と幅（最大 − 最小）を `docs/progress.md` に書く。変更後も 5 回測る。合否は「変更後の中央値 − 基準の中央値」で見る
- レンダースケール 1.0 と 1.5（プラグインの既定。画素数が 2.25 倍）の両方で測る
- 不合格の線

  | 条件 | レンダースケール 1.0 | レンダースケール 1.5 |
  |---|---|---|
  | GI OFF | 基準の幅を超える差 | 基準の幅を超える差 |
  | 半解像度・Medium | +1.2 ms 超（試作 +0.6） | +2.7 ms 超 |
  | 全解像度・Medium | +3.0 ms 超（試作 +2.0） | +6.8 ms 超 |

## Unit 1: 設定・パラメーター計算・プリセット

- [x] 依存: なし
- [x] テストを先に書く
  - `globalIllumination` の無い XML は既定値（`enabled = false`）で読める。全項目を変えて往復すると値が残る
  - `GlobalIlluminationParameters`: 範囲外・NaN・無限大を収める。品質ごとのスライス数と歩数。`GatherSize` が奇数の大きさと 1 px で 0 を返さない
- [x] 実装: 上の「データの形」の設定・enum・純粋関数。`EffectSettings` と `PostEffectsPreset` に `globalIllumination` を足す
- [x] 見える結果: ビルド警告 0。テスト件数が `docs/progress.md` の件数 + 足した分になる
- [x] 検証（unit）: `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"` が通る
- [x] 検証（live）: n/a。この Unit の時点では設定を読む描画が無い
- [x] 検証（perf）: n/a。描画に入らない
- [x] コミット

## Unit 2: シェーダーとバンドル

- [x] 依存: なし
- [x] `ScreenSpaceGiUrp.shader` を書く。パスは色の前処理・法線と距離・収集・ぼかし・合成。`Properties` に `_MainTex` を置く。式と固定の条件は付録のとおり
  - 法線は付録と違い `_CameraDepthNormalsTexture` から読む（Architecture の 2）。向きは付録と同じ（カメラが −Z を向くビュー空間。`dot(n, p) > 0` なら反転）
  - `debugUniformSender`・`debugShowIndirect` に当たる float を 2 つ持つ
- [x] `tools/build-shaders.ps1` で `crcposteffects` を作り直し、`assets/PostEffects/Shaders/` ごとコミットする
- [x] 見える結果: スクリプトが「配置しました」で終わり、`unity/build.log` に `Shader error in` の行が無い
- [x] 検証（unit）: n/a。シェーダーに単体テストは無い。コンパイルの成否を上の結果で見る
- [x] 検証（live）: Unit 3 で行う（シェーダーだけでは実機に出ない）
- [x] 検証（perf）: Unit 3 で行う

## Unit 3: エフェクト・コントローラー・登録・UI

- [x] 依存: Unit 1・2
- [x] 作業前の基準値を測る（上の測り方）
- [x] `GlobalIlluminationEffect`: `MonoBehaviour`・`IDepthInputConsumer`（`DepthInput.DepthNormals`）。`[ImageEffectOpaque]` の `OnRenderImage` で Architecture の 1〜5 を `Graphics.Blit` でつなぐ。一時 RT は `try` / `finally` で必ず返す。`OnDisable` で材質を破棄する
- [x] `GlobalIlluminationController`: `EffectControllerBase<GlobalIlluminationEffect, GlobalIlluminationSetting>`。`ApplySetting`・`Capture`・`RestoreSetting` の 3 か所すべてに全項目を書く
- [x] UI（「間接光 (GI)」）: 品質（コンボ）・半解像度・強度・半径・合成（コンボ: 受け側の色味 / 加算）・暗い面を抑える（スライダー 0〜1）
- [x] `PostEffectManager`: `Init` の `EffectCategory.Fog` の `obscurance` の次に登録する（UI の並び）。`ComponentOrder` は `obscurance` の直前に入れる（描画は GI が先）
- [x] 見える結果: エフェクトの「フォグ・遮蔽」に「間接光 (GI)」が出て、ON にすると家具の付け根や日陰の面に照り返しが乗る
- [x] 検証（unit）: テストが通る。ビルド警告 0
- [x] 検証（live）: 下の 3-a〜3-l
- [x] （GI OFF は基準の幅を速い側へ超えた。場面の差とみなした。`docs/progress.md` の裁定）検証（perf）: 上の測り方と不合格の線
- [x] `docs/progress.md` を更新してコミット

**実機確認（合格の条件）**

- [x] 3-a 見た目: 同じ視点の OFF と ON（既定値）を撮る。奥の壁と床の角と木の台で、ON が OFF より明るい（差が 3/255 以上。試作は +9）。開けた床の中央は差が 1/255 以下。照り返しの帯が家具の輪郭に沿い、上下・左右の反転やずれが無い。設定タブの「法線の作り方」の 2 通りの両方で通る
- [x] 3-b 収集の式: `debugUniformSender` と `debugShowIndirect` を立て、全解像度・Medium で間接光の値を読む。開けた床の中央が 0.02 以下、奥の壁と床の角とソファの足元の床が 0.04〜0.25（試作は 0.077・0.097）、画面の最大が 1 未満（試作は 0.461）、空が 0。Low・High でも開けた床が 0.02 以下
- [x] 3-c 暗い面: 「暗い面を抑える」を 1 と 0 で撮る。黒いソファの正面は、1 のとき OFF との差が 2/255 以下で、0 のときより小さい。天井は 1 でも差が 2/255 以上残る（試作はソファ +1 / +5、天井 +3）
- [x] 3-d 強度 0 の画面が、GI OFF と画素単位で一致する（差の最大が 0）
- [x] 3-e 色移りと合成: 木の台（橙）のそばの床か壁で、`debugShowIndirect` の値が R > G > B の順になる（送り側の色が乗る）。その木の台を `forceRenderingOff` で消すと、同じ矩形の値が下がり、R と B の差が縮む。合成を「受け側の色味」と「加算」で撮り、色のある受け側（木の台）の矩形で 2 枚の RGB が一致しない（切り替えが効いている）。どちらも真っ白・真っ黒にならない
- [x] 3-f 品質 3 通り × 半解像度の ON / OFF の 6 通りで、例外・エラーログが出ない（`tail_log`）。半解像度の輪郭の段が 2 px を超えない
- [x] 3-g プリセットに保存して読み直すと、全項目の値が残る
- [x] 3-h 画面の大きさを 1280×720 に変えて戻す。レンダースケール 0.5 と 1.5 にする。どれも照り返しの位置がずれず、例外が出ない
- [x] 3-i 併用と動き
  - 環境遮蔽（CORTAO）と併用する。不透明の段のコンポーネントの並び（`_opaquePass.components`）が GI → 環境遮蔽の順。ソファの足元の床は、環境遮蔽 ON のほうが OFF より暗いまま
  - `timeScale` を 0 にしてカメラを止めた 2 フレームが画素単位で一致する（ノイズがフレームで変わらない）
  - `timeScale` を 1 に戻し、カメラを動かしながら 5 枚、動いているキャラが映る視点で 5 枚を続けて撮る。粒のちらつきや、キャラの輪郭の明るい縁が見えない。アンチエイリアスの手法 SMAA・TAA でも同じ
- [x] （`ARGBHalf`・`ARGBFloat` 非対応の経路は未確認）3-j 後始末と失敗の経路
  - GI を OFF にすると、他のエフェクトが全部 OFF のとき描画パスが積まれない（`ScriptableRenderer.m_ActiveRenderPassQueue` をリフレクションで読む）。画面が最初の OFF と画素単位で一致する
  - GI の ON / OFF を 20 回くり返した前後で、`Resources.FindObjectsOfTypeAll<RenderTexture>()` の数が増えない
  - eval でコンポーネントの `shader` を null にすると、画面が OFF と同じになり、例外が出ない。カメラの `orthographic` を true にすると素通しになり、ログが 1 回だけ出る。どちらも戻すと GI が戻る
  - 別の場面へ移ってメインカメラが替わった後も GI が効く（スロットのロードで確かめる）
  - `ARGBHalf`・`ARGBFloat` が非対応の環境は起こせないので、「未確認」と書く
- [x] 3-k 鏡が画面に映る場面へ行けるなら、鏡が映っていても GI が効き、例外が出ない。行けなければ「未確認」と `docs/progress.md` に書く
- [x] （記録のみ。合否なし）3-l 屋外の日なたと日陰の境（遊園地の回転木馬の下など）と、暗い場面（夜）へ行けるなら、OFF・ON（既定値）・「暗い面を抑える」0 の 3 枚ずつを撮る。合否は付けない（ユーザーが既定値を決める材料）。行けなかった場面は「未確認」と書く

## Unit 4: キャラに適用しない

- [x] 依存: Unit 3
- [x] `excludeCharacters`（既定 false）が true のとき、`OnPreCull` で `CharacterMask.Render(targetCamera, true)` を頼み、合成でマスクの立つ画素の間接光を 0 にする。UI は `DrawExcludeCharactersToggle`
  - 第 2 引数（遮蔽物込み）を true にする。false だと、家具の後ろにいるキャラの形で、手前の家具の間接光まで消える（`CharacterMaskPass` が背景の深度を描かない）
  - マスクが無いフレーム（`CharacterMask.texture` が null）は、消さずに合成する
- [x] 見える結果: トグルを ON にすると、キャラの見えている画素だけが GI OFF と同じ色に戻る
- [x] 検証（unit）: プリセットの往復のテストに `excludeCharacters` が入っている（Unit 1 で書いた分が通る）
- [x] 検証（live）
  - 4-a キャラが映る視点で、トグル ON のときキャラの代表点 3 点（顔・服・脚）が GI OFF と同じ値、キャラの足元の床は GI ON（トグル OFF）と同じ値
  - 4-b 家具に体の一部が隠れたキャラ（ソファに座ったキャラを、ソファの背の側から見る）で、キャラを隠している家具の画素は、トグル ON と OFF で同じ値
  - 4-c 環境遮蔽・ディフュージョンなど、マスクを頼む他のエフェクトを全部 OFF にして、GI のトグル OFF のときマスクの描画が走らない（`CharacterMask` の要求が無い）
  - 4-d 環境遮蔽の「キャラに適用しない」が ON のまま GI のトグルを ON / OFF しても、環境遮蔽がキャラに乗らないまま
- [x] （1.5 のトグル OFF は基準の幅を 0.011 ms 超えた。GI OFF も再起動の前後で同じだけ動いたので場面の差とみなした。`docs/progress.md` の裁定）検証（perf）: トグル OFF で Unit 3 の値から基準の幅を超える差が無い。トグル ON の増分を、他にマスクを頼むエフェクトがある場合と無い場合に分けて記録する（合否は付けない）
- [x] コミット

## Unit 5: 文書

- [x] 依存: Unit 3・4 と、「ユーザーの判断を待つ所」の 3 つが決まっていること。既定値が変わったら、その変更を先にコミットする
- [x] （「法線の作り方」は値を書き換えないので、文はレンダースケールとアンチエイリアスの手法の 2 つに掛けた。見出しも直した。`docs/progress.md` の裁定）`README.md` の「URP の機能を使う設定」の節に、間接光 (GI) の説明を足す（何が起きるか、既定値、負荷、時間方向の蓄積をしないこと、画面に映っていない面の光は拾えないこと）。節の末尾の「どれも URP アセットやカメラの値を書き換えます」が GI に掛からないよう、その文を当てはまる 3 つの設定の説明に直す
- [x] `THIRD-PARTY-NOTICES.md` の `crcposteffects` の行に、GI のシェーダーが自前で、手法の出典が上の論文であることを書く
- [x] `docs/crc-porting-notes.md` に、試作と実機確認で分かった事実を書く（`RGB111110Float` への書き戻しの丸め、`_MainTex` の結び付け、射影の向き）
- [x] `D:\CRC 3D 3\work\CRC3D3.Docs\docs\plugins\post-effects.md` の「フォグ・遮蔽」の行と設定の説明に足し、そのリポジトリでコミットする
- [x] `docs/progress.md` を更新してコミット
- [x] 検証: `docs-review` スキルを通す。unit・live・perf は n/a（文書だけ）

## やらないこと

- 時間方向の蓄積（動きベクトルが揃わない）
- 画面の外・裏側からの光（画面空間の手法の限界）
- 「水に適用しない」。水で破綻が見つかったら別の計画で足す
- 同梱プリセット「サンプルCRC」への追加。ユーザーが決める（2026-12-05 にユーザーの依頼で GI を ON にした。この計画の外の変更）

## Review Focus

1. 収集の角度の式と重みが付録と同じで、一様な入力で 3-b の値になること
2. 強度 0・OFF のときに画面が 1 画素も変わらないこと（`RGB111110Float` の丸めで暗くならない）
3. 一時 RT が例外の経路でも返ること。GI が OFF のフレームに何も確保しないこと

## 付録: 試作で確かめた式と条件

試作（このプラグインのために書いた自前のコード）で実機確認した形。変数名とパスの分け方は実装者が決めてよい。**式・符号・下の固定の条件は変えない。**

固定の条件:

- 射影: `gpuProj = GL.GetGPUProjectionMatrix(camera.projectionMatrix, false)`。`_ProjParams = (gpuProj.m00, gpuProj.m11, gpuProj.m02, gpuProj.m12)`
- 距離 `z` はビュー空間の −Z（正の値）。原点からの長さではない。空は 10000 を入れ、`z >= 5000` を空とみなす
- `texel` は収集の RT の 1 画素（`1 / 収集の幅, 1 / 収集の高さ`）。全解像度の 1 画素ではない
- 色の RT は全解像度・ミップ 6 段・トリリニア。法線と距離・収集・ぼかしの RT は収集の解像度・ポイント
- ノイズは画素の座標だけで決める（フレームで変えない）。スライスの向きは 4×4 の Bayer、歩幅は IGN
- 空の標本は光を足さないが、セクターは埋める（下のコードの `occ |= mask` は空でも通る）。空の画素は収集せず 0 を返す

```hlsl
// z は正の距離。ビュー空間は -Z 向き、uv の y は上
float3 ViewPos(float2 uv, float z)
{
    float2 ndc = uv * 2.0 - 1.0;
    return float3((ndc.x + _ProjParams.z) * z / _ProjParams.x, (ndc.y + _ProjParams.w) * z / _ProjParams.y, -z);
}

float Bayer4(float2 pix)
{
    uint2 p = uint2(pix) & 3;
    static const float b[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    return (b[p.y * 4 + p.x] + 0.5) / 16.0;
}

float IGN(float2 pix)
{
    return frac(52.9829189 * frac(dot(pix, float2(0.06711056, 0.00583715))));
}

// 視線からの角度 th までの cos(th - n)·|sin th| の積分（GTAO と同じ式）
float CumCos(float th, float n)
{
    float a = (cos(n) + 2.0 * th * sin(n) - cos(2.0 * th - n)) * 0.25;
    return th >= 0 ? a : -a;
}

// ---- 収集。P・N はビュー空間の位置と法線（法線はカメラ側を向く）、V = normalize(-P)
// _NDTex は xyz = 法線、w = 距離。pix = uv * 収集の解像度
float2 radiusUV = 0.5 * radius * _ProjParams.xy / z;
radiusUV *= min(1.0, maxScreenRadius / max(radiusUV.x, radiusUV.y));   // maxScreenRadius = 0.4
float noiseA = Bayer4(pix);
float noiseB = IGN(pix);
float3 gi = 0;
for (uint s = 0; s < slices; s++)
{
    float phi = PI * (s + noiseA) / slices;
    float2 omega = float2(cos(phi), sin(phi));
    float3 dir = float3(omega, 0);
    float3 orthoDir = dir - dot(dir, V) * V;
    float3 axis = normalize(cross(dir, V));
    float3 projN = N - axis * dot(N, axis);
    float projLen = max(length(projN), 1e-4);
    float n = sign(dot(orthoDir, projN)) * acos(saturate(dot(projN, V) / projLen));
    float cLo = CumCos(n - HALF_PI, n);
    float cHi = CumCos(n + HALF_PI, n);
    float sliceW = projLen * (cHi - cLo);
    uint occ = 0;
    for (int side = 0; side < 2; side++)
    {
        float sd = side == 0 ? 1.0 : -1.0;
        for (uint k = 0; k < steps; k++)
        {
            float t = (k + noiseB) / steps;
            t = t * t;
            float2 off = omega * (radiusUV * t + texel * (k + 1));
            float2 suv = uv + sd * off;
            if (any(suv < 0) || any(suv > 1)) break;
            float4 snd = tex2Dlod(_NDTex, float4(suv, 0, 0));
            float3 dF = ViewPos(suv, snd.w) - P;
            float3 dB = dF - V * thickness;                              // thickness = 0.5
            float2 fb = sd * acos(clamp(float2(dot(normalize(dF), V), dot(normalize(dB), V)), -1, 1));
            float2 cl = clamp(fb, n - HALF_PI, n + HALF_PI);
            fb = saturate((float2(CumCos(cl.x, n), CumCos(cl.y, n)) - cLo) / max(cHi - cLo, 1e-4));
            float2 mm = float2(min(fb.x, fb.y), max(fb.x, fb.y));
            uint startBit = min((uint)(mm.x * 32.0), 31u);
            uint cnt = (uint)max(0.0, ceil((mm.y - mm.x) * 32.0));
            uint mask = cnt > 0 ? (cnt >= 32 ? 0xFFFFFFFFu : ((1u << cnt) - 1u)) << startBit : 0u;
            uint newBits = mask & ~occ;
            if (newBits != 0 && snd.w < 5000.0)
            {
                float3 ld = normalize(dF);
                float facing = saturate(dot(snd.xyz, -ld));
                float lod = log2(max(1.0, length(off / texel) / steps));
                gi += countbits(newBits) / 32.0 * 色のRT(suv, lod) * sliceW * facing;
            }
            occ |= mask;
        }
    }
}
gi = saturate(gi / slices);   // 出力は (gi, z)

// ---- ぼかし（横、縦の順に 1 回ずつ。R = 4、dirTexel は収集の 1 画素 × 向き）
// c = 中心の (gi, z)、cn = 中心の法線。中心が空ならそのまま返す
float3 sum = c.rgb;
float wsum = 1;
for (int k = -R; k <= R; k++)
{
    if (k == 0) continue;
    float4 sm = 収集のRT(uv + dirTexel * k);
    float3 sn = _NDTex(uv + dirTexel * k).xyz;
    float sigma = R * 0.6 + 0.5;
    float w = exp(-(k * k) / (2.0 * sigma * sigma))
            * exp(-abs(sm.a - c.a) / (c.a * 0.02 + 0.01))
            * pow(saturate(dot(cn, sn)), 16);
    sum += sm.rgb * w;
    wsum += w;
}
// 出力は (sum / wsum, c.a)

// ---- 合成。src は入力そのまま（ガンマ）、c = pow(src, 2.2)、z は全解像度の深度から求めた距離。空は src を返す
// 収集の RT を、距離で重みづけした 4 点で広げる
float2 lp = uv / texel - 0.5;
float2 f = frac(lp);
float2 base = (floor(lp) + 0.5) * texel;
float3 acc = 0;
float wacc = 0;
for (int k = 0; k < 4; k++)
{
    float2 o = float2(k & 1, k >> 1);
    float4 sm = 収集のRT(base + o * texel);
    float bw = (o.x > 0 ? f.x : 1 - f.x) * (o.y > 0 ? f.y : 1 - f.y);
    float w = sm.a >= 5000.0 ? 0 : bw / (1e-3 + abs(sm.a - z) / z);
    acc += sm.rgb * w;
    wacc += w;
}
float3 gi = wacc > 1e-6 ? acc / wacc : 0;
gi *= intensity;
gi *= lerp(1.0, saturate(max(c.r, max(c.g, c.b)) / 0.2), darkSuppression);
float3 tint = 受け側の色味 ? min(c / max(dot(c, float3(0.2126, 0.7152, 0.0722)), 1e-3), 2.0) : 1.0;
float3 result = max(pow(c + gi * tint, 1.0 / 2.2), src);
```

## レビュー却下メモ

plan-review（`codex-review`、gpt-6.1-sol / medium）の指摘は 11 件（🔴 1、🟡 10）で、すべて取り込んだ。形を変えて取り込んだものだけ書く。

- 非対応の RT 形式での素通しを実機で確かめる — 実機で起こせないので、3-j に「未確認」と書く形にした（レビューもそれで足りるとした）
- 本実装でも一様な入力の数値を確かめる — 確認用のスイッチ 2 つ（`debugUniformSender`・`debugShowIndirect`）を `internal static` で足して 3-b で読む形にした。スクリーンショットだけでは、末尾の 0〜1 への収めが重みの誤りを隠す
- 半解像度の拡大 — 試作の合成は距離で重みづけした 4 点の拡大を既に使っていた（計画の初版が「やらないこと」に入れていたのは誤り）。付録に式を写し、「やらないこと」から外した
