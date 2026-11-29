# CRC3D3.PostEffects.Plugin 計画 4: Hub 系 3 エフェクト Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task（このワークスペースでは subagent-driven-development を使わない）. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 参照元の `PostEffectHub` が `CommandBuffer` で掛けていたパラフィン・距離フォグ・リムライトを、計画 1〜3 の描画ホストの上で、複数データ・データのコピー/ペースト・プリセットの保存/復元込みで動かす。

**Architecture:** 参照元の `PostEffectHub` は `CameraEvent.BeforeImageEffectsOpaque` と `BeforeImageEffects` の 2 か所に `CommandBuffer` を付け、`OnPreRender` で毎フレーム「カメラの色 → 一時 RT → `PostEffect` マテリアル（キーワードでエフェクトを積む）→ カメラの色」を組んでいた。URP では `Camera.AddCommandBuffer` が効かないので、Hub は描画ホストに載る 2 つの段コンポーネント（不透明直後用 `PostEffectHubOpaqueStage`・後処理後用 `PostEffectHubPostStage`）から呼ばれ、ホストが渡す `source` → `destination` へ即時の `Graphics.Blit(source, destination, material)` で同じ合成を行う。モデル（`*EffectModel`）・設定（`*EffectSettings`）・シェーダー（`posteffects` の `PostEffects/PostEffect`）は参照元を流用し、カメラの `depthTextureMode` を書く行は計画 3 の `IDepthInputConsumer` に置き換える。

**Tech Stack:** C#（`netstandard2.1`）、BepInEx 5.4.21、Unity 2022.3.62 / URP 14、xUnit（`net9.0`）、実機確認は MCP `crc3d3-devbridge`。

**Spec:** `docs/superpowers/specs/2026-11-29-postfx-port-design.md`（5.3(1)(2)(3)、6 の段階 5、7、8）。範囲は `docs/roadmap.md` の「計画 4」。前提は `docs/crc-porting-notes.md`（特に「計画 4 以降への申し送り」）と `docs/progress.md` の「裁定」。

## この計画のエフェクト（3 種）

| Task | エフェクト（`EffectSettings` の ID） | 参照元のモデル | 参照元の `CameraEvent` → 段 | 深度入力 |
|---|---|---|---|---|
| 1 | `paraffin` | `ColorParaffinEffectModel` | `BeforeImageEffects` → 後処理後の段の先頭 | なし |
| 2 | `distanceFog` | `DistanceFogEffectModel` | `BeforeImageEffectsOpaque` → 不透明直後の段の先頭 | 深度 |
| 2 | `rimlight` | `RimlightEffectModel` | `BeforeImageEffectsOpaque` → 不透明直後の段の先頭 | 深度法線 |

カテゴリは参照元 `Init` のとおり ColorTone: `paraffin`（`ramp` の前）、Fog: `distanceFog`（`obscurance` の後）、Other: `rimlight`。3 種は `ComponentOrder` に入れない（参照元と同じ。`PrepareAll` は `ComponentOrder` に無いコントローラーを先に準備するので、Hub の段コンポーネントがカメラ上で他のエフェクトより前に付く）。

## Global Constraints

