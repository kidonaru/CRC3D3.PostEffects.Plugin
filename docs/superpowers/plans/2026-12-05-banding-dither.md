# 階調の段差（バンディング）を抑える Implementation Plan

**Goal:** 空のグラデーションに出る階調の段差を消す。原因は 2 つあり、両方を入れて初めて消える（2026-12-05 の実測）。

1. ゲームの色バッファの精度を上げる。URP アセットの `hdrColorBufferPrecision` を、プラグインが有効な間だけ `_64Bits` にする
2. ポスト処理の最後でディザを掛ける。各チャンネルに ±1/255 の三角分布ノイズを足す

どちらも新しい疑似エフェクト「階調の段差を抑える」（`EffectCategory.Other`、XML 要素 `banding`）の 2 つの項目として入れる。

**Tech Stack:** C# (netstandard2.1, BepInEx 5)、URP 14 (Unity 2022.3.62)、HLSL（`crcposteffects`、`tools/build-shaders.ps1`）、xunit。

## 試作で確かめたこと（2026-12-05、実機、遊園地のフィールド、1920×1080、`Time.timeScale = 0`）

空の 1 列（250px）について、8bit の値が変わる段の幅と段の大きさを測った。画像は
`C:\Users\kidon\AppData\Local\Temp\claude\8d63b0ec0a35520b\21c1be66-87c0-4ea2-9cb3-36f90eae0844\scratchpad\`
にあり、捨ててよい。

| 条件 | 青の段 | 段の幅（青） | 見た目 |
|---|---|---|---|
| 32bit（今）、プラグイン OFF | 2 ずつ | 約 83px | 段が見える。原因はゲーム側にある |
| 64bit、プラグイン OFF | 1 ずつ | 約 42px | 段は半分の幅になるが、まだ見える |
| 64bit + URP のカメラの `dithering` | 1 ずつ | 4.6px | ノイズが弱く、帯がはっきり残る |
| 32bit + NoiseAndGrain（`intensityMultiplier` 0.04） | 2 ずつ | 3.6px | 青の帯が残る。後段の 32bit が丸め直す |
| 64bit + NoiseAndGrain（同じ値） | 1 ずつ | 2.6px | 緑は滑らか。青はノイズが足りず、少し残る |

- 空はゲームのシェーダー `Skybox/MyURP/MyURPSkyboxCustom` が `_TopColor`→`_EquatorColor` を計算で塗る。テクスチャの圧縮は関係しない
- R11G11B10 の青は仮数が 5bit なので、0.25〜0.5 の範囲では 1/128（8bit で 2 段）刻みになる。空を描いた時点で丸められるので、後ろのディザでは戻らない
- 色空間は Gamma。シェーダーの値がそのまま画面の 8bit 値になるので、ディザの振幅は 1/255 で決めればよい
- **64bit にすると、ブルーム（`BloomEffect`）の合成が変わる**。`IsHdr` の Auto が `ARGBHalf` を HDR と判定して加算合成になり、空の青が 127 で頭打ちになる。`hdr = Off` に固定すると、32bit のときと同じ見た目に戻った
- ゲーム本体（`Assembly-CSharp.dll`）は `hdrColorBufferPrecision` も `supportsHDR` も書かない
- 色バッファの形式はプラグインのほかの前提とも関わる。`DepthOfFieldScatter`・`MotionBlur` のコメントは RGB111110Float を前提にしている。R11G11B10 にはアルファが無く、64bit にはある。アルファを読むエフェクトの挙動が変わりうる

## Global Constraints

- 既存の XML の要素名と値の意味を変えない。`banding` 要素が無い XML では今までどおりに動く（OFF）
- URP アセットの値は `OverrideTarget` / `ValueOverride` で書き、元へ戻す。エフェクト OFF・`pluginEnabled = false`・プラグインの後始末のどれでも戻し、ファイルには書かない（レンダースケールと同じ）
- 有効なエフェクトが 0 のフレームはカメラ設定も URP アセットも触らない
- 関数・クラスの中のコメントは「却下した案は採らない。採ると起きる問題」の形だけにする
- 逆コンパイル結果をソースに取り込まない
- git worktree を使わない。`main` で直接作業し、Unit ごとにコミットする。`git push` はしない
- 実機確認の基準の場面: 遊園地のフィールドで、空が画面の上半分を占める視点にする。`Time.timeScale = 0`、`CameraMain`・`UltimateOrbitCamera` を止め、プリセット「サンプルCRC」を使い、プラグインのウィンドウは閉じる。ロードするスロットと視点（位置・回転・FOV）は Unit 1 で決めて `docs/progress.md` に書き、以降の Unit も同じ視点で撮る
- 段差の計測は Unit 1 で作る `tools/banding-metrics.py` で行う。指標の定義は次のとおりに固定する（値はすべて 0〜255 の 8bit 値で表す）
  - **mean run**: 矩形の中の各列で、縦に同じ値が続く長さ（px）の平均を取り、それを全列で平均した値。チャンネルごとに出す
  - **最大ジャンプ**: 矩形の各行の平均値を縦に並べたプロファイルで、隣り合う行の差の絶対値の最大。チャンネルごとに出す
  - **画素の差**: 2 枚の同じ位置の画素で、R・G・B の差の絶対値の最大を、その画素の差とする。「差あり画素」はこれが 2 を超える画素
  - **黒・白の画素**: R・G・B すべてが 0 の画素・すべてが 255 の画素。変化率の分母は画面の全画素数（1920×1080）
- 性能の測り方（U3・U5 共通）: 1920×1080・ウィンドウで、`vSyncCount = 0`・`targetFrameRate = -1` にする。120 フレームを捨ててから、600 フレームの `Time.unscaledDeltaTime` の中央値を取る。これを 3 回繰り返し、3 回の中央値を結果とする。基準値の 3 回の幅（最大 − 最小）も記録し、比べる差が幅より小さければ「差なし」とする。測り終えたら `vSyncCount`・`targetFrameRate` を元の値へ戻す

## Unit の順序と依存

```
U1 計測の道具と 64bit の影響の洗い出し ── U2 64bit で変わるエフェクトの修正 ── U3 精度の上書き ──┐
                                                                                        ├─ U5 ディザのエフェクト ── U6 文書とサンプル
