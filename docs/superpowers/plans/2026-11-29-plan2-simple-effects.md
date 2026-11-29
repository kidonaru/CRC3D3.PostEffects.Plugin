# CRC3D3.PostEffects.Plugin 計画 2: 残りの単純なエフェクトと旧 Standard Assets のクラス Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task（このワークスペースでは subagent-driven-development を使わない）. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 深度・法線・必須のキャラマスク・サブカメラ・`CameraEvent` のどれも使わないエフェクト 25 種を、GUI から ON/OFF でき、実機で破綻（真っ黒・上下反転・色化け・UI への漏れ）なく掛かる状態にする。

**Architecture:** 計画 1 の描画ホスト（`LegacyEffectHost` / `LegacyEffectPass`）にそのまま載せる。参照元に定義があるエフェクトは計画 1 と同じ手順で複製する。COM3D2 ではゲーム本体が持っていた旧 Standard Assets のクラス（10 種）は、Task 1 で決めた出典（Unity 配布の原本、または自前実装）からプラグイン内に持ち、シェーダーは同梱バンドルから取る。

**Tech Stack:** C#（`netstandard2.1`）、BepInEx 5.4.21、Unity 2022.3.62 / URP、xUnit（`net9.0`、ゲーム同梱の Unity モジュールを参照）、実機確認は MCP `crc3d3-devbridge`。

**Spec:** `docs/superpowers/specs/2026-11-29-postfx-port-design.md`（5.3(5)、6 の段階 3、7、8）。範囲と振り分けの規則は `docs/roadmap.md` の「計画 2」と「エフェクトの振り分け」。前提は `docs/crc-porting-notes.md`（特に冒頭の「計画 2 以降への申し送り」）と `docs/progress.md` の「裁定」。

## この計画のエフェクト（25 種）

`docs/roadmap.md` の規則で参照元 `PostEffectManager.Init` の全登録（49）を振り分けた結果のうち、計画 2 の分。残りの振り分けは Task 1 で `docs/progress.md` の「エフェクト一覧」へ書く。

| Task | エフェクト（`EffectSettings` の ID） | 出典 |
|---|---|---|
| 2 | `grayscale`、`contrast`、`fisheye`、`motionBlur`、`noiseAndGrain`、`tiltShiftHdr` | 旧 Standard Assets |
| 3 | `bloom`（旧 Standard Assets）、`cinematicBloom`、`filmicBloom`、`streak`、`diffusion` | 混在 |
| 4 | `colorCorrectionLut`、`tonemappingColorGrading`、`cinematicLensAberrations`、`filmicMedianFilter`、`filmicLetterBox`、`ramp` | 参照元 |
| 5 | `analogGlitch`、`digitalGlitch`、`halftone`、`kuwahara`、`radialBlur`、`screenOverlay`（旧 Standard Assets） | 混在 |
| 6 | `antialiasing`、`blur` | 旧 Standard Assets |

振り分けで迷ったものの扱い（Task 1 で「裁定」に書く）:
- `radialBlur`・`diffusion`・`filmicLetterBox`・`halftone`・`kuwahara`・`ramp` は `CharacterMask` を `excludeCharacters` が立ったときだけ使う（任意）→ 計画 2。トグルは計画 1 の `DrawExcludeCharactersToggle` で「（未対応）」表示
- `bloom`・`cinematicBloom`・`filmicBloom` のキャラ別ブルーム（`SeparatedBloomController` の分離部分）は計画 5。計画 2 では分離の設定を XML に残し、分離の GUI は操作不可・「（未対応）」で描く
- `colorCorrectionCurves`（深度モードあり）、`crease`、`depthOfField`、`globalFog`、`sunShafts` は深度を読む → 計画 3
- `filmicBokeh` は参照元がサブカメラと `RenderWithShader` を使うため、roadmap の機械的な優先順では計画 5 になる。設計書 5.3(4) が通常の深度テクスチャへ直す方針を示しているので、例外として計画 3 に置く
- `SeparatedBloomEffect` の型は controller の移植に要るので持つが、計画 2 では分離用のサブカメラ・RT・マテリアルを生成しない（分離が無効でも参照元 `Prepare` がコンポーネントを足す処理は、`CharacterMask.isAvailable` が false の間は通らない）

## Global Constraints

