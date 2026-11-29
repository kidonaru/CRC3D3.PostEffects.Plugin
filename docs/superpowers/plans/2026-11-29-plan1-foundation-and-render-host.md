# CRC3D3.PostEffects.Plugin 計画 1: 土台と描画ホスト Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task（このワークスペースでは subagent-driven-development を使わない）. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** CRC 3D 3 上でウィンドウが開き、単純なエフェクト 5 種（セピア・ビネット・ホワイトバランス・CAS シャープ・GT トーンマップ）を連結して掛けられ、設定とプリセットが保存される状態まで作る。

**Architecture:** BepInEx 5 プラグイン。参照元（COM3D2 版）のエフェクト・設定・GUI のソースを複製して名前空間だけ替え、Unity が呼ばなくなった `OnRenderImage` / `OnPreCull` / `OnPreRender` を、URP の `ScriptableRenderPass` から呼び直す描画ホストで動かす。GUI 基盤は参照元のサブモジュール MTEUtils から必要なファイルだけ複製する。

**Tech Stack:** C#（`netstandard2.1`、LangVersion latest）、BepInEx 5.4.21、Unity 2022.3.62 / URP、xUnit（`net9.0`、純粋ロジックのみ）、実機確認は MCP `crc3d3-devbridge`。

**Spec:** `docs/superpowers/specs/2026-11-29-postfx-port-design.md`（段階 1〜2 と、段階 8 のうちプリセット保存・読込の基盤）

**この計画に含めないもの（後続の計画）:** 残りの単純なエフェクトと旧 Standard Assets クラス（計画 2。グレースケールは描画クラスが COM3D2 のゲーム本体にあり参照元に定義が無いので、ここへ送る）、深度・法線系（計画 3）、Hub 系 3 種（計画 4）、キャラマスク系（計画 5）、ゲーム内蔵エフェクト・SceneCapture 取り込み・サンプルプリセット確認・README（計画 6）。

## Global Constraints