- 計画 1〜3 の Global Constraints をすべて引き継ぐ（作業場所は main、参照元は読むだけ、MTEUtils の名前空間、XML の要素名と値の意味を変えない、関数内コメントは「なぜ他の案を採らなかったか」だけ、URP アセットを書き換えない、Releases へ公開しない、`restart-verify` での実機確認、コミットは `commit` スキル、逆コンパイル結果を取り込まない）
- ビルドは `dotnet build -p:GameDir="D:\CRC 3D 3"`、テストは `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`。各 Task の終わりでビルド（エラー 0・警告 0）とテストが通ること
- カメラの `depthTextureMode`・`requiresDepthTexture`・`requiresColorTexture` を書き換えない。参照元モデルの `camera.depthTextureMode |= ...` は削除し、段コンポーネントの `IDepthInputConsumer.depthInput` で申告する。参照元 Hub の「`depthTextureMode` を取得時の値へ戻す」処理も持ち込まない
- 3 種とも無効（または `PostEffectManager.isApplying` が false）のフレームは、Hub の段コンポーネントを `enabled = false` にし、描画ホストがパスを積まない状態に戻す（計画 1 の「有効なエフェクトが 0 のフレームはパスを積まない」）
- `Camera.AddCommandBuffer` / `RemoveCommandBuffer` を使わない
- キャラマスク（`CharacterMask`）と頭部マスク（`HeadMask`）は計画 5 で作る。この計画では、マスク指定（`maskMode`）・顔除外（`excludeFace`）・髪への適用（`applyHair`）の設定を XML から読み書きし GUI にも出すが、描画では**未対応の設定は無視して全体に掛ける**（計画 2 の分離ブルームと同じ方針）。設定値は書き換えず、GPU へ渡すバッファの `maskMode`・`excludeFace` だけを 0 にする（`CharacterMask.isAvailable` が false の間）。参照元シェーダーは `maskMode = 2`（キャラのみ）で寄与にマスクを掛けるので、黒いマスクをそのまま渡すと効果が消えるため。`_CharMaskTex` と `_HeadMaskTex` には `Texture2D.blackTexture` を渡す。GUI の該当項目のラベルに「（未対応）」を付ける
- モデルが持つ `ComputeBuffer` とマテリアルは、(a) 3 種とも非アクティブになったフレームの `Refresh`、(b) `isApplying` が false になったフレームの `Refresh`、(c) `PostEffectHub.Deactivate()`（`PostEffectManager.RestoreAll` から呼ぶ。プラグイン終了時の経路）、(d) Hub の `OnDisable`・`OnDestroy` で解放する。再び ON になったら次の `Refresh` で作り直す。参照元モデルの `OnPreRender` は設定が無効でも先に `ComputeBuffer` を確保するので、設定が無効なら確保せずに戻る形へ直す
- 一時 RT を取る場合は null で初期化して try の中で取り、finally で返す。入力 RT の `filterMode` などを変えたら finally で戻す（計画 3 の申し送り）

## Review Focus

1. 3 種のうち 1 つでも ON → すべて OFF に戻す → 次のフレームから Hub の段コンポーネントが無効になり、パスも深度入力も要らなくなり、モデルの `ComputeBuffer` も返る（各 Task の x-d・x-e。Task 1 のテスト `HubStage_NoActiveModel_IsNotActive`）
2. データが 0 件・データはあるが全部 `enabled = false`・データが上限（参照元の `MAX_*_COUNT` = 4）を超える → 例外なく、0 件・全無効では掛からず、上限超えはエフェクトごとにログ 1 回（参照元は毎フレーム `Debug.LogError` を出していた）で上限まで掛かる（Task 1・2 の実機確認 x-k）
3. 複数データを持つプリセットを保存して読み直す → データの件数・順序・値がそのまま戻る。同梱サンプルは 3 種とも `<dataList />`（空）なので、空のリストも空のまま往復する（Task 2 のテスト `HubEffects_DataList_RoundTrip` と、既存の `SamplePresets_PortedEffectElements_RoundTrip` が 3 種を含むこと）
4. 距離フォグ・リムライト（不透明直後）と半透明の物 → 半透明の物の上に二重に掛からない。パラフィン（後処理後の段の先頭）は他の後処理エフェクトより前に掛かる（Task 1・2 の実機確認 x-l）
5. シーン遷移でカメラが差し替わる・プラグインの全体無効（`effectsEnabled = false`）→ Hub と段コンポーネントが新しいカメラに作り直され、`ComputeBuffer` が残らない、全体無効の間は掛からない（Task 1 の実機確認 x-m）

---

## 各 Task 共通の実機確認