- 計画 1 の Global Constraints をすべて引き継ぐ（作業場所、参照元は読むだけ、名前空間、XML 互換、コメント規約、URP アセットを書き換えない、Releases へ公開しない、`restart-verify` での実機確認、コミットは `commit` スキル）
- ビルドは `dotnet build -p:GameDir="D:\CRC 3D 3"`、テスト実行は `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`。各 Task の終わりでビルド（エラー 0・警告 0）とテスト実行が通ること
- **逆コンパイル結果をソースとして取り込まない**。旧 Standard Assets のクラスは Task 1 で出典を確かめたものだけを複製し、出典を `THIRD-PARTY-NOTICES.md` に書く。確かめられないものは自前で書く（COM3D2.5 の逆コンパイル結果は、公開フィールド名を確かめる以外に使わない）
- エフェクト 1 種を足す手順（以下「エフェクトの複製手順」）:
  1. 参照元 `Effects/<名前>Controller.cs`（と参照元にあれば `<名前>Effect.cs`）を `src/Effects/` へ複製し、名前空間を `CRC3D3.PostEffects.Plugin` にする
  2. `*Setting` クラスは `src/Effects/<名前>Setting.cs` へ分ける（テストへリンクするため。計画 1 Task 7 の裁定）。`*Setting` が参照する型（入れ子の列挙型・`CurveData`・controller ファイル内の補助型など）は、MonoBehaviour や描画に依存しない独立ファイルへ分けてテストへリンクする。分けられない型（`VignettingEffect.cs` のように MonoBehaviour に入れ子のもの）は、そのファイルごとリンクする。リンクの追加はその Task の csproj 変更に含める
  3. `EffectSettings` と `PostEffectsPreset` にフィールドを 1 行ずつ足す（参照元と同じ名前・型・初期化子）
  4. `PostEffectManager.Init` に参照元と同じカテゴリで登録し、`ComponentOrder` に参照元と同じ相対順で ID を戻す
  5. `#if COM3D25` / `using X = PostEffects_Dummy.X` などのゲーム型への別名は外し、プラグイン内の型を使う
  6. 「キャラに適用しない」トグルは `DrawExcludeCharactersToggle` で描く
  7. ゲーム標準コンポーネント（COM3D2 の `CameraMain` が持っていた Bloom・ScreenOverlay など）に触る処理は外す。`gameEffectDisabled` は XML の項目だけ残して何もせず、`canDisableGameEffect => false`（計画 6 で CRC のレンダラー機能へ向け直す）
- シェーダーは `EffectShaders.GetShader(<バンドル>, <アセット名>)` で取る。`Shader.Find("Hidden/...")` は CRC で null になる（計画 1 Task 6 の裁定）。バンドルの中身は `docs/crc-porting-notes.md` の「同梱バンドルのシェーダー」（Task 1 で書く）を見る
- 画像（LUT・オーバーレイ・レンズダート・ランプ）の置き場所は `PluginUtils.UserDataPath\PostEffects\Images`（参照元 `TextureFileCache` の既定と同じ相対位置）
- 1 つの Task が抱えるエフェクトは 6 個まで（ロードマップの決まり）

## Review Focus

1. 画像ファイル（LUT・オーバーレイ・レンズダート）が無い・壊れている・読めない・パスが不正 → 例外が無く、エラーログは同じパスにつき 1 回。画像が必須のエフェクト（`colorCorrectionLut`・`screenOverlay`）は素通し、画像が任意の追加処理のエフェクト（`cinematicBloom`・`filmicBloom` のダート、`tonemappingColorGrading` の user LUT）はその処理だけを省いて掛かる。`TextureFileCache.GetOrLoad` の `File.ReadAllBytes` と `DrawPathField` のパス処理は、例外を捕まえて「読めなかった」扱いにする（参照元から変える点）（Task 3・4・5 の実機確認）
2. COM3D2 版プリセットの、この計画で移植したエフェクトの要素 → 値がそのまま読め、実行時の設定へ反映される（各 Task のテスト `SamplePresets_PortedEffectElements_RoundTrip` と `SamplePresets_PortedEffects_SurviveCaptureApply`）
3. 保存済みプリセットで `excludeCharacters` やブルーム分離が true → 例外が無く、全体へ掛かり、追加の一時 RT を取らない（x-g。対象は `excludeCharacters` を持つ全エフェクトと、分離を持つブルーム 3 種）
4. エフェクトの ON/OFF や画像の切り替えを繰り返す → `RenderTexture`・`Material`・`Texture2D`・`Texture3D` の数が増え続けない（各 Task の実機確認 x-d）
5. 必要なシェーダーがバンドルに無いエフェクト（`blur`）→ 例外を出さず、代わりの方法で掛かる。代わりの方法が XML の値の意味（モードの違い）を保てていなければ「ユーザーの判断待ち」に書かれている（Task 6）