- 作業場所は `D:\CRC 3D 3\work\CRC3D3.PostEffects.Plugin`。git worktree は使わない
- 参照元は `W:\COM3D2_5\work\COM3D2.PostEffects.Plugin`（コミット `9edfbe3`）。読むだけで、変更しない。以下「参照元 `X`」は `source\COM3D25.PostEffects.Plugin\X` を指す
- 名前空間・アセンブリ名は `CRC3D3.PostEffects.Plugin`。MTEUtils から複製したファイルの名前空間は `COM3D2.MotionTimelineEditor` のまま変えない（参照元との差分を最小にするため）
- 設定・プリセットの XML の要素名・値の意味を変えない（COM3D2 版プリセットを読めること）
- コードのコメントとログ文言は日本語。関数内コメントは「採らなかった案と理由」だけ（`// <却下した案>は採らない。<採ると起きる問題>`）。参照元から複製したファイルのコメントは、CRC で嘘になるものだけ直す
- ゲーム本体の URP アセットを恒久的に書き換えない。有効なエフェクトが 0 のフレームはパスを積まず、カメラ設定も触らない
- GitHub Releases へ公開するコマンドは実行しない
- ビルドは `dotnet build -p:GameDir="D:\CRC 3D 3"`、テストは `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`（以下「テスト実行」。Task 3 の裁定で `GameDir` を足した。成功に加えて、実行件数がその時点のテスト数と合うことを見る）。配備は `-p:Deploy=true` を付けたときだけ行い、ゲーム停止中に実行する
- 各 Task の終わりで、ビルドとテスト実行が通ること（後の Task の型に依存して途中でビルドが壊れる状態を残さない）
- ゲームの終了・再起動は `crc3d3-devbridge:restart-verify` スキルで行う。確認は不要（ユーザーが 2026-11-29 に事前許可）。ロードするのは `D:\CRC 3D 3\SaveData\` で更新日時が最も新しいスロット。ゲーム内でセーブはしない
- 進捗は Task ごとに `docs/progress.md` へ書き、Task のコミットに含める。`/loop` で進めるときは `docs/loop-prompt.md` に従う
- 実機で Unity 型を eval するときは完全修飾名で書く（`UnityEngine.Camera.main` など）
- コミットは `commit` スキルで行う（Conventional Commits、日本語）

## Review Focus

1. シーン遷移でメインカメラが差し替わる／破棄される → 例外を出さず、新しいカメラへエフェクトが組み直される（実機確認 6-c）
2. シェーダーバンドルのフォルダが無い・ファイルが壊れている → エラーログが増え続けず、画面は素通しで、例外が無い（実機確認 5-d）
3. 設定 XML・プリセット XML の異常。文法が壊れている → 全体を既定値にして起動（プリセットは読込失敗として扱い現在の設定を変えない）。要素が欠けている・未知の要素がある → 読めた項目だけ反映し残りは既定値（Task 3・7 のテスト）
4. 全エフェクト OFF → パスが積まれず、有効化前と画面・カメラ設定が同じ（実機確認 6-d）
5. 1 つのエフェクトが描画中に例外を投げ続ける → そのエフェクトだけ飛ばされ、ログは 1 回、他のエフェクトと画面は正常（Task 5 のテスト `Faulted_*` と実機確認 5-e）

---

## File Structure

```
CRC3D3.PostEffects.Plugin/
├── CRC3D3.PostEffects.Plugin.csproj   本体。src/**/*.cs をコンパイル、assets/ を配備
├── .gitignore                         bin/ obj/ .claude/ .superpowers/
├── assets/PostEffects/                配備物（plugins\CRC3D3.PostEffects.Plugin\PostEffects\ へコピー）
│   ├── Shaders/                       参照元 UnityInjector\Config\PostEffects\Shaders の 6 本
│   ├── Presets/                       参照元の同梱プリセット 9 本
│   ├── Images/Overlay/.gitkeep, Images/Ramp/.gitkeep
│   └── License
├── src/
│   ├── Plugin.cs                      BepInEx エントリ（参照元 COM3D25.PostEffects.Plugin.cs の移植）
│   ├── PluginInfo.cs, PluginUtils.cs, PluginResources.cs, Config.cs, ConfigXml.cs, EffectSettings.cs,
│   │   PostEffectsPreset.cs, PresetXml.cs, MainWindow.cs
│   ├── Resources/*.png                埋め込みアイコン
│   ├── Manager/                       ManagerBase, ConfigManager, WindowManager, PostEffectManager, PresetManager
│   ├── Effects/                       参照元 Effects/ から複製したもの
│   ├── Rendering/
│   │   ├── LegacyEffectInvoker.cs     型ごとに OnRenderImage 等の呼び出し口を作って保持（純粋ロジック）
│   │   ├── EffectChainPlanner.cs      並び順・段の振り分け・故障中の除外（純粋ロジック）
│   │   ├── LegacyEffectPass.cs        ScriptableRenderPass。チェーンを実行
│   │   └── LegacyEffectHost.cs        beginCameraRendering でパスを積む。OnPreCull/OnPreRender の呼び直し。故障の記録
│   └── MTEUtils/                      参照元 MTEUtils サブモジュールからの複製（名前空間そのまま）+ LICENSE
│       └── HostClients.cs             他プラグイン連携の何もしない差し替え口（新規。連携はここ 1 ファイルに集約）
├── tests/CRC3D3.PostEffects.Plugin.Tests/
│   ├── CRC3D3.PostEffects.Plugin.Tests.csproj   net9.0 + xUnit。純粋ロジックをソース直リンク
│   └── *Tests.cs
└── docs/
```

---

### Task 1: リポジトリとビルド・配備の骨組み

**Files:**
- Create: `.gitignore`、`CRC3D3.PostEffects.Plugin.csproj`、`src/Plugin.cs`、`src/PluginInfo.cs`、`assets/PostEffects/**`
- Create: `tests/CRC3D3.PostEffects.Plugin.Tests/CRC3D3.PostEffects.Plugin.Tests.csproj`

**Interfaces:**
- Produces: `PluginInfo.PluginName = "PostEffects"`、`PluginInfo.PluginFullName = "CRC3D3.PostEffects.Plugin"`、`PluginInfo.PluginVersion = "0.1.0.0"`、`PluginInfo.WindowName`、`PluginInfo.Icon`（参照元と同じ base64）。`Plugin : BaseUnityPlugin`（GUID `com.kidonaru.crc3d3.posteffects`）と `internal static ManualLogSource Plugin.Log`

- [ ] **Step 1:** `git init -b main`（既に `CLAUDE.md` と `docs/` がある。これらも最初のコミットに含める）。`.gitignore` は `D:\CRC 3D 3\work\CRC3D3.FirstPerson\.gitignore` と同じ内容にする
- [ ] **Step 2:** csproj を `CRC3D3.FirstPerson.csproj` を雛形に作る。違い: `AssemblyName` / `RootNamespace` = `CRC3D3.PostEffects.Plugin`、`Version` = `0.1.0`、`src/Resources/*.png` を `EmbeddedResource`、参照に `$(ManagedDir)` の `Unity.RenderPipelines.Universal.Runtime.dll` と `Unity.RenderPipelines.Core.Runtime.dll`（どちらも `Private=false`）を追加、`BepInEx.PluginInfoProps` は使わず `PluginInfo.cs` の定数を `[BepInPlugin]` に渡す。`Deploy` ターゲットは DLL に加えて `assets\PostEffects\**` を `$(GameDir)\BepInEx\plugins\$(AssemblyName)\PostEffects\` へフォルダ構造を保ってコピーする
- [ ] **Step 3:** 参照元リポジトリ直下の `UnityInjector\Config\PostEffects\` の `Shaders`・`Presets`・`Images`・`License` を `assets/PostEffects/` へ複製する
- [ ] **Step 4:** `Plugin.Awake` で `Log = Logger` を設定し「`CRC3D3.PostEffects.Plugin 0.1.0.0 を読み込みました`」を出すだけの最小実装を書く
- [ ] **Step 5:** テストプロジェクトを `CRC3D3.FirstPerson.Tests.csproj` と同じ構成（`net9.0`、xUnit 2.9.2、ソース直リンク方式）で作る。リンクするソースはまだ無い
- [ ] **Step 6:** ビルド → Expected: エラー 0。テスト実行 → Expected: 0 件で成功
- [ ] **Step 7:** `restart-verify` スキルの手順で終了 → `dotnet build -p:GameDir="D:\CRC 3D 3" -p:Deploy=true` → 起動。`tail_log` に Step 4 の読込ログがあり、`BepInEx\plugins\CRC3D3.PostEffects.Plugin\PostEffects\Shaders\posteffects` が存在することを確認
- [ ] **Step 8:** コミット（`chore: プロジェクトの骨組みと同梱データを追加する`）

### Task 2: MTEUtils の取り込み

**Files:**
- Create: `src/MTEUtils/*.cs`、`src/MTEUtils/HostClients.cs`、`src/MTEUtils/LICENSE`、`src/MTEUtils/README.md`

**Interfaces:**
- Produces（名前空間 `COM3D2.MotionTimelineEditor`、シグネチャは参照元と同一）: `GUIView`、`GUIOptionBase`、`GUIComboBox<T>`、`GUICache`、`GUIScale`、`KeyBind`、`ManagerRegistry`、`IManager`、`WindowManagerBase`、`DockableWindowBase`、`IGUIWindow`、`ColorPickerWindow`、`ComboBoxPopupWindow`、`DialogPopupWindow`、`CurveEditorWindow`、`CurveData`、`TexturePickerWindow`、`UIScaleSliderRow`、`NaturalStringComparer`、`ReflectionFieldCopier`、`MTEUtils`（`Log` / `LogDebug` / `LogWarning` / `LogError` / `LogException` / `CombinePaths` ほか使われているもの）
- Produces（`HostClients.cs`。参照元の同名クラスと同じ公開シグネチャで、**他プラグインの探索も購読もしない**）: `EditorStateClient`、`AutoEditModeClient`、`HistoryClient`、`TimelineLayerGateClient`、`DockingClient`、`UIScaleClient`、および複製した GUI 基盤が参照する残りの `*Client`。戻り値を持つメンバーは「相手が居ない」ときに参照元が返す値を返す（例: UI 倍率の共有先は「無し」）

- [ ] **Step 1:** 上の 1 つ目の Produces の型を定義しているファイルを参照元 `MTEUtils/` から `src/MTEUtils/` へ複製する。`LICENSE` も複製する
- [ ] **Step 2:** ビルドし、足りない型のエラーが出たら、その型を定義している MTEUtils のファイルを追加で複製する。ただし `*Client.cs` は複製せず、足りないクライアントは `HostClients.cs` に何もしない実装として書く（設計書 5.3(7) の「差し替え口 1 箇所」）。**持ち込まないファイル**: すべての `*Client.cs`、`GearMenu.cs`、`BoneUtils.cs`、`MaidPart*.cs`、`MPNUtils.cs`、`ModMenuLoader.cs`、`PresetLoader.cs`、`TransformGizmo.cs`、`Gizmo*.cs`、`BinaryLoader.cs`、`AnimationLayerInfo.cs`、`PostEffectData.cs`
- [ ] **Step 3:** 残ったエラー（`MTEUtils.cs` と `Extensions.cs` のゲーム API 依存、計 40 箇所弱）を次の規則で直す
  - プラグイン本体（参照元の MTEUtils 以外のソース）と複製済み MTEUtils のどちらからも使われていないメンバー: 削除する
  - 使われているメンバー: CRC の API へ読み替える。`GameMain.Instance.MainCamera` → `GameMain.MainCamera`（static、`CameraMain` 型、Unity の `Camera` は `.camera`）
  - ログ出力は、差し替え可能な出力先 `public static Action<string> MTEUtils.logSink / warnSink / errorSink`（既定は何もしない）へ流し、`Plugin.Awake` で `Plugin.Log` の各メソッドを設定する。`MTEUtils` から `Plugin.Log` を直接呼ぶ形は採らない。テストへ直リンクしたときに BepInEx への依存が連鎖する
- [ ] **Step 4:** ビルド → Expected: エラー 0
- [ ] **Step 5:** `src/MTEUtils/README.md` に、複製元のコミット（`git -C <参照元>\source\COM3D25.PostEffects.Plugin\MTEUtils rev-parse HEAD`）、持ち込んだファイル、Step 2〜3 で変えた点を箇条書きで書く
- [ ] **Step 6:** コミット（`feat: GUI 基盤として MTEUtils の必要部分を取り込む`）

### Task 3: 設定の保存とキーバインド

**Files:**
- Create: `src/PluginUtils.cs`、`src/Config.cs`、`src/ConfigXml.cs`、`src/Manager/ManagerBase.cs`、`src/Manager/ConfigManager.cs`
- Test: `tests/CRC3D3.PostEffects.Plugin.Tests/ConfigXmlTests.cs`

**Interfaces:**
- Produces: `PluginUtils.UserDataPath`（= プラグイン DLL のあるフォルダ。`PostEffects\Shaders` などの親）、`PluginUtils.ConfigPath`（= `BepInEx.Paths.ConfigPath` + `\PostEffects.xml`）、`ConfigManager.instance.config`、`ConfigManager.Init()` / `SaveConfigXml()`、`Config.pluginEnabled` / `GetKeyDown(KeyBindType)` / `dirty` / `startupPresetName`、`Config.DefaultPresetName`（参照元 `PresetManager.DefaultPresetName` と同じ値の `const string`。Task 7 の `PresetManager` はこの定数を参照する）、`KeyBindType.PluginToggle`（既定 `Alt+P`）
- Produces: `static Config ConfigXml.Load(TextReader reader, out string error)`（文法が壊れていれば例外を投げず既定の `Config` を返し、`error` に理由。成功時 `error` は null）と `static void ConfigXml.Save(Config config, TextWriter writer)`
- `ManagerBase` の static アクセサは、この Task では `configManager` / `config` だけを持つ。`plugin` / `windowManager` は Task 4、`postEffectManager` は Task 4 で足す

- [ ] **Step 1: 失敗するテストを書く**。テスト csproj へ直リンクするのは `src/Config.cs`・`src/ConfigXml.cs`・`src/MTEUtils/KeyBind.cs`・`src/MTEUtils/MTEUtils.cs` と、この 4 つのコンパイルに必要な MTEUtils の拡張メソッドのファイルだけ。`KeyCode`・`Color` が要るので `UnityEngine.Modules` 2022.3.62 を `IncludeAssets="compile;runtime"` で足す。これ以外（`PresetManager`、ウィンドウ、BepInEx）が必要になったら、リンクを増やさず `Config.cs` 側の依存を外す

```csharp
[Fact]
public void SaveThenLoad_RoundTripsFlagAndKeyBind()
{
    var config = new Config { pluginEnabled = false };
    config.SetKeyBind(KeyBindType.PluginToggle, "Ctrl+Shift+F5");   // 参照元のキー設定 API の実名に合わせる
    var sw = new StringWriter();
    ConfigXml.Save(config, sw);
    var loaded = ConfigXml.Load(new StringReader(sw.ToString()), out var error);
    Assert.Null(error);
    Assert.False(loaded.pluginEnabled);
    Assert.Equal("Ctrl+Shift+F5", loaded.GetKeyBindString(KeyBindType.PluginToggle));
}

[Fact]
public void Load_BrokenXml_FallsBackToDefault()
{
    var loaded = ConfigXml.Load(new StringReader("<Config><pluginEnabled>tr"), out var error);
    Assert.NotNull(error);
    Assert.True(loaded.pluginEnabled);
}

[Fact]
public void Load_UnknownElements_AreIgnored()
{
    // 参照元にあって CRC 版に無い項目 (sceneCaptureCompat) があっても、他の項目は読める
    var xml = "<?xml version=\"1.0\"?><Config><sceneCaptureCompat>true</sceneCaptureCompat><pluginEnabled>false</pluginEnabled></Config>";
    var loaded = ConfigXml.Load(new StringReader(xml), out var error);
    Assert.Null(error);
    Assert.False(loaded.pluginEnabled);
}

[Fact]
public void Load_MissingElements_KeepDefaults()
{
    var loaded = ConfigXml.Load(new StringReader("<?xml version=\"1.0\"?><Config />"), out var error);
    Assert.Null(error);
    Assert.True(loaded.pluginEnabled);
    Assert.Equal("Alt+P", loaded.GetKeyBindString(KeyBindType.PluginToggle));
    Assert.Equal(Config.DefaultPresetName, loaded.startupPresetName);
}
```

（ルート要素名 `Config` と、キー設定の読み書きメソッド名 `SetKeyBind` / `GetKeyBindString` は、参照元 `Config.cs` の実名へ合わせる。該当メソッドが無ければ、参照元がキーを保持している公開メンバーを直接読み書きする形にテストを直す。）

- [ ] **Step 2:** テスト実行 → Expected: コンパイルエラー（`ConfigXml` 未定義）
- [ ] **Step 3:** 参照元 `PluginUtils.cs`・`Config.cs`・`Manager/ManagerBase.cs`・`Manager/ConfigManager.cs` を複製し、名前空間を替える。`Config` から `sceneCaptureCompat` を削除し、`startupPresetName` の初期値を `Config.DefaultPresetName` にする。XML の読み書きを `ConfigXml` へ切り出し、`ConfigManager` はファイルの開閉とログだけを持つ
- [ ] **Step 4:** ビルド → エラー 0。テスト実行 → Expected: 4 件 PASS
- [ ] **Step 5:** コミット（`feat: 設定ファイルの読み書きとキーバインドを移植する`）

### Task 4: ウィンドウとエフェクト管理の枠（エフェクトは 0 個）

**Files:**
- Create: `src/PluginResources.cs`、`src/Resources/*.png`、`src/Manager/WindowManager.cs`、`src/MainWindow.cs`
- Create: `src/EffectSettings.cs`、`src/Manager/PostEffectManager.cs`、`src/Effects/EffectCategory.cs`、`src/Effects/EffectControllerBase.cs`、`src/Effects/PostEffectSettingsBase.cs`
- Modify: `src/Plugin.cs`、`src/Manager/ManagerBase.cs`

**Interfaces:**
- Consumes: Task 2 の GUI 基盤、Task 3 の `ConfigManager`
- Produces: `Plugin.instance.isEnable`（ウィンドウ表示の ON/OFF）、`WindowManager.instance`、`MainWindow`（モード: 「エフェクト」「プリセット」「設定」。参照元の「タイムライン」モードは持たない）、`GUIOption : GUIOptionBase`
- Produces: `EffectSettings.instance`（フィールドは `dirty` だけ）、`PostEffectManager.instance`（`controllers` は空、`ComponentOrder` は空配列、`Init()` / `PrepareAll()` / `LateUpdate()` / `isApplying` / `effectsEnabled` / `suspended` は参照元と同じ）、`EffectControllerBase` と `EffectControllerBase<TComponent, TSetting>`（参照元と同じ。`cameraObject` は `GameMain.MainCamera`（static）から取る）、`EffectCategory`、`PostEffectSettingsBase<T>` / `IPostEffectData`

- [ ] **Step 1:** 参照元 `COM3D25.PostEffects.Plugin.cs` を `src/Plugin.cs` へ移植する。変更点: `PluginBase` → `BaseUnityPlugin`、ギアメニュー関連（`AddGearMenu` / `RemoveGearMenu` / `UpdateGearMenu` / `gearMenuIcon`）を削除、`EditorStateClient` の購読呼び出しは残す（中身は Task 2 の何もしない実装）、`scene.name == "SceneTitle"` の判定は CRC のタイトルシーン名へ替える（実機の `scene_info` で確認。確認できなければこの分岐を削除する）、`PresetManager` の登録はまだ入れない（Task 7）
- [ ] **Step 2:** Files の残りを参照元から複製する。`EffectSettings` のフィールド、`PostEffectManager.Init` の登録、`ComponentOrder` の中身はすべて外し、枠だけにする（Task 5 以降で 1 行ずつ戻す）。`PostEffectManager` から `SceneCaptureCompat` への参照を外す
- [ ] **Step 3:** `MainWindow` から、タイムラインモードと `TimelineBridge` / `TimelineLayerGateDrawer` / `ScenePresetProvider` への参照、SceneCapture 取り込みボタンを外す。「プリセット」モードは、`PresetManager` が入る Task 7 まで「未実装」のラベル 1 行だけを描く（プリセット操作と起動時プリセット選択の描画メソッドは Task 7 で複製する）
- [ ] **Step 4:** ビルド → Expected: エラー 0。テスト実行 → 4 件 PASS
- [ ] **Step 5: 実機確認**（`restart-verify` で配備・再起動）
  - 4-a: ゲームウィンドウへ実際に `Alt+P` を送ってウィンドウが開閉する（キー送信ができない環境なら、その旨を記録して `eval_csharp` の `CRC3D3.PostEffects.Plugin.Plugin.instance.isEnable = true` で代用し、実キーの確認を `docs/progress.md` の「ユーザーの判断待ち」に書く）。`list_imgui_windows` に `PostEffects 0.1.0.0` があり、`screenshot` の `window` 指定で崩れていない
  - 4-b: 「設定」モードで UI 倍率を変え、ゲームを終了すると `BepInEx\config\PostEffects.xml` に保存されている
  - 4-c: ウィンドウ上でのクリック・ホイールがゲーム側（カメラ操作）へ抜けない。抜ける場合は、参照元の入力遮断（`UICamera` / NGUI 前提）を CRC の入力系（`UltimateOrbitCamera` と uGUI）へ合わせて直し、直し方を `docs/crc-porting-notes.md` に書く
- [ ] **Step 6:** コミット（`feat: メインウィンドウとエフェクト管理の枠を移植する`）

### Task 5: 描画ホストと最初のエフェクト 1 種（セピア）

**Files:**
- Create: `src/Rendering/LegacyEffectInvoker.cs`、`src/Rendering/EffectChainPlanner.cs`、`src/Rendering/LegacyEffectPass.cs`、`src/Rendering/LegacyEffectHost.cs`
- Create: `src/Effects/EffectShaders.cs`、`CharacterMask.cs`、`SepiaToneEffect.cs`、`SepiaController.cs`
- Modify: `src/Plugin.cs`、`src/EffectSettings.cs`、`src/Manager/PostEffectManager.cs`、`src/Effects/EffectControllerBase.cs`
- Test: `tests/.../LegacyEffectInvokerTests.cs`、`tests/.../EffectChainPlannerTests.cs`

**Interfaces:**
- Produces:

```csharp
public enum EffectStage { AfterOpaque, AfterPostProcess }

// 型ごとの呼び出し口。該当メソッドが無い項目は null
public sealed class LegacyEffectEntry
{
    public Action<object, RenderTexture, RenderTexture> renderImage; // OnRenderImage(RenderTexture, RenderTexture)
    public Action<object> preCull;                                    // OnPreCull()
    public Action<object> preRender;                                  // OnPreRender()
    public EffectStage stage;                                         // OnRenderImage に [ImageEffectOpaque] が付いていれば AfterOpaque
}

public static class LegacyEffectInvoker
{
    // 結果は型ごとにキャッシュする。OnRenderImage を持たない型は renderImage == null
    public static LegacyEffectEntry Get(Type type);
}

public static class EffectChainPlanner
{
    // components は GetComponents の戻り順。result を Clear してから、
    // 「isEnabled かつ !isFaulted かつ assembly に属する型で、renderImage != null かつ stage が一致」のものを入力順で入れる
    public static void Plan<T>(IList<T> components, EffectStage stage, Func<T, Type> typeOf,
        Func<T, bool> isEnabled, Func<T, bool> isFaulted, Assembly assembly, List<T> result);
}

public sealed class LegacyEffectHost
{
    public static LegacyEffectHost instance { get; }
    public void Install();                          // beginCameraRendering を購読
    public void Uninstall();                        // 購読解除、一時 RT の解放、故障記録の消去
    public bool IsFaulted(Component component);
    public void MarkFaulted(Component component, Exception e);  // 初回だけエラーログを出す
    public void ClearFault(Component component);    // EffectControllerBase<,>.Restore から呼ぶ（OFF→ON で再試行できる）
    internal int lastEnqueuedFrame;                 // 最後にパスを積んだ Time.frameCount（実機確認用）
}
```

- Consumes: Task 4 の `PostEffectManager.isApplying` / `controllers`、`EffectControllerBase.effectEnabled`

- [ ] **Step 1: 失敗するテストを書く**（直リンクは `LegacyEffectInvoker.cs` と `EffectChainPlanner.cs` だけ）

```csharp
// LegacyEffectInvokerTests.cs
class WithRender { public int calls; private void OnRenderImage(RenderTexture s, RenderTexture d) { calls++; } }
class WithHooks { public string log = ""; private void OnPreCull() { log += "c"; } private void OnPreRender() { log += "r"; }
                  private void OnRenderImage(RenderTexture s, RenderTexture d) { } }
class Opaque { [ImageEffectOpaque] private void OnRenderImage(RenderTexture s, RenderTexture d) { } }
class NoRender { }
class Derived : WithRender { }

[Fact] public void Get_InvokesPrivateOnRenderImage() { var o = new WithRender(); LegacyEffectInvoker.Get(typeof(WithRender)).renderImage(o, null, null); Assert.Equal(1, o.calls); }
[Fact] public void Get_FindsHooks() { var o = new WithHooks(); var e = LegacyEffectInvoker.Get(typeof(WithHooks)); e.preCull(o); e.preRender(o); Assert.Equal("cr", o.log); }
[Fact] public void Get_OpaqueAttribute_SetsAfterOpaqueStage() { Assert.Equal(EffectStage.AfterOpaque, LegacyEffectInvoker.Get(typeof(Opaque)).stage); }
[Fact] public void Get_NoAttribute_IsAfterPostProcess() { Assert.Equal(EffectStage.AfterPostProcess, LegacyEffectInvoker.Get(typeof(WithRender)).stage); }
[Fact] public void Get_NoRenderMethod_AllHooksNull() { var e = LegacyEffectInvoker.Get(typeof(NoRender)); Assert.Null(e.renderImage); Assert.Null(e.preCull); Assert.Null(e.preRender); }
[Fact] public void Get_PrivateMethodOnBaseClass_IsFoundAndInvokedOnDerivedInstance() { var o = new Derived(); LegacyEffectInvoker.Get(typeof(Derived)).renderImage(o, null, null); Assert.Equal(1, o.calls); }
[Fact] public void Get_SameType_ReturnsCachedEntry() { Assert.Same(LegacyEffectInvoker.Get(typeof(WithRender)), LegacyEffectInvoker.Get(typeof(WithRender))); }

// EffectChainPlannerTests.cs（T は record Item(Type type, bool enabled, bool faulted) で代用）
[Fact] public void Plan_KeepsComponentOrder_AndSkipsDisabled()   // [A(on), B(off), C(on)] → [A, C]
[Fact] public void Plan_SplitsByStage()                           // Opaque 型は AfterOpaque だけに、他は AfterPostProcess だけに出る
[Fact] public void Plan_SkipsTypesFromOtherAssemblies()           // typeof(string) を混ぜても出ない
[Fact] public void Plan_SkipsTypesWithoutOnRenderImage()
[Fact] public void Plan_Faulted_IsSkipped_OthersRemain()          // [A(on), B(on, faulted), C(on)] → [A, C]
[Fact] public void Plan_ClearsResultBeforeFilling()               // result に残骸があっても結果だけになる
[Fact] public void Plan_Empty_LeavesResultEmpty()
```

- [ ] **Step 2:** テスト実行 → Expected: コンパイルエラー（型未定義）
- [ ] **Step 3:** `LegacyEffectInvoker` と `EffectChainPlanner` を実装する。メソッド探索は `BindingFlags.Instance | NonPublic | Public | DeclaredOnly` で、見つからなければ基底クラスへ遡る。呼び出し口は次の形で作る（`object` を第 1 引数に取るデリゲートへ直接束縛する形は採らない。開いたインスタンスデリゲートの第 1 引数は宣言型と互換でなければならず、束縛に失敗する。毎フレーム `MethodInfo.Invoke` も採らない。引数配列の確保が毎フレーム起きる）:

```csharp
// method.DeclaringType を TDecl として MakeGenericMethod で呼ぶ
static Action<object, RenderTexture, RenderTexture> BindRender<TDecl>(MethodInfo method) where TDecl : class
{
    var typed = (Action<TDecl, RenderTexture, RenderTexture>)Delegate.CreateDelegate(
        typeof(Action<TDecl, RenderTexture, RenderTexture>), method);
    return (target, src, dst) => typed((TDecl)target, src, dst);
}
// OnPreCull / OnPreRender 用の BindHook<TDecl>（Action<TDecl> → Action<object>）も同じ形
```

- [ ] **Step 4:** テスト実行 → Expected: 18 件 PASS（Task 3 の 4 件 + 14 件）
- [ ] **Step 5:** `LegacyEffectPass`（`ScriptableRenderPass`）を実装する。`EffectStage` ごとに 1 インスタンスで、一時 RT も各インスタンスが自分の分を持つ。`renderPassEvent` は `AfterOpaque` → `RenderPassEvent.AfterRenderingSkybox`、`AfterPostProcess` → `RenderPassEvent.AfterRenderingPostProcessing`。`Execute` の手順:
  1. カメラ色（`renderer.cameraColorTargetHandle`）と同じ記述子から `msaaSamples = 1`・`depthBufferBits = 0` の一時 RT を 2 枚（A・B）取る（`RenderTexture.GetTemporary`）
  2. `cmd.Blit(カメラ色, A)` → `context.ExecuteCommandBuffer(cmd)` → **`cmd.Clear()`** → `context.Submit()`
  3. `src = A, dst = B` から始め、対象コンポーネントを順に `entry.renderImage(component, src, dst)` で呼ぶ。**成功したときだけ** `src` と `dst` を入れ替える。例外を投げたら `LegacyEffectHost.MarkFaulted(component, e)` を呼び、入れ替えずに次へ進む（後続は直前に成功した結果を入力に取る）
  4. `cmd.Blit(src, カメラ色)` の後、`cmd.SetRenderTarget(renderer.cameraColorTargetHandle, renderer.cameraDepthTargetHandle)` で色・深度の描画先を戻す（即時の `Graphics.Blit` と `cmd.Blit` は描画先を変えたままにするが、URP は自分の記録と同じ描画先なら再設定を省くため、後続の半透明描画が別の RT へ描く恐れがある）→ `context.ExecuteCommandBuffer(cmd)` → `cmd.Clear()`
  5. 一時 RT は `OnCameraCleanup` で返す。Execute 内で返す形は採らない。4 の Blit が実行される前に別の確保で中身が上書きされうる。`Execute` の途中で例外が出ても `OnCameraCleanup` で 1 回だけ返るよう、返却後はフィールドを null にする
- [ ] **Step 6:** `LegacyEffectHost` を実装する。`beginCameraRendering(context, camera)` で次の順に判定し、当てはまれば何もせず戻る: `PostEffectManager.instance.isApplying` が false／`effectEnabled` な controller が 0 個／`camera` が `GameMain.MainCamera?.camera` と一致しない。通過したら、カメラの `GetComponents<MonoBehaviour>(List)`（再利用リストへ入れる非確保版）から `EffectChainPlanner.Plan` で 2 段分を再利用リストへ作り、空でない段のパスだけ `scriptableRenderer.EnqueuePass` して `lastEnqueuedFrame` を更新する。積む直前に、両段の対象コンポーネントの `preCull` → `preRender` をコンポーネント順で呼ぶ。ここでの例外も `MarkFaulted` し、そのコンポーネントをそのフレームの対象から外す
- [ ] **Step 7:** 参照元 `Effects/EffectShaders.cs`・`CharacterMask.cs`・`SepiaToneEffect.cs`・`SepiaController.cs` を複製して名前空間を替え、`EffectSettings.sepia`・`PostEffectManager.Init` のセピアの登録・`ComponentOrder` の `sepia` を戻す。変更点:
  - `EffectControllerBase<,>.Restore` の先頭で `LegacyEffectHost.instance.ClearFault(_component)` を呼ぶ
  - `CharacterMask.Render` は、この計画では何も描かず戻る（マスク RT を作らない）。`public static bool isAvailable => false;` を足し、クラス先頭の `<summary>` に「マスクの描画は計画 5 で実装する」と書く。結果として `excludeCharacters` を立てても全体へ掛かる
  - `SepiaController.DrawContent` の「キャラに適用しない」トグルは、`CharacterMask.isAvailable` が false の間は操作不可で描き、ラベルに「（未対応）」を付ける。以後この計画で複製する controller の同じトグルも同様にする
  - `EffectShaders.ShaderDir` は `PluginUtils.UserDataPath\PostEffects\Shaders`
- [ ] **Step 8:** `Plugin` の初期化に `LegacyEffectHost.instance.Install()` を、`OnDestroy` に `Uninstall()` を足す
- [ ] **Step 9:** ビルド → エラー 0。テスト実行 → 18 件 PASS
- [ ] **Step 10: 実機確認**（`restart-verify` で配備・再起動し、セーブをロードして SceneWorld に入る）
  - 5-a: ウィンドウでセピアを ON → `screenshot` で 3D 画面がセピアになり、ゲーム UI（会話枠・メニュー）は元の色のまま。ウィンドウを閉じてもセピアは掛かったまま
  - 5-b: OFF → 元の絵に戻る。`eval_csharp` でカメラ上の `SepiaToneEffect` が `enabled == false`
  - 5-c: `tail_log` にエラー・例外が無い
  - 5-d: ゲーム終了 → `plugins\CRC3D3.PostEffects.Plugin\PostEffects\Shaders` を一時的に別名へ変えて起動 → セピア ON でも画面は素通しで、「シェーダーバンドルが見つかりません」のエラーが 1 回だけ出て、10 秒後も増えていない。続けて、フォルダ名を戻し `imageeffects` を 1KB のゴミファイルへ差し替えて起動 → 同じく素通しで、エラーログが増え続けない（Unity 自身が出すログの件数は記録だけする）→ 元のファイルへ戻す（差し替え前に退避し、戻した後にサイズが元と同じことを確認）
  - 5-e: 故障の隔離。`eval_csharp` でカメラ上の `SepiaToneEffect.shader` に、パス 0 が無い状況を作れるなら作り、作れなければ `LegacyEffectHost.instance.MarkFaulted(component, new Exception("test"))` を直接呼ぶ。期待: エラーログは 1 回、画面は素通し、100 フレーム後もログが増えない。セピアを OFF → ON すると再び掛かる
- [ ] **Step 11:** コミット（`feat: URP 上で OnRenderImage を呼び直す描画ホストとセピアを追加する`）

### Task 6: 残り 4 種の追加と、連結・復元・不透明直後の位置の検証

**Files:**
- Create: `src/Effects/` に `VignettingEffect.cs`、`VignettingController.cs`、`WhiteBalanceEffect.cs`、`WhiteBalanceController.cs`、`CasSharpenEffect.cs`、`CasSharpenController.cs`、`GTToneMapEffect.cs`、`GTToneMapController.cs`
- Modify: `src/EffectSettings.cs`、`src/Manager/PostEffectManager.cs`
- Create: `docs/crc-porting-notes.md`

**Interfaces:**
- Consumes: Task 4・5 の `EffectControllerBase<TComponent, TSetting>`、`PostEffectManager` の登録と `ComponentOrder`
- Produces: `EffectSettings.vignetting` / `whiteBalance` / `casSharpen` / `gtToneMap`（型と XML 名は参照元と同じ）

- [ ] **Step 1:** 上のファイルを参照元から複製し、`EffectSettings` のフィールド・`PostEffectManager.Init` の登録・`ComponentOrder` の該当行（参照元と同じ相対順: `vignetting` → `whiteBalance` → `gtToneMap` → `sepia` → `casSharpen`）を戻す。`VignettingController` の `gameEffectDisabled`（ゲーム標準ビネットの無効化）は、XML の項目を残して何もしない実装にし、GUI に出さない（`canDisableGameEffect => false`）
- [ ] **Step 2:** ビルド → エラー 0。テスト実行 → 18 件 PASS
- [ ] **Step 3: 実機確認**（配備・再起動・ロード）。最初に、全エフェクト OFF の状態で基準のスクリーンショットと、カメラ状態（`UniversalAdditionalCameraData` の `requiresDepthTexture` / `requiresColorTexture` / `renderPostProcessing` / `antialiasing`、`Camera.allowHDR` / `allowMSAA` / `depthTextureMode`）を控える
  - 6-a: 各エフェクトを 1 つずつ ON/OFF して `screenshot`。真っ黒・上下反転・色化け・UI への漏れが無い。ガンマ色空間 + HDR バッファで白飛び・暗転が出るものは、該当エフェクトと症状を `docs/crc-porting-notes.md` に書いて直す
  - 6-b: 連結。1 個（セピア）、2 個（セピア + ビネット）、3 個（セピア + ビネット + CAS シャープ）のそれぞれで、ON にしたものが全部画面に効いていること（2 個のときに元の絵へ戻っていないこと）を `screenshot` で確認。3 個のとき `eval_csharp` で、カメラ上の並びが `ComponentOrder` の順（ビネット → セピア → CAS シャープ）であること
  - 6-c: シーンを遷移させる（タイトルへ戻る → 再ロード、または別シーンへ移動）。`tail_log` に例外が無く、遷移後のカメラでエフェクトが効いている
  - 6-d: 全エフェクト OFF。数フレーム待ち、`LegacyEffectHost.instance.lastEnqueuedFrame` が進んでいないこと、控えたカメラ状態と全項目が一致すること、基準のスクリーンショットと見た目が同じこと
  - 6-e: エフェクト ON のまま `UnityEngine.Screen.SetResolution(1280, 720, false)` → 数フレーム後に `screenshot`、元の解像度へ戻して再度 `screenshot`。崩れ・例外が無い
- [ ] **Step 4: 不透明直後の位置と 2 段同時の検証**（設計書のリスク「パス内の `context.Submit()`」）。`eval_csharp` で一時的に `LegacyEffectInvoker.Get(typeof(SepiaToneEffect)).stage = EffectStage.AfterOpaque` とし、セピア（不透明直後）とビネット（ポスト処理後）を同時に ON にする。期待: 不透明物とスカイボックスだけがセピアになり、半透明物（髪の透過部分・エフェクト類）と UI は元の色で、半透明物が不透明物に正しく隠れ、ビネットは画面全体に掛かる。結果を `docs/crc-porting-notes.md` に「不透明直後の位置: 可 / 不可（症状）」「2 段同時: 可 / 不可（症状）」として書き、`stage` を元へ戻す。不可だった場合はこの計画では直さず、計画 3 の冒頭で扱う課題として同ファイルに残す（計画 1 の 5 種はどれも不透明直後を使わない）
- [ ] **Step 5:** コミット（`feat: 単純なエフェクト 4 種を追加し描画ホストの検証結果を記録する`）

### Task 7: プリセットの保存・読込

**Files:**
- Create: `src/PostEffectsPreset.cs`、`src/PresetXml.cs`、`src/Manager/PresetManager.cs`
- Modify: `src/Plugin.cs`、`src/MainWindow.cs`
- Test: `tests/.../PresetXmlTests.cs`

**Interfaces:**
- Consumes: `EffectSettings`（Task 5・6）、`Config.startupPresetName` / `Config.DefaultPresetName`（Task 3）
- Produces: `PresetManager.instance`（参照元と同じ公開メンバー。保存先は `PluginUtils.UserDataPath\PostEffects\Presets`。`DefaultPresetName` は `Config.DefaultPresetName` を返す）、`PostEffectsPreset`（XML のルート要素名・フィールド名は参照元と同じ。フィールドは移植済みエフェクトの分だけ）、`static PostEffectsPreset PresetXml.Load(TextReader reader, out string error)`（文法が壊れていれば null と理由を返す）/ `static void PresetXml.Save(PostEffectsPreset preset, TextWriter writer)`
- **起動時の挙動は参照元と同じ**: 起動時に `config.startupPresetName` のプリセットを読み込む。前回終了時の未保存の編集は引き継がない（新しい自動保存は足さない）

- [ ] **Step 1: 失敗するテストを書く**（直リンクは `PostEffectsPreset.cs`・`PresetXml.cs` と、5 種の `*Setting` クラスの定義。`*Setting` が controller と同じファイルにあってテストへリンクできない場合は、`*Setting` クラスを `src/Effects/<名前>Setting.cs` へ分ける）

```csharp
[Fact]
public void Load_Com3d2SamplePreset_ReadsPortedEffectValues_IgnoresOthers()
{
    // 同梱の COM3D2 版プリセットをそのまま読む。未移植エフェクトの要素は無視される
    var path = Path.Combine(RepoRoot, "assets", "PostEffects", "Presets", "サンプル1.xml");
    using var reader = new StreamReader(path);
    var preset = PresetXml.Load(reader, out var error);
    Assert.Null(error);
    // 期待値は サンプル1.xml の <vignetting> と <sepia> に書かれている実際の値を写す
    // （enabled と、既定値と異なる数値を 1 つ以上ずつ）
    Assert.Equal(/* XML の値 */, preset.vignetting.enabled);
    Assert.Equal(/* XML の値 */, preset.vignetting.intensity);
    Assert.Equal(/* XML の値 */, preset.sepia.enabled);
}