計画 2・3 の「各 Task 共通の実機確認」x-a〜x-j をそのまま使う（`restart-verify` で配備・再起動し、`D:\CRC 3D 3\SaveData\` で更新日時が最も新しいスロットをロード。ON/OFF と値の変更は eval）。x-d（ON/OFF の繰り返し）には、Hub のモデルの `ComputeBuffer` が OFF の後に `IsValid()` が false になることを足す（計画 3 Task 6 の 6-m と同じ方法）。加えて:

- x-k: データ 0 件・全データ無効・データを上限 + 1 件にした場合（Review Focus 2）
- x-l: 段の位置。eval で `LegacyEffectPass` の段ごとのコンポーネントの並び（計画 3 の `debugProbe` か、ホストの `_opaquePass.components` / `_postPass.components`）を読み、Hub の段コンポーネントがその段の先頭にあること。透けたプレイヤーの上に距離フォグ・リムライトが掛からないこと（Review Focus 4）
- x-m: (1) `PostEffectManager.instance.effectsEnabled = false` にして掛からず、段コンポーネントが無効でモデルの `ComputeBuffer` が `IsValid() == false`。戻して掛かる (2) カメラの `PostEffectHub` だけを `DestroyImmediate` → `PrepareAll()` で、Hub が作り直され、残っていた段コンポーネントから新しい Hub で掛かる (3) 実際のカメラ差し替え: `Camera.main` の `GetInstanceID()` を控え、同じスロットを `GameSaveManager.LoadFromFile` で読み直す。ID が変われば、新しいカメラに Hub と段が付いて掛かり、前の Hub の `ComputeBuffer` が `IsValid() == false`。ID が変わらなければ（CRC がカメラを使い回す）、その事実を台帳に書き、(2) で代える (4) 段の描画例外: eval で段のマテリアルを壊す代わりに `LegacyEffectHost.instance.MarkFaulted(段コンポーネント, new Exception("テスト"))` を呼び、掛からなくなること、エフェクトを OFF→ON すると再び掛かること（Review Focus 5）

---

### Task 1: Hub の土台とパラフィン

**Files:**
- Create: `src/Effects/PostEffectHub.cs`（参照元 `PostEffectHub.cs` を複製し、下の変更点を入れる）、`src/Effects/PostEffectHubStage.cs`（段コンポーネント 2 種と共通の基底）、`src/Effects/HubStageInput.cs`（`HubStage`・`IHubModelState`・`HubStageInput`・`OverflowWarning`）、`src/Effects/PostEffectContext.cs`・`PostEffectModelBase.cs`（複製）、`src/Effects/ColorParaffinEffectModel.cs`・`ColorParaffinEffectSettings.cs`・`ParaffinController.cs`（複製）
- Modify: `src/EffectSettings.cs`・`src/PostEffectsPreset.cs`（`paraffin` を足す）、`src/Manager/PostEffectManager.cs`（登録、`RestoreAll` で Hub の `Deactivate`）、テストの csproj（`HubStageInput.cs`・`PostEffectSettingsBase.cs`・`ColorParaffinEffectSettings.cs` をリンク）
- Test: `tests/CRC3D3.PostEffects.Plugin.Tests/PresetXmlTests.cs`（`Preset_HasFieldForPortedEffect` に `paraffin`）、`tests/CRC3D3.PostEffects.Plugin.Tests/PostEffectHubStageTests.cs`（新規）

**Interfaces:**
- Consumes: 計画 3 の `IDepthInputConsumer`・`DepthInput`、計画 1 の `EffectStage`・`LegacyEffectHost`（`[ImageEffectOpaque]` の有無で段が決まる）、`MultiDataEffectControllerBase<TData>`・`PostEffectSettingsBase<TData>`（計画 1 で複製済み）、`CharacterMask`（計画 1 のスタブ。`isAvailable` は false）
- Produces:
  - `src/Effects/HubStageInput.cs`（Unity の型に依存しない純粋な部分。テストはこのファイルと `src/Rendering/DepthInput.cs` だけをリンクする）:
    - `public enum HubStage { Opaque, Post }`
    - `public interface IHubModelState { HubStage stage { get; } bool active { get; } DepthInput depthInput { get; } bool isDebugView { get; } }`
    - `public static class HubStageInput { public static DepthInput Collect(IEnumerable<IHubModelState> models, HubStage stage); public static bool IsActive(IEnumerable<IHubModelState> models, HubStage stage); public static bool IsDebugView(IEnumerable<IHubModelState> models, HubStage stage); }` … `stage` が一致し `active` なモデルだけを数える（`depthInput` の OR、1 つでも active か、active なモデルの `isDebugView` の OR。参照元は `isDebugView` を active に関係なく OR していたので、無効にしたリムライトのデバッグ表示が距離フォグに漏れた）
    - `public sealed class OverflowWarning { public bool ShouldWarn(int enabledCount, int max); }` … 有効データ数が `max` を超えた最初の呼び出しで true、以後は false。有効データ数が `max` 以下になった呼び出しで再び警告できる状態へ戻す
  - `PostEffectModelBase : IHubModelState` に `public abstract HubStage stage { get; }`（参照元の `CameraEvent cameraEvent` を置き換える。`BeforeImageEffectsOpaque` → `Opaque`、`BeforeImageEffects` → `Post`）と `public virtual DepthInput depthInput => DepthInput.None;`
  - `public abstract class PostEffectHubStageBase : MonoBehaviour, IDepthInputConsumer`、`public sealed class PostEffectHubOpaqueStage : PostEffectHubStageBase`（`[ImageEffectOpaque] OnRenderImage`）、`public sealed class PostEffectHubPostStage : PostEffectHubStageBase`（`OnRenderImage`）。どちらも `OnRenderImage(source, destination)` で `PostEffectHub.Render(stage, source, destination)` を呼ぶだけ。`depthInput` は `PostEffectHub.GetDepthInput(stage)`
  - `PostEffectHub`:
    - `public static PostEffectHub GetOrAdd(GameObject go)` … Hub と段コンポーネント 2 つを、無ければ付ける。段は描画のたびに `GetComponent<PostEffectHub>()` で Hub を引く（Hub だけ作り直されても段がつながる）。別のカメラに前の Hub が残っていれば、その Hub の `Deactivate()` を呼ぶ（`private static PostEffectHub _current` で追う）
    - `public void Refresh()` … 1 フレームに 1 回だけモデルを更新し、段コンポーネントの `enabled` を `PostEffectManager.instance.isApplying && HubStageInput.IsActive(models, stage)` にする。段が無効→有効に変わるときは `LegacyEffectHost.instance.ClearFault(段コンポーネント)` を呼ぶ（描画例外で故障扱いになった段を OFF→ON で再試行できるように。単体のエフェクトの `Restore` と同じ扱い）。両段とも無効になったら全モデルの `Dispose()` とマテリアルの破棄を行う
    - `public void Deactivate()` … 段コンポーネントを無効にし、全モデルの `Dispose()` とマテリアルの破棄を行う
    - `public void Render(HubStage stage, RenderTexture source, RenderTexture destination)`、`public DepthInput GetDepthInput(HubStage stage)`

- [ ] **Step 1: テストを書く**
  - `PresetXmlTests.Preset_HasFieldForPortedEffect` に `[InlineData("paraffin")]`
  - `PostEffectHubStageTests`（テスト内に `IHubModelState` を実装した偽モデル `FakeModel(HubStage stage, bool active, DepthInput depthInput, bool isDebugView = false)` を置く）:
    - `HubStage_NoActiveModel_IsNotActive`: 3 つとも `active = false` → `IsActive(models, HubStage.Opaque)` と `IsActive(models, HubStage.Post)` が false、`Collect` が両段とも `DepthInput.None`
    - `HubStage_ActiveModelInOtherStage_DoesNotCount`: `Post` だけ active → `IsActive(…, Opaque)` が false、`IsActive(…, Post)` が true
    - `HubStage_Collect_OrsActiveModelInputsOfThatStage`: `Opaque` に `Depth`（active）と `DepthNormals`（active）と `DepthNormals`（inactive）→ `Collect(…, Opaque) == DepthInput.DepthNormals`、`Collect(…, Post) == DepthInput.None`
    - `HubStage_DebugView_IgnoresInactiveModels`: `Opaque` に `isDebugView = true` の inactive と `isDebugView = false` の active → `IsDebugView(…, Opaque)` が false
    - `OverflowWarning_WarnsOncePerOverflow`: max 4 で、有効数を 4 → 5 → 5 → 4 → 5 の順に渡すと `ShouldWarn` が false, true, false, false, true。有効 4 件（無効データが何件あっても有効数は 4）では警告しない
- [ ] **Step 2:** テスト実行 → Expected: コンパイルエラー（`HubStage`・`HubStageInput` が無い）。テストの csproj に `src/Effects/HubStageInput.cs` と、設定のために `src/Effects/PostEffectSettingsBase.cs`・`src/Effects/ColorParaffinEffectSettings.cs` をリンクする（既存のワイルドカードは単数形の `*Setting.cs` なので、`*Settings.cs` は入らない。Task 2 で `DistanceFogEffectSettings.cs`・`RimlightEffectSettings.cs` を足す）
- [ ] **Step 3:** 実装する。参照元からの変更点:
  - `PostEffectHub`:
    - `CommandBuffer`・`_commandBuffers`・`InitCommandBuffer`・`DeleteCommandBuffer`・`OnPreRender`・`_capturedDepthMode` を消す。マテリアルは段ごとに 1 枚（`Dictionary<HubStage, Material>`、`LoadMaterial("PostEffect")`）
    - `Refresh()`: `Time.frameCount` で 1 フレーム 1 回に絞り、各モデルの `Init(context)`・`OnPreRender()` を呼んでから段コンポーネントの `enabled` を決める（上の Interfaces）
    - `Render(stage, source, destination)`: 段のマテリアルが無ければ `Graphics.Blit(source, destination)`。あれば段のモデルの `Prepare(material)`、`DEBUG_VIEW` は `HubStageInput.IsDebugView`、`EXTRA_BLEND` は段の active なモデルの `isExtraBlend` の OR、`Shader.SetGlobalTexture("_HeadMaskTex", Texture2D.blackTexture)`（頭部マスクは計画 5）、`Graphics.Blit(source, destination, material)`
    - `BuildHeadMask`・`DrawMaskRenderers`・`_faceMaskMaterial`・`_hairMaskMaterial` は計画 5 へ回す（この計画では削除。計画 5 で参照元から戻す）
    - `OnPreCull` の `CharacterMask.Render` 呼び出しは残す（計画 1 のホストが段コンポーネントの `OnPreCull` を呼ぶので、段コンポーネントの `OnPreCull` から `hub.OnPreCullFromStage()` を呼ぶ形にする。`CharacterMask.isAvailable` が false の間は何も描かない）
    - `OnDisable` と `OnDestroy` でマテリアルを破棄し、全モデルの `Dispose()` を呼ぶ。段コンポーネントの `enabled` も false にする
  - `PostEffectModelBase`: `cameraEvent` を `stage` に、`depthInput` を足す（上の Interfaces）。`SetKeyword` はそのまま
  - `ColorParaffinEffectModel`: `stage => HubStage.Post`。`OnPreRender` は `settings.enabled` が false なら `ComputeBuffer` を確保せずに有効数 0 で戻る。`Prepare` の `CharacterMask.texture` が null のときは `Texture2D.blackTexture`（参照元と同じ）、`CharacterMask.isAvailable` が false の間はバッファの `maskMode` を 0 にする（Global Constraints）。上限は有効データの数で数え、5 件目の有効データで止めて `OverflowWarning.ShouldWarn` が true のときだけ `MTEUtils.LogWarning` を出す（参照元は有効 4 件の後ろに無効データがあるだけでも毎フレーム `Debug.LogError` を出していた）。Task 2 の 2 モデルも同じ
  - `ParaffinController`: `Prepare()` は `PostEffectHub.GetOrAdd(cameraObject)`、`Apply()` と `Restore()` はどちらも `hub.Refresh()`（参照元の Restore は何もしなかったが、3 種とも OFF のときに段コンポーネントを無効にし資源を返すため）。GUI のマスク指定は「マスク（未対応）」
  - `PostEffectManager.RestoreAll()` の最後で、カメラの `PostEffectHub`（あれば）の `Deactivate()` を呼ぶ（プラグイン終了時は設定の `enabled` が true のまま `Restore` が呼ばれ、`Refresh` だけでは資源が残るため）
  - 登録: ColorTone の `ramp` の前に `paraffin`、`EffectSettings`・`PostEffectsPreset` に `public ColorParaffinEffectSettings paraffin = new ColorParaffinEffectSettings();`
- [ ] **Step 4:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 79 件 PASS（73 + `paraffin` 1 + Hub の段 5）
- [ ] **Step 5: 実機確認**（x-a〜x-m）。加えて:
  - 1-n: パラフィンのデータを 2 件にし、2 件目だけ `enabled` を切り替える → 画面の色の掛かり方が変わる。データのコピー/ペースト: eval でコントローラーの `CopyData`（1 件目を選んだ状態）→ 2 件目を選んで `PasteData` を呼び、2 件目の値が 1 件目と同じになる。GUI の表示（データのタブ、色 2 の簡易表示）: eval で `MainWindow` を表示状態にし（`isShowWnd = true`。手のキー操作は使わない）、パラフィンの項目を開いたスクリーンショットで確かめる。表示状態にできなければ、その旨を台帳に書いて「ユーザーの判断待ち」の手操作確認へ足す
  - 1-o: `useNormal`・`useAdd`・`useMultiply`・`useOverlay`・`useSubstruct` を 1 つずつ 1 にして撮り、合成の仕方が変わる（`EXTRA_BLEND` のキーワードが `useAdd` 以外で立つ）
  - 1-p: `maskMode` を 0・1・2 にして撮り、3 つとも同じ見た目で全体に掛かる（マスク未対応の扱い）。設定の `maskMode` は書き換わっていない
- [ ] **Step 6:** コミット（`feat: Hub の土台とパラフィンを追加する`）

### Task 2: 距離フォグとリムライト

**Files:**
- Create: `src/Effects/DistanceFogEffectModel.cs`・`DistanceFogEffectSettings.cs`・`DistanceFogController.cs`、`src/Effects/RimlightEffectModel.cs`・`RimlightEffectSettings.cs`・`RimlightController.cs`（複製）
- Modify: `src/Effects/PostEffectHub.cs`（`Awake` で 2 モデルを足す）、`src/Effects/PostEffectContext.cs`（`fogSettings`・`rimlightSettings`）、`src/EffectSettings.cs`・`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`、テストの csproj
- Test: `PresetXmlTests.cs`（`Preset_HasFieldForPortedEffect` に 2 件、`HubEffects_DataList_RoundTrip` を新規）

**Interfaces:**
- Consumes: Task 1 の `PostEffectHub`・`PostEffectModelBase.stage`・`depthInput`・`HubStage`、計画 3 の `_CameraDepthNormalsTexture`（`DepthNormalsSupplier`）
- Produces: なし（Task 3 は確認だけ）

- [ ] **Step 1: テストを書く**
  - `Preset_HasFieldForPortedEffect` に `distanceFog`・`rimlight`
  - `HubEffects_DataList_RoundTrip`: `EffectSettings` の `paraffin`・`distanceFog`・`rimlight` にデータを 2 件ずつ入れる。すべての公開フィールドに既定と違い、1 件目と 2 件目でも違う値を入れる（例: 1 件目 `enabled = true`・`maskMode = 1`・`useNormal = 0.1`・`useAdd = 0.2`・`useMultiply = 0.3`・`useOverlay = 0.4`・`useSubstruct = 0.5`、2 件目 `enabled = false`・`maskMode = 2`・合成の 5 値は 0.6〜1.0。パラフィンは `color1`・`color2`・`centerPosition`・`radiusFar`・`radiusNear`・`radiusScale`、距離フォグは `color1`・`color2`・`fogStart`・`fogEnd`・`fogExp`、リムライトは `color1`・`color2`・`rotation`・`isWorldSpace`・`lightArea`・`fadeRange`・`fadeExp`・`excludeFace`・`applyHair`）。`PostEffectsPreset.CaptureFrom` → `PresetXml` で保存 → 読込 → `ApplyTo` した設定で、3 種とも `dataList.Count == 2`、順序どおりに全フィールドが一致する（フィールドの一覧はリフレクションで回して比べ、新しいフィールドの比べ漏れを防ぐ）
- [ ] **Step 2:** テスト実行 → Expected: コンパイルエラー（`distanceFog`・`rimlight` のフィールドが無い）
- [ ] **Step 3:** 実装する。参照元からの変更点:
  - `DistanceFogEffectModel`: `stage => HubStage.Opaque`、`depthInput => DepthInput.Depth`、`OnPreRender` の `camera.depthTextureMode |= DepthTextureMode.Depth;` を削除
  - `RimlightEffectModel`: `stage => HubStage.Opaque`、`depthInput => DepthInput.DepthNormals`、`OnPreRender` の `camera.depthTextureMode |= DepthTextureMode.DepthNormals;` を削除。`Prepare` の `_CharMaskTex` は Task 1 と同じ扱い。`needsHeadMask` は残す（計画 5 で使う）が、Hub は頭部マスクを作らない（Task 1）
  - コントローラーは Task 1 の `ParaffinController` と同じ形（`Prepare` で `GetOrAdd`、`Apply`・`Restore` で `Refresh`）。GUI のマスク指定・顔除外・髪への適用は「（未対応）」
  - テストの csproj に `DistanceFogEffectSettings.cs`・`RimlightEffectSettings.cs` をリンクする
  - 登録: Fog の `obscurance` の後に `distanceFog`、Other に `rimlight`
- [ ] **Step 4:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 82 件 PASS（79 + フィールド 2 + 往復 1）
- [ ] **Step 5: 実機確認**（x-a〜x-m を 2 種で）。加えて:
  - 2-n: 距離フォグ: 遠い物ほど濃い。データ 2 件で範囲と色を変えて重なる。距離フォグだけ ON のとき不透明直後の段の `requestedInput` が `Depth`、リムライトも ON で `DepthNormals`、両方 OFF で `None`（Review Focus 1）
  - 2-o: リムライト: 物の輪郭（法線がカメラに対して横を向く所）が光る。`rotation` を変えると光る側が変わる。`isWorldSpace` の ON/OFF でカメラを回したときの光る側の追従が変わる
  - 2-p: パラフィン（後処理後の段）・距離フォグ・リムライト（不透明直後の段）を同時に ON にし、Hub の段コンポーネントが両段の先頭にあり、マテリアルが段ごとに別であること（同じマテリアルのキーワードの取り合いが無い）
  - 2-r: 距離フォグ・リムライトのデータのコピー/ペーストを Task 1 の 1-n と同じ方法で確かめる。リムライトの `maskMode` 0・1・2 と `excludeFace` の ON/OFF で見た目が変わらない（未対応の扱い）
  - 2-s: リムライトを `isDebugView = true` にしてから無効にし、距離フォグだけ有効にしたとき、距離フォグが通常の表示である（`DEBUG_VIEW` が漏れない）
  - 2-q: 3 種にデータを 2 件ずつ入れた状態をプリセットとして保存（`PresetManager.instance.SavePreset("__plan4_test")`）→ デフォルトを読込 → 保存したものを読込で、3 種がデータ 2 件のまま掛かる。終わったら `PresetManager.instance.DeletePreset("__plan4_test")` で消す（Review Focus 3）
- [ ] **Step 6:** コミット（`feat: 距離フォグとリムライトを追加する`）

### Task 3: 最終確認

- [ ] **Step 1:** ビルド（警告 0）とテスト → Expected: エラー 0、82 件 PASS
- [ ] **Step 2:** `code-review` スキルで計画 4 の全変更（計画 3 完了時のコミット `43b751f` から HEAD まで）をレビューし、指摘の取捨・修正はスキルに従う
- [ ] **Step 3:** 修正があれば再ビルド・再テストし、実機で x-b・x-e・x-m を再確認する
- [ ] **Step 4:** 同梱サンプルプリセット 9 本を順に読み込み、例外が無いことを確かめる
- [ ] **Step 5:** `docs/progress.md` の「エフェクト一覧」で 3 種を「完了」にし、「計画の状態」で計画 4 を完了、「次にやること」を「計画 5 を書く」にする。`docs/crc-porting-notes.md` に「計画 5 への申し送り」（Hub が頭部マスク・キャラマスクを黒で渡している箇所、`BuildHeadMask` を戻す位置、`needsCharacterMask` の呼び出し経路）を足す
- [ ] **Step 6:** `commit` スキルでコミットする（Step 5 の台帳更新も同じコミットに入れる）

## 裁定の候補（実装時に台帳へ書く）

- Hub を `CommandBuffer` ではなく段コンポーネントの即時 `Graphics.Blit` で掛ける（設計書 5.3(3) の「同じ CommandBuffer を対応する RenderPassEvent のパスから実行する」を読み替える）。描画ホストが段ごとに `source` / `destination` を渡すので、参照元の「カメラの色 → 一時 RT → カメラの色」の往復が不要になり、深度入力の申告も他のエフェクトと同じ仕組みに乗る。`CameraEvent` の前後関係（`BeforeImageEffects*` は同じ段の `OnRenderImage` より前）は、段コンポーネントをカメラ上で先に付けることで保つ
- 未対応のマスク指定（`maskMode`・`excludeFace`）は、設定値を保ったまま GPU へは 0 で渡し、全体に掛ける。黒いマスクをそのまま渡すと `maskMode = 2`（キャラのみ）で効果が消える。計画 2 の分離ブルームと同じ「未対応の設定は無視して全体に掛ける」方針
- 上限超えの警告は有効データの数で判定し、超えた最初の 1 回だけ出す（参照元は毎フレーム出していた）
- `DEBUG_VIEW` は段の active なモデルだけから集める（参照元は無効なモデルのデバッグ表示も OR していた）

## レビュー却下メモ

- なし（plan-review の 8 件はすべて取り込んだ）