---

## 各 Task 共通の実機確認

Task 2〜6 の実機確認は、次の手順をその Task のエフェクトについて行う（`restart-verify` で配備・再起動し、`D:\CRC 3D 3\SaveData\` で更新日時が最も新しいスロットをロード）。GUI のクリックはゲームに届かないので、ON/OFF と値の変更は eval で `PostEffectManager.instance.GetController(<ID>).effectEnabled` と `EffectSettings.instance.<ID>` を書き換えて行う。

- x-a: 最初に全エフェクト OFF で、基準のスクリーンショットとカメラ状態（`docs/crc-porting-notes.md` の「カメラの初期状態」の項目）を控える
- x-b: エフェクトを 1 つずつ ON → `screenshot` → OFF。真っ黒・上下反転・色化け・UI への漏れが無い。既定値で変化が見えないものは、値を一時的に強めて効くことを確かめ、既定値へ戻す
- x-c: `tail_log` にこの Task のエフェクト由来の例外が無い（スタックトレースに `CRC3D3.PostEffects.Plugin` か `COM3D2.MotionTimelineEditor` を含むものが無い）
- x-d: この Task のエフェクトをすべて ON/OFF する。1 回ごとに ON で数フレーム描画させ（`Time.frameCount` が進んだのを確かめてから OFF）、OFF の後も数フレーム待つ。1 回目の後（ウォームアップ）、10 回目の後、20 回目の後に `UnityEngine.Resources.FindObjectsOfTypeAll<T>().Length` を `RenderTexture`・`Material`・`Texture2D`・`Texture3D` について数え、10 回目と 20 回目が 1 回目の後から増えていない。eval 1 回の中で反転を繰り返さない（描画が走らない）
- x-e: 全エフェクト OFF に戻し、`LegacyEffectHost.lastEnqueuedFrame` が進まないこと、カメラ状態が x-a と全項目一致すること
- x-f: その Task のエフェクトを含む同梱サンプルプリセットを `PresetManager.instance.LoadPreset` で読み、例外が無く、画面に効いていること
- x-g: その Task のエフェクトのうち `excludeCharacters`（またはブルームの `separation.enabled`）を持つものをすべて true にして ON → 例外が無く全体に掛かり、`RenderTexture` の数が false のときと同じ。各 controller が `CharacterMask` へ正しい設定を渡していることを eval で確かめる
- x-h: 時間や履歴を使うエフェクト（`motionBlur`・`digitalGlitch`・`analogGlitch`・`tonemappingColorGrading` の eye adaptation）は、キャラが動いている場面で数秒おいて 2 枚以上撮り、変化が続くこと、OFF→ON の後も履歴が壊れていない（真っ黒・前の絵の焼き付きが無い）こと
- x-i: ダウンサンプル・反復回数を持つエフェクトは最大値にして ON → 例外が無く、幅か高さが 0 以下の RT を取らない。ゲームのウィンドウ解像度を変えた後（`UnityEngine.Screen.SetResolution`）も破綻しない。確かめたら元の解像度へ戻す

見た目の判断に迷ったもの（COM3D2.5 と明らかに違う、ガンマ + HDR で白飛びするなど）は、症状を `docs/crc-porting-notes.md` に書いて直す。直せなければ、そのエフェクトを `docs/progress.md` の「ユーザーの判断待ち」に書き、他を進める。

---

### Task 1: 振り分け表、同梱バンドルの一覧、旧 Standard Assets の出典

**Files:**
- Create: `THIRD-PARTY-NOTICES.md`
- Modify: `docs/progress.md`（「エフェクト一覧」の表）、`docs/crc-porting-notes.md`（「同梱バンドルのシェーダー」の節）

**Interfaces:**
- Produces: `docs/progress.md` の「エフェクト一覧」表（列: ID / 表示名 / 担当計画 / 状態。全 49 登録。ID の集合が参照元 `Init` の登録と一致することを確かめる。計画 1 の 5 種は「完了」）
- Produces: `docs/crc-porting-notes.md` の「同梱バンドルのシェーダー」（バンドルごとのアセット名とシェーダー名の対応）
- Produces: 旧 Standard Assets の 10 クラス（`GrayscaleEffect`、`ContrastEnhance`、`Fisheye`、`MotionBlur`、`NoiseAndGrain`、`TiltShiftHdr`、`BloomEffect`（COM3D2 の `Bloom`）、`ScreenOverlayEffect`（同 `ScreenOverlay`）、`AntialiasingAsPostEffect`、`BlurFx`（同 `Blur`））ごとの方針「原本を複製」か「自前実装」。`docs/progress.md` の「裁定」に 1 行ずつ書く。「原本を複製」にしたものは、要る基底クラス・属性・補助型（`PostEffectsBase` など）と、初期化の順序（現在の基底 controller は `component.enabled = true` の後に `ApplySetting` でシェーダーを渡す。原本の `OnEnable`／`Start` がそれより前にシェーダーを要求するなら、どう直すか）を併記する
- Produces: 計画 2 で使う同梱シェーダー（主に `imageeffects` バンドル）の出典・版・再配布条件・必要な表示。C# を自前実装にしてもシェーダーは同梱バンドルのものを使うので、C# とは別に確かめる

- [ ] **Step 1:** 参照元 `PostEffectManager.Init` の全登録（49）を `docs/roadmap.md` の規則で振り分け、表を書く。この計画の冒頭の表と「迷ったものの扱い」に合わせる。計画 3〜6 の分は、計画 3: `bokeh`・`cinematicDepthOfField`・`colorCorrectionCurves`・`crease`・`depthOfField`・`edgeDetect`・`filmicBokeh`・`globalFog`・`isoline`・`obscurance`・`stylisticFog`・`sunShafts`、計画 4: `paraffin`・`distanceFog`・`rimlight`、計画 5: `maidHide`・`outlineColor`・`lightShafts`、計画 6: `gameEffect`
- [ ] **Step 2:** 実機で 6 本のバンドルを `AssetBundle.LoadFromFile` → `LoadAllAssets<Shader>()` し、アセット名（`GetAllAssetNames` のファイル名部分）とシェーダー名・`isSupported` を表にして書く。読込済みで失敗するバンドル（`posteffects`）は `EffectShaders` 経由で取るか、参照元 `UnityProject/Assets/Shaders/*.shader` のファイル名から書く。読み終えたら `Unload(true)` する（プラグインが読んだものは解放しない）
- [ ] **Step 3:** 旧 Standard Assets の原本（Unity が配布した Standard Assets / Effects パッケージ）の入手元と再配布条件を調べる。調べるのは、(a) Unity Asset Store の「Standard Assets (for Unity 2018.4)」の配布条件、(b) Unity が GitHub 等でソースを公開しているか（ライセンス文の有無）。再配布してよいと書面で確認できたものだけを「原本を複製」にし、それ以外は「自前実装」にする。どちらにしたかと根拠（URL とライセンス名）を「裁定」に書く。同梱バンドルのシェーダー（`imageeffects` など）についても、元のシェーダーソースの取得元・版・再配布条件を同じように調べる。確かめられなかったシェーダーは、C# の自前実装で解決済みにせず「ユーザーの判断待ち」に書く（参照元が同じバンドルを公開配布している事実も併記する）。そのエフェクトの実装は止めずに進める
- [ ] **Step 4:** `THIRD-PARTY-NOTICES.md` を作る。同梱の `assets/PostEffects/License`（Kino・Cinematic Image Effects などの表記）を出典ごとに整理して転記し、Step 3 で「原本を複製」にしたものの表記を足す。MTEUtils（`src/MTEUtils/LICENSE`）と、AMD FidelityFX CAS を参考にした旨も載せる
- [ ] **Step 5:** ビルド → エラー 0。テスト実行 → 30 件 PASS
- [ ] **Step 6:** コミット（`docs: エフェクトの振り分けと旧 Standard Assets の出典を記録する`）

### Task 2: 旧 Standard Assets の単純な 6 種

**Files:**
- Create: `src/StandardAssets/GrayscaleEffect.cs`、`ContrastEnhance.cs`、`Fisheye.cs`、`MotionBlur.cs`、`NoiseAndGrain.cs`、`TiltShiftHdr.cs`（Task 1 の方針で、原本の複製か自前実装）
- Create: `src/Effects/` に `GrayscaleController.cs`・`ContrastController.cs`・`FisheyeController.cs`・`MotionBlurController.cs`・`NoiseAndGrainController.cs`・`TiltShiftHdrController.cs` と各 `*Setting.cs`
- Modify: `src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`
- Test: `tests/.../PresetXmlTests.cs`、`tests/.../CRC3D3.PostEffects.Plugin.Tests.csproj`

**Interfaces:**
- Consumes: Task 1 の方針。計画 1 の `EffectControllerBase<TComponent, TSetting>`、`EffectShaders`
- Produces（名前空間 `CRC3D3.PostEffects.Plugin`、`MonoBehaviour`、`OnRenderImage(RenderTexture, RenderTexture)` を持つ。公開フィールドは controller が読み書きするもの）:
  - `GrayscaleEffect`: `shader`、`rampOffset`（シェーダー `imageeffects/grayscaleeffect_shader`）
  - `ContrastEnhance`: `intensity`、`threshhold`、`blurSpread`、`separableBlurShader`、`contrastCompositeShader`
  - `Fisheye`: `strengthX`、`strengthY`、`fishEyeShader`
  - `MotionBlur`: `blurAmount`、`extraBlur`、`shader`
  - `NoiseAndGrain`: `generalIntensity`、`blackIntensity`、`whiteIntensity`、`midGrey`、`intensityMultiplier`、`softness`、`monochrome`、`monochromeTiling`、`tiling`、`tilingX`、`tilingY`、`tilingZ`、`noiseShader`、`noiseTexture`
  - `TiltShiftHdr`: `mode`、`quality`、`blurArea`、`maxBlurSize`、`downsample`、`tiltShiftShader`
  - 列挙型（`TiltShiftHdr.TiltShiftMode` など）の型名と値は、参照元の controller・`*Setting` が使っている名前に合わせる（XML の値の意味を変えないため）
- Produces（テスト）: `SamplePresets_PortedEffectElements_RoundTrip`（以後の Task でも使う）

- [ ] **Step 1: 失敗するテストを書く**

```csharp
// 同梱サンプルプリセットの、PostEffectsPreset が持つエフェクトの要素について、
// 読んで書き直した XML の子要素の値が元と同じであること（移植したエフェクトの値がそのまま読める）
[Fact]
public void SamplePresets_PortedEffectElements_RoundTrip()
// 手順: Presets/*.xml を XDocument で読み、ルート直下の要素のうち PostEffectsPreset の公開フィールド名と同じものについて、
// PresetXml.Load → PresetXml.Save した XML の同名要素と再帰的に比べる（要素名・階層・繰り返し要素の順序を含む）。
// 葉の値は、float として読めるものは CultureInfo.InvariantCulture で float.Parse して比べ、それ以外は文字列で比べる。
// 元の XML にあって書き直しで消えた要素は失敗にする

// 同梱サンプルプリセットを読み、ApplyTo → CaptureFrom した PresetXml.Save の結果が、
// ApplyTo 前の PresetXml.Save の結果と同じであること（EffectSettings 側に同名・同型のフィールドがあり、実行時の設定へ反映される）
[Fact]
public void SamplePresets_PortedEffects_SurviveCaptureApply()

[Theory]
[InlineData("grayscale")] [InlineData("contrast")] [InlineData("fisheye")]
[InlineData("motionBlur")] [InlineData("noiseAndGrain")] [InlineData("tiltShiftHdr")]
public void Preset_HasFieldForPortedEffect(string id)
{
    Assert.NotNull(typeof(PostEffectsPreset).GetField(id));
}
```

- [ ] **Step 2:** テスト実行 → Expected: `Preset_HasFieldForPortedEffect` の 6 件が FAIL（`SamplePresets_...` の 2 件は計画 1 の 5 種だけで PASS してよい。PASS したら、計画 1 の要素について比較が実際に行われていること（比較した要素数が 0 でないこと）をテスト内の Assert で確かめる）
- [ ] **Step 3:** 上の 6 クラスを Task 1 の方針で書き、6 種を「エフェクトの複製手順」で足す。`*Setting.cs` をテストへリンクできない型（MonoBehaviour の入れ子の列挙型など）を参照する場合は、計画 1 の `VignettingEffect.cs` と同じく、その型を定義するファイルもテストへリンクする
- [ ] **Step 4:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 38 件 PASS（30 + `SamplePresets_` の 2 + `Preset_HasFieldForPortedEffect` の 6。計画 1 の 5 種の分は足さない）
- [ ] **Step 5: 実機確認**（「各 Task 共通の実機確認」x-a〜x-f。x-f はサンプルプリセットのうち 6 種のどれかを含むもの）
- [ ] **Step 6:** コミット（`feat: 旧 Standard Assets の単純なエフェクト 6 種を追加する`）

### Task 3: ブルーム系とストリーク・ディフュージョン

**Files:**
- Create: `src/StandardAssets/BloomEffect.cs`（COM3D2 の `Bloom` に当たるもの。Task 1 の方針）
- Create: `src/Effects/` に `SeparatedBloom.cs`（`SeparatedBloomController<,>`・`SeparatedBloomEffect`）、`BloomSeparationSetting.cs`（テストへリンクする）、`TextureFileCache.cs`、`StreakBlur.cs`、`BloomController.cs`、`CinematicBloomController.cs`・`CinematicBloomEffect.cs`、`FilmicBloomController.cs`・`FilmicBloomEffect.cs`、`StreakController.cs`・`StreakEffect.cs`、`DiffusionController.cs`・`DiffusionEffect.cs` と各 `*Setting.cs`
- Modify: `src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`
- Test: `tests/.../PresetXmlTests.cs`（`Preset_HasFieldForPortedEffect` に 5 件追加）

**Interfaces:**
- Consumes: Task 2 のテスト
- Produces: `BloomEffect`（公開フィールド: `hdr`・`screenBlendMode`・`quality`/`highQuality`・`bloomIntensity`/`intensity`・`bloomThreshhold`/`threshold`・`bloomThreshholdColor`/`thresholdColor`・`bloomBlurIterations`/`blurIterations`・`sepBlurSpread`/`blurSpread`・`lensflareMode`/`lensFlareMode`・`lensflareIntensity`/`lensFlareIntensity`・`lensFlareSaturation`・`lensflareThreshhold`/`lensFlareThreshold`・`flareRotation`・`hollyStretchWidth`・`hollywoodFlareBlurIterations`・`flareColorA`〜`D`。`/` の左右のどちらが `BloomEffect` 側かは参照元 `BloomController` の `ApplySetting` / `Capture` で決まる。列挙型 `HDRBloomMode`・`BloomScreenBlendMode`・`LensFlareStyle` も持つ）。シェーダーは `imageeffects` の `Hidden/BlurAndFlares`・`Hidden/BrightPassFilter2`・`Hidden/LensFlareCreate`・`Hidden/BlendForBloom`・`Hidden/SeparableBlur`（アセット名は Task 1 の表）
- Produces: `TextureFileCache`（参照元と同じ公開メンバー。画像フォルダは `PluginUtils.UserDataPath\PostEffects\Images`）

- [ ] **Step 1:** `Preset_HasFieldForPortedEffect` に `bloom`・`cinematicBloom`・`filmicBloom`・`streak`・`diffusion` を足す → テスト実行 → Expected: 5 件 FAIL
- [ ] **Step 2:** `BloomEffect` を Task 1 の方針で書き、5 種を「エフェクトの複製手順」で足す。変更点:
  - `BloomController.RenderBloom` の `#if COM3D25` のリフレクション呼び出しは、`BloomEffect` の描画メソッドを直接呼ぶ形にする（自前の型なので非公開にしない）
  - `SeparatedBloomController` の分離（`SeparatedBloomEffect` の有効化）は、`CharacterMask.isAvailable` が false の間は行わない。分離の GUI は操作不可・ラベルに「（未対応）」
  - `BloomSetting.gameEffectDisabled` は「エフェクトの複製手順」7 のとおり
  - `TextureFileCache.GetOrLoad` の読込とパス処理の例外を捕まえる（Review Focus 1）
- [ ] **Step 3:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 43 件 PASS
- [ ] **Step 4: 実機確認**（x-a〜x-i）。加えて:
  - 3-j: `cinematicBloom` と `filmicBloom` のレンズダート画像の指定を、存在しないファイル名・1KB のゴミファイル・不正なパス文字を含む名前にした場合 → ダート無しでブルームは掛かり、エラーログは同じパスにつき 1 回、例外が無い（Review Focus 1）。ゴミファイルは確認後に消す
  - 3-k: ブルーム 3 種それぞれで `separation.enabled = true` かつ ON → 例外が無く全体にブルームが掛かり、`SeparatedBloomEffect` が有効にならず、`RenderTexture` の数が false のときと同じ（Review Focus 3）
- [ ] **Step 5:** コミット（`feat: ブルーム系とストリーク・ディフュージョンを追加する`）

### Task 4: 色調・レンズ系 6 種

**Files:**
- Create: `src/Effects/` に `ColorCorrectionLut*`、`TonemappingColorGrading*`、`CinematicLensAberrations*`、`FilmicMedianFilter*`、`FilmicLetterBox*`、`Ramp*`（Controller・Effect・Setting）
- Modify: `src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`
- Test: `tests/.../PresetXmlTests.cs`（`Preset_HasFieldForPortedEffect` に 6 件追加）

**Interfaces:**
- Consumes: Task 3 の `TextureFileCache`
- Produces: `RampEffect`（Task 5 の `halftone` が `RampEffect.BlendMode` を使う）

- [ ] **Step 1:** `Preset_HasFieldForPortedEffect` に 6 件を足す → テスト実行 → Expected: 6 件 FAIL
- [ ] **Step 2:** 6 種を「エフェクトの複製手順」で足す。`RampSetting` が使う `RampEffect.BlendMode`、`TonemappingColorGradingSetting` が使う入れ子の列挙型と `CurveData`（`src/MTEUtils/CurveData.cs`）は、手順 2 のとおりテストへリンクできる形にする
- [ ] **Step 3:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 49 件 PASS
- [ ] **Step 4: 実機確認**（x-a〜x-i）。加えて:
  - 4-j: `colorCorrectionLut` の LUT 画像を、存在しないファイル名・1KB のゴミファイル・LUT の形でない画像（`Images/Bokeh/HexShape.png`）にした場合 → 素通しで、エラーログは同じパスにつき 1 回、例外が無い（Review Focus 1）
  - 4-k: `tonemappingColorGrading` の user LUT に同じ 3 通りを指定 → LUT 以外のトーンマップ・色調整は掛かり、例外が無い
  - 4-l: LUT 画像を 2 種類の間で 10 回切り替えた前後で `Texture2D`・`Texture3D` の数が増え続けない
- [ ] **Step 5:** コミット（`feat: 色調・レンズ系のエフェクト 6 種を追加する`）

### Task 5: グリッチ・絵画調・放射ブラー・スクリーンオーバーレイ

**Files:**
- Create: `src/StandardAssets/ScreenOverlayEffect.cs`（COM3D2 の `ScreenOverlay` に当たるもの。Task 1 の方針）
- Create: `src/Effects/` に `AnalogGlitch*`、`DigitalGlitch*`、`Halftone*`、`Kuwahara*`、`RadialBlur*`、`ScreenOverlayController.cs`（と各 `*Setting.cs`）
- Modify: `src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`
- Test: `tests/.../PresetXmlTests.cs`（`Preset_HasFieldForPortedEffect` に 6 件追加）

**Interfaces:**
- Consumes: Task 3 の `TextureFileCache`、Task 4 の `RampEffect`
- Produces: `ScreenOverlayEffect`（公開フィールド: `blendMode`・`intensity`・`texture`、シェーダーは `imageeffects` の `Hidden/BlendModesOverlay`。列挙型は参照元 `ScreenOverlaySetting` が使う名前に合わせる）

- [ ] **Step 1:** `Preset_HasFieldForPortedEffect` に 6 件を足す → テスト実行 → Expected: 6 件 FAIL
- [ ] **Step 2:** 6 種を「エフェクトの複製手順」で足す。変更点:
  - `ScreenOverlayController` のゲームのフェードとの共用（`CameraMain.m_FadeMyCamera`・`m_eMyFadeState` を読む処理）は外す。CRC ではゲームが `ScreenOverlay` を持たず、プラグインのコンポーネントを足すだけなので、取得時の状態に戻すだけでよい
  - `RadialBlurEffect` の `CharacterMask.texture` の参照は、`CharacterMask.isAvailable` が false の間は通らない（計画 1 の `CharacterMaskableEffect` と同じ扱い）
  - `ScreenOverlaySetting` が使う `ScreenOverlaySource`（参照元では controller ファイル内）は、手順 2 のとおり独立ファイルへ分ける
- [ ] **Step 3:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 55 件 PASS
- [ ] **Step 4: 実機確認**（x-a〜x-i。x-g は `radialBlur`・`halftone`・`kuwahara` と、Task 3・4 の `diffusion`・`filmicLetterBox`・`ramp` も含めて行う）。加えて:
  - 5-j: `screenOverlay` の画像を、存在しないファイル名・1KB のゴミファイル・不正なパス文字を含む名前にした場合 → 素通しで、エラーログは同じパスにつき 1 回、例外が無い
- [ ] **Step 5:** コミット（`feat: グリッチ・絵画調・放射ブラー・スクリーンオーバーレイを追加する`）

### Task 6: アンチエイリアスとブラー

**Files:**
- Create: `src/StandardAssets/AntialiasingAsPostEffect.cs`、`src/StandardAssets/BlurFx.cs`（Task 1 の方針）
- Create: `src/Effects/AntialiasingController.cs`、`src/Effects/BlurController.cs` と各 `*Setting.cs`
- Modify: `src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`
- Test: `tests/.../PresetXmlTests.cs`（`Preset_HasFieldForPortedEffect` に 2 件追加）

**Interfaces:**
- Produces: `AntialiasingAsPostEffect`（公開フィールド: `mode`・`offsetScale`・`blurRadius`・`edgeThresholdMin`・`edgeThreshold`・`edgeSharpness`・`dlaaSharp`・`showGeneratedNormals`・`ssaaShader`・`dlaaShader`・`nfaaShader`・`shaderFXAAII`・`shaderFXAAIII`、列挙型 `AAMode`。FXAA Preset 2/3 のシェーダーも参照元 controller が渡す）
- Produces: `BlurFx`（公開フィールド: `downsample`・`blurSize`・`blurIterations`・`blurType`・`sgxGauss`、列挙型は参照元 `BlurSetting` が使う名前に合わせる）

- [ ] **Step 1:** `Preset_HasFieldForPortedEffect` に `antialiasing`・`blur` を足す → テスト実行 → Expected: 2 件 FAIL
- [ ] **Step 2:** `AntialiasingAsPostEffect` と `antialiasing` を足す
- [ ] **Step 3:** `BlurFx` を書く。COM3D2 の `Blur` が使っていたシェーダー（FastBlur 系）は同梱バンドルに無い（Task 1 の表で確かめる）。バンドルにある `Hidden/SeparableBlur` で `downsample`・`blurSize`・`blurIterations` を受けるぼかしとして作る。参照元 `BlurController` は `blurType` で `StandardGauss`／`SgxGauss` という別のモードを選ぶので、2 つのモードで重み（カーネル）を変えて区別を保ち、XML の値を読み捨てない。どう対応させたかを `docs/crc-porting-notes.md` に書く
- [ ] **Step 4:** `blur` を「エフェクトの複製手順」で足す（設定フィールド・カテゴリ登録・`ComponentOrder`）
- [ ] **Step 5:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 57 件 PASS
- [ ] **Step 6: 実機確認**（x-a〜x-i）。加えて:
  - 6-j: 斜めの輪郭（キャラの髪や肩の線）を拡大して撮り、`antialiasing` の各 `mode` で ON/OFF の差分が出ること。差が確認できない mode は原因を調べ、直せなければ「ユーザーの判断待ち」に書く。`showGeneratedNormals` はデバッグ表示なので、法線の可視化が出ることを確かめ、平滑化の判定からは外す
  - 6-k: `blur` を 2 つの `blurType` × `blurSize`（最小・既定・最大）× `blurIterations`（1・最大）× `downsample`（0・最大）の代表値で撮り、明るい点（HDR で 1 を超える箇所）を含めて、モードの違いが見分けられ、値に応じてぼけ方が単調に変わること。COM3D2.5 の同じ設定と見た目が大きく違う（ぼけ方の種類が別物）なら「ユーザーの判断待ち」に書く（Review Focus 5）
- [ ] **Step 7:** コミット（`feat: アンチエイリアスとブラーを追加する`）

### Task 7: 最終確認

- [ ] **Step 1:** ビルド（警告 0）とテスト実行 → Expected: エラー 0、57 件 PASS
- [ ] **Step 2:** `code-review` スキルで計画 2 の全変更（計画 1 完了時のコミット `b69c15b` から HEAD まで）をレビューし、指摘の取捨・修正はスキルに従う
- [ ] **Step 3:** 修正があれば再ビルド・再テストし、実機で各 Task の x-b（ON にして破綻が無いこと）と x-e（全 OFF）を再確認する
- [ ] **Step 4:** 同梱サンプルプリセット 9 本を順に読み込み、例外が無いことを確かめる
- [ ] **Step 5:** `docs/progress.md` の「エフェクト一覧」で 25 種を「完了」（または「ユーザーの判断待ち」）にし、「計画の状態」で計画 2 を完了、「次にやること」を「計画 3 を書く」にする。`docs/crc-porting-notes.md` の「計画 2 以降への申し送り」に、計画 3 以降が知るべきこと（画像の扱い、旧 Standard Assets の出典、バンドルに無かったシェーダー）を足す
- [ ] **Step 6:** `commit` スキルでコミットする（Step 5 の台帳更新も同じコミットに入れる）

## レビュー却下メモ

- R1（テスト件数が 1 件多い）— 取り込み時に `SurviveCaptureApply` を 1 件足したので、38・43・49・55・57 の見積もりはそのまま正しくなった
- R14 の性能しきい値 — 設計書に性能目標が無いので、計画 2 では数値の合否を設けない（破綻・例外・無効サイズの RT の有無だけを見る）