[Fact]
public void SaveThenLoad_RoundTripsEnabledAndValue()
{
    var preset = new PostEffectsPreset();
    preset.sepia.enabled = true;
    preset.vignetting.intensity = 0.37f;
    var sw = new StringWriter();
    PresetXml.Save(preset, sw);
    var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error);
    Assert.Null(error);
    Assert.True(loaded.sepia.enabled);
    Assert.Equal(0.37f, loaded.vignetting.intensity);
}

[Fact]
public void Load_MissingFields_KeepsDefaults()
{
    var loaded = PresetXml.Load(new StringReader("<?xml version=\"1.0\"?><PostEffectsPreset />"), out var error);
    Assert.Null(error);
    Assert.False(loaded.sepia.enabled);
    Assert.Equal(new PostEffectsPreset().vignetting.intensity, loaded.vignetting.intensity);
}

[Fact]
public void Load_BrokenXml_ReturnsNullWithError()
{
    var loaded = PresetXml.Load(new StringReader("<PostEffectsPreset><sepia>"), out var error);
    Assert.Null(loaded);
    Assert.NotNull(error);
}
```

（`RepoRoot` はテストアセンブリの場所から `CRC3D3.PostEffects.Plugin.csproj` のあるフォルダまで遡って求めるヘルパー。`intensity` は参照元 `VignettingSetting` の実在するフィールド名へ合わせる。サンプル 1 のビネットが既定値のままなら、既定値と異なる値を持つ別の移植済みエフェクトか別のサンプルプリセットで検証する。）

- [ ] **Step 2:** テスト実行 → Expected: コンパイルエラー（`PresetXml` 未定義）
- [ ] **Step 3:** 参照元 `PostEffectsPreset.cs`・`Manager/PresetManager.cs` を複製する。フィールドは移植済みエフェクトの分だけ残す。XML の読み書きを `PresetXml` へ切り出す。読込に失敗したプリセットは現在の設定を変えず、エラーログを出す。`ScenePresetProvider`・タイムライン・SceneCapture 取り込みへの参照を外す。`Plugin` の初期化で `PresetManager` を registry へ登録し、`MainWindow` の「プリセット」モードの描画（プリセット操作・起動時プリセット選択）を参照元から複製して「未実装」ラベルと置き換える
- [ ] **Step 4:** ビルド → エラー 0。テスト実行 → Expected: 22 件 PASS
- [ ] **Step 5: 実機確認**（配備・再起動・ロード）
  - 7-a: セピアとビネットを調整 → プリセットを `テスト1` で保存 → 両方 OFF → `テスト1` を読込 → 保存時の絵に戻る
  - 7-b: `テスト1` を起動時プリセット（「既定」）に指定 → セピアを OFF にして保存せずゲームを再起動 → 起動後は `テスト1` の状態（セピア ON）で始まる。未保存の編集（OFF）は引き継がれない
  - 7-c: 同梱のサンプルプリセットを順に読み込んでも例外が出ない（未移植エフェクトは無視される）
  - 確認後、起動時プリセットの指定を既定へ戻し、`テスト1` のプリセットファイルを削除する
- [ ] **Step 6:** コミット（`feat: プリセットの保存と読込を移植する`）

### Task 8: 最終確認

- [ ] **Step 1:** ビルド（警告を読み、複製コード由来でない新規の警告は直す）とテスト実行 → Expected: エラー 0、22 件 PASS
- [ ] **Step 2:** `code-review` スキルでブランチ全体をレビューし、指摘の取捨・修正はスキルに従う
- [ ] **Step 3:** 修正があれば再ビルド・再テストし、実機で 5-a・6-b・6-d・7-a を再確認する
- [ ] **Step 4:** `commit` スキルでコミットする
- [ ] **Step 5:** `docs/crc-porting-notes.md` の内容（入力遮断の直し方、HDR/ガンマで出た症状、不透明直後の位置と 2 段同時の可否、実キー入力など未確認で残った項目）が計画 2 以降の前提として読める形になっていることを確かめ、`docs/progress.md` の「計画の状態」で計画 1 を完了にして「次にやること」を「計画 2 を書く」にする

## レビュー却下メモ

- （却下なし。plan-reviewer の指摘 R1〜R16 はすべて取り込んだ。R13 のうち「RT 確保途中の失敗の実機確認」は故障を作る手段が無いため、Task 5 Step 5-5 の「返却後に null にして 1 回だけ返す」という実装上の契約として取り込み、実機確認には入れていない — 未確認のまま見送り）