U4 ディザのシェーダー（バンドル） ──────────────────────────────────────────────────────────────┘
```

- U1 → U2 → U3 は直列。U2 は U1 の洗い出しの結果だけを直す。U3 は U2 が入るまで 64bit を書かない
- U4 は U1〜U3 と独立（`unity/Assets/Shaders/` と `assets/PostEffects/Shaders/crcposteffects` だけを触る）。ただしバンドルを作るのは 1 か所なので、ほかの Unit と同時にバンドルを作らない
- U5 は U3 と U4 の両方を待つ。理由は 32bit のままではディザが丸め直されて効かないこと（試作の 4 行目）
- U6 は U5 を待つ。サンプルのプリセットに入れるかどうかはユーザーの判断で決める（review-gated）

| Unit | 触ってよいファイル |
|---|---|
| U1 | `tools/banding-metrics.py`（新規）、`tools/precision-audit.md`（新規。eval の手順と C# の断片）、`docs/progress.md` |
| U2 | U1 で見つかったエフェクトのソース（少なくとも `src/StandardAssets/BloomEffect.cs`）、対応するテスト |
| U3 | `src/Effects/BandingSetting.cs`・`BandingPlan.cs`・`BandingController.cs`（新規）、`src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/PresetXml.cs`（要るなら）、`src/Manager/PostEffectManager.cs`、`tests/.../BandingPlanTests.cs`（新規）、`tests/.../PresetXmlTests.cs`、`tests/CRC3D3.PostEffects.Plugin.Tests/CRC3D3.PostEffects.Plugin.Tests.csproj`（テストは本体のソースを明示的にリンクするので、`BandingPlan.cs` のリンクを足す） |
| U4 | `unity/Assets/Shaders/DitherUrp.shader`（新規）、`assets/PostEffects/Shaders/crcposteffects`（ビルドの成果物） |
| U5 | `src/Effects/DitherEffect.cs`（新規）、`src/Rendering/IFinalEffect.cs`（新規）、`src/Effects/BandingController.cs`、`src/Rendering/EffectChainPlanner.cs`、`tests/.../EffectChainPlannerTests.cs`、`tests/.../BandingPlanTests.cs`、テストの `.csproj`（`IFinalEffect.cs` のリンク） |
| U6 | `README.md`、`docs/crc-porting-notes.md`、`THIRD-PARTY-NOTICES.md`（出典が要るなら）、`assets/` のサンプルプリセット（ユーザーが決めた場合だけ）、`docs/progress.md` |

---

## U1 計測の道具と 64bit の影響の洗い出し

- [ ] 依存: なし
- [ ] 触るファイル: `tools/banding-metrics.py`、`tools/precision-audit.md`、`docs/progress.md`
- [ ] 作るもの:
  - `banding-metrics.py <png> [--rect x,y,w,h]`。Global Constraints の定義どおりに、G・B の mean run と最大ジャンプを 1 行で出す。2 枚を渡すと、画素の差の最大値・差あり画素の数・黒と白の画素の数の差も出す
  - `precision-audit.md`。eval_csharp で回す C# の断片を載せる。断片はリポジトリのコードに入れず、文書に置く
    - 対象は Effects に登録された各エフェクト。1 つずつ ON にし、サンプルCRC の値を使う。その値が無ければ既定値を使う。32bit と 64bit で `ScreenCapture.CaptureScreenshot` を撮る。フレームを待つのはコルーチンで行う
    - 次の設定と経路も 1 行ずつ足す: ブルームのキャラ・背景の分離、`DepthOfFieldScatter` の通常描画と DX11 の分岐、アルファを読み書きするエフェクト（洗い出しは `Shaders` と `src` で `.a` と `ColorMask` を検索して行う）。既定値では効果がほぼ無いエフェクトは、効果が見える値に上げて撮る
    - **決定的でないエフェクトの扱い**: `NoiseAndGrain`（描画ごとに `Random.value`）・`DigitalGlitchEffect`（フレーム番号・乱数・履歴）・`AnalogGlitchEffect`・`MotionBlur`（蓄積）など、乱数・フレーム番号・履歴を使うものを先に洗い出す。これらは同じ精度で 3 回撮り、自然な変動（3 枚の中の画素の差の最大値と差あり画素の数）を測る。64bit との差がこの変動の範囲を超えたときだけ「差あり」とする。`MotionBlur` は ON にしてから 60 フレーム待って撮り、32bit と 64bit で待つフレーム数をそろえる
  - 基準の場面（スロット・視点）を決めて `docs/progress.md` に書く
- [ ] 見える結果: エフェクトと経路ごとに「決定的か・自然な変動・32bit と 64bit の画素の差の最大値・差あり画素の数」を並べた表を `docs/progress.md` に書く
- [ ] 検証:
  - unit: `banding-metrics.py` を合成した画像で確かめる。一様な画像では mean run が矩形の高さ、最大ジャンプが 0 になる。8px ごとに 1 段上がる縦の階段では mean run が 8、最大ジャンプが 1 になる。1 画素だけ 3 変えた 2 枚では差あり画素が 1 になる。試作の 2 枚（32bit 素・64bit 素）では、B の mean run が 32bit で 64bit の 1.5 倍以上になる
  - live: 決定的なエフェクトだけを ON にした状態で 32bit を 2 回撮り、差の最大値が 0 になる（撮影が決定的であることの確認）。そのうえで表を作る。ブルームが「差あり」として出る（既知の差を道具が拾えることの確認）
  - perf: n/a（計測のみ）

## U2 64bit で変わるエフェクトの修正

- [ ] 依存: U1
- [ ] 触るファイル: U1 の表で「差あり」と出たエフェクトのソース。少なくとも `src/StandardAssets/BloomEffect.cs`
- [ ] 作るもの:
  - `BloomEffect.IsHdr` の Auto は、CRC では常に HDR に数えない。CRC のブルームの入力は、どの経路でもカメラの色バッファと同じ形式（`LegacyEffectPass` の `cameraTargetDescriptor`、`SeparatedBloom` の `source.format`）なので、今の 32bit での判定結果（LDR）は変わらない。`hdr = On` を選んだときは今までどおり HDR として扱う
  - これは CRC 版の Auto の意味を「入力の形式で決める」から「CRC では LDR」へ変える変更として扱う。互換の範囲: ゲームも既存のプラグインも `hdrColorBufferPrecision` を書かないので、既存の XML で入力が 64bit になることは今までなかった。だから既存の XML の見た目は変わらない。Auto の意味は README（U6）とコードの宣言の説明に書く。ほかの MOD が URP アセットを 64bit にしていた環境では見た目が変わる（Screen 合成のまま）。これは「CRC の色は LDR として作られている」ことに合わせた正しい動作とする
  - 表のほかの「差あり」は、64bit で起きる差が直すべきものか、精度が上がったことによる正しい差かを 1 つずつ判定する。直すべきものだけを直す。判定の理由を表に足す
- [ ] 見える結果: 64bit（eval で手で切り替え）でサンプルCRC の空の青が頭打ちにならず、32bit と同じ見た目になる
- [ ] 検証:
  - unit: Auto の判定を Unity に依存しない関数にできるなら、テストを足す（ARGBHalf・RGB111110Float のどちらでも Auto は false、On は true）。できなければ、テストは足さない理由を progress に書く
  - live: U1 の監査をもう一度回す。直した各エフェクトで、差あり画素が自然な変動の範囲に収まる。見るのは画面全体で、空だけでなく、直した処理が出る物体（ブルームならキャラと明るい物体、輪郭）も含める。決定的なエフェクトの 32bit の画像は、修正の前後で画素単位で一致する（今の見た目を変えていないこと）
  - perf: n/a（合成の分岐を変えるだけ）

## U3 精度の上書き（「階調の段差を抑える」の 1 つ目の項目）

- [ ] 依存: U2
- [ ] 触るファイル: 上の表の U3 の行
- [ ] 作るもの:
  - `BandingSetting { bool enabled = false; bool highPrecision = true; bool dither = true; }`。`EffectSettings.banding` と `PostEffectsPreset.banding` に足す
  - `BandingPlan.From(setting, enabled)` は純粋な関数で、`ownsPrecision`（enabled && highPrecision）と `dither`（enabled && dither）を返す
  - `BandingController` は `RenderScaleController` と同じ形にする。`OverrideTarget<UniversalRenderPipelineAsset>` の 1 項目として `hdrColorBufferPrecision` を持ち、`ownsPrecision` なら `_64Bits` を `Apply` し、そうでなければ `Release` する。`supportsHDR` が false の URP アセットでは所有しない（色バッファが 8bit なので効かない）
  - UI: 「精度を上げる (64bit)」と「ディザ」のチェックボックス。ディザの項目は U5 まで描かない
  - `PostEffectManager` の `EffectCategory.Other` に、`renderScale` の次として登録する
- [ ] 見える結果: 「階調の段差を抑える」を ON にすると空の段の幅が半分になり、OFF にすると戻る
- [ ] 検証:
  - unit: `BandingPlanTests`（enabled / highPrecision / dither の組み合わせ）。`PresetXmlTests` に `banding` の往復と「要素が無い XML では OFF」を足す。テスト件数を `docs/progress.md` に書く
  - live:
    1. ON で `UniversalRenderPipeline.asset.hdrColorBufferPrecision` が `_64Bits` になる
    2. 基準の場面で、空の B の mean run が 32bit の値の 0.6 倍以下になる（試作は 83.3 → 41.7）
    3. 次の経路のどれでも、ON にする前の値（`_32Bits`）に戻る: エフェクト OFF、`pluginEnabled = false`、プリセットを「デフォルト」に切り替え、プラグインの後始末（`OnDestroy` を eval で呼ぶ）
    4. 元の値が `_64Bits` のとき（eval で先に書いておく）、ON → OFF の後も `_64Bits` のまま残る
    5. 所有中に外が値を書いたとき（eval で `_32Bits` を書く）、`ValueOverride` の契約どおり、OFF でその外の値が残る
    6. 所有中に `supportsHDR` を false にすると所有をやめて元の値へ戻り、true に戻すと再び所有する。所有中に `GraphicsSettings.renderPipelineAsset` を別のアセットへ替えたときと null にしたときは、`OverrideTarget` のテストで確かめる（実機では替えない）
    7. 戻した後の画像が、ON にする前と画素単位で一致する（決定的なエフェクトだけで撮る）
    8. サンプルCRC の他のエフェクトの見た目が、U2 のとおり変わらない
  - perf: Global Constraints の測り方で、先に trunk（ON にする前）を測り、`docs/progress.md` に書く。ON での増加が 0.5ms 以上なら不合格

## U4 ディザのシェーダー

- [ ] 依存: なし（U1〜U3 と並行してよい。バンドルを作るのは 1 回に 1 か所だけ）
- [ ] 触るファイル: `unity/Assets/Shaders/DitherUrp.shader`、`assets/PostEffects/Shaders/crcposteffects`
- [ ] 作るもの: シェーダー `Hidden/CRC3D3/Dither`（バンドル内の名前 `ditherurp`）を 1 パスで作る
  - 入力は `_MainTex`（ガンマのまま）。出力は rgb に三角分布のノイズ `(r1 + r2 − 1) / 255` を足した値。r1・r2 は画素座標の整数ハッシュから作る一様乱数で、チャンネルごとに別の種にする。アルファは素通しする
  - 0 と 1 の近く（1/255 以内）では振幅を値に比例して下げる。黒と白が書き込み時のクランプでずれ、平均が浮く・沈むのを防ぐ
  - ノイズはフレームで動かさない（静止画・スクリーンショットで毎回同じになる）。動かす案は U5 の実機で比べてから決める
  - `tools/build-shaders.ps1` でバンドルを作り直す
- [ ] 見える結果: バンドルに `ditherurp` が入る
- [ ] 検証:
  - unit: `build.log` に `DitherUrp` の警告・エラーが無い
  - live: 実機で `EffectShaders.GetShader(EffectShaders.CrcPostEffects, "DitherUrp")` が null でなく、`isSupported` が true。256×256 の `ARGBFloat` の RT に掛けて読み戻し、次をすべて満たす
    - 一様な灰色（0.5、アルファ 0.3）: 全画素の差が ±1/255 以内、各チャンネルの平均の差の絶対値が 0.05/255 以下、各チャンネルの標準偏差が 0.35/255〜0.45/255（三角分布の理論値は 0.41/255。素通しのシェーダーはここで落ちる）、R と B のノイズの相関係数の絶対値が 0.1 以下、アルファはすべて 0.3 のまま
    - 0 と 1: 出力も 0 と 1 のまま変わらない
    - 0.5/255: 標準偏差が一様な灰色のときの半分程度（0.15/255〜0.25/255）に下がり、出力に負の値が無い
  - perf: n/a（U5 で測る）

## U5 ディザのエフェクト（「階調の段差を抑える」の 2 つ目の項目）

- [ ] 依存: U3、U4
- [ ] 触るファイル: 上の表の U5 の行
- [ ] 作るもの:
  - `DitherEffect`（`MonoBehaviour`、`OnRenderImage`、ポスト処理後の段）は U4 のシェーダーで 1 回 Blit する
  - ポスト処理後の段の最後に必ず掛けるため、`EffectChainPlanner.Plan` は、印のインターフェース（`IFinalEffect`）を持つコンポーネントを、ほかの順序を保ったまま末尾へ回す。コンポーネントの追加順に頼る案は採らない。追加の順序はコントローラーの `Prepare` の順と、ゲーム既存のコンポーネントの有無で変わる
  - `BandingController` は `EffectControllerBase<DitherEffect, BandingSetting>` の形にし、コンポーネントの追加・無効化・故障の扱いは既存のエフェクトのコントローラーと同じ経路を通す。`dither` のときだけ `DitherEffect` を有効にする。UI の「ディザ」のチェックボックスを出す
  - シェーダーが読めない・`isSupported` が false のときは、`DitherEffect` は素通しで Blit する（例外を出さない）
- [ ] 見える結果: 「階調の段差を抑える」を ON にすると、空の帯が見えなくなる
- [ ] 検証:
  - unit: `EffectChainPlannerTests` に「`IFinalEffect` は入力の位置にかかわらず末尾、ほかは入力の順」を足す。`BandingPlanTests` に dither の組み合わせを足す
  - live:
    1. 基準の場面で、空の G・B の mean run がどちらも 4px 以下になる
    2. 横 100px 平均の縦プロファイルの最大ジャンプが、G・B とも 0.35 以下になる（試作の 64bit 素は G 0.53・B 0.54）
    3. G・B を強調した比較画像（試作の `compare2.png` と同じ作り）で、帯が見えない。ユーザーに見せて確認してもらう
    4. 黒（0）と白（255）の画素の数が、ディザの ON と OFF で 0.1% 以上変わらない
    5. ディザだけ ON・精度の上書き OFF のときも例外が出ない（効果は弱いが壊れない）
    6. コンポーネントの扱い: 「ディザ」だけ OFF、「階調の段差を抑える」ごと OFF、`pluginEnabled = false` のどれでも `DitherEffect.enabled` が false になり、ポスト処理後の段に積まれない。ディザが唯一の有効なエフェクトのときに OFF にすると、そのフレームから描画パスが積まれない。シェーダーをわざと null にして故障させてから戻し、再び ON にすると掛かる（`MarkFaulted` の後の再試行の経路）
    7. レンダースケール 1.5 と 0.75（FSR）: どちらも 1 と同じ合格条件（mean run 4px 以下、最大ジャンプ 0.35 以下）で測る。ディザはカメラの描画解像度の RT に掛かり、その後 URP の最後の Blit で画面の解像度へ縮小・拡大される。落ちたら、ディザを最後の Blit の後（画面の解像度）へ移す案を試作し、それでも落ちる倍率は「この倍率ではディザが弱まる」と README に書く範囲としてユーザーに判断を仰ぐ
    8. 実行中の `LegacyEffectPass` の順序をデバッグ出力で読み、ポスト処理後の段の最後が `DitherEffect` になっている
  - perf: Global Constraints の測り方で、U3 の後の値に対する増加が 0.3ms 以下

## U6 文書とサンプル

- [ ] 依存: U5
- [ ] 触るファイル: 上の表の U6 の行
- [ ] 作るもの:
  - README の「COM3D2 版に無い画質の設定」に「階調の段差を抑える」の節を足す。何が起きるか、2 つの項目、64bit での VRAM の増加、ブルームの Auto の扱いを書く
  - `docs/crc-porting-notes.md` に、CRC の色バッファの形式（R11G11B10、Gamma）と段差の原因を書く
  - サンプルCRC のプリセットで ON にするかはユーザーに聞く。決まった場合だけ変える
- [ ] 見える結果: 文書だけを読んで、設定の意味と副作用がわかる
- [ ] 検証:
  - unit: n/a
  - live: docs-review を通す
  - perf: n/a

## まだ確かめていないこと

- 64bit での VRAM の増加量（1080p で色バッファ 1 枚あたり約 8MB と推測。測っていない）
- U1 の監査の前なので、ブルーム以外に 64bit で見た目が変わるエフェクトがあるかはわからない
- ディザの後にレンダースケールの拡大や縮小（URP の最後の Blit）が掛かるとき、ディザがどこまで効くか
- ゲームの UI（uGUI）は最後の Blit の後に描かれるので、ディザは掛からない。UI のグラデーションに段があっても、この計画の範囲外とする

## レビュー却下メモ

plan-review（Codex）の指摘 R1・Y1〜Y8 はすべて取り込んだ。却下したものは無い。
