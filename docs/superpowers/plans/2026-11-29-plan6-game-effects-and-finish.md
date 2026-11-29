# CRC3D3.PostEffects.Plugin 計画 6: ゲーム内蔵エフェクト・取り込み・仕上げ Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task（このワークスペースでは subagent-driven-development を使わない）. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 参照元の「ゲーム標準エフェクト無効化」（`gameEffect`）を CRC の内蔵エフェクト（レンダラー機能 6 種と Volume の `Bloom`）へ向け直し、SceneCapture のプリセット取り込みをファイルから使えるようにする。同梱サンプルプリセット 9 本の見た目を確かめ、README・LICENSE・THIRD-PARTY-NOTICES と `docs/` を仕上げて、設計書「2. ゴール」の全項目を実機で確かめる。

**Architecture:** 内蔵エフェクトの止め方は「スイッチ」（`IGameEffectSwitch`。対象を探す・今の有効状態を読む・書く）にまとめ、`GameEffectController` が毎フレーム、止めるべきスイッチだけを `false` にする。元の値は計画 5 の `OverrideTracker<object, bool>` で覚え、止める理由が消えたら・OFF・`RestoreAll` で戻す。レンダラー機能は実行時のインスタンス（`ScriptableRendererFeature.SetActive`）、Volume の `Bloom` は実行時のプロファイルの `active` だけを触る（アセットのファイルは書き換えない。Task 1 で触ってよい形を確かめる）。SceneCapture の取り込みは参照元の `SceneCaptureImporter`（`<Effects>` だけを読む純粋な変換）をそのまま移し、CRC には SceneEditor が無いので、プリセット画面に「SceneCapture から取り込む」（決まったフォルダの XML を選んで適用）を足す。

**Tech Stack:** C#（`netstandard2.1`）、BepInEx 5.4.21、Unity 2022.3.62 / URP 14、xUnit（`net9.0`）、実機確認は MCP `crc3d3-devbridge`。

**Spec:** `docs/superpowers/specs/2026-11-29-postfx-port-design.md`（2、5.3(6)、6 の段階 7・8、7）。範囲は `docs/roadmap.md` の「計画 6」。前提は `docs/crc-porting-notes.md`（特に「計画 6 への申し送り」）と `docs/progress.md` の「裁定」。

## この計画の対象

| Task | 対象 | 中身 |
|---|---|---|
| 1 | 実機調査 | 内蔵レンダラー機能 6 種と Volume の `Bloom` の在りか・型・有効フラグ、ゲームが書き戻すか、シーン遷移での入れ替わり |
| 2 | `gameEffect` | 内蔵エフェクトのスイッチ、`GameEffectController`、`bloom.gameEffectDisabled` と新しい 5 項目 |
| 3 | SceneCapture 取り込み | `SceneCaptureImporter`、`PresetManager.ApplySceneCaptureXml`、プリセット画面の取り込み |
| 4 | サンプルプリセット | 同梱 9 本の見た目と例外の確認 |
| 5 | 文書 | `README.md`・`LICENSE`・`THIRD-PARTY-NOTICES.md`・`docs/` の整理 |
| 6 | 最終確認 | 設計書「2. ゴール」の実機確認と code-review |

## Global Constraints

- 計画 1〜5 の Global Constraints をすべて引き継ぐ（作業場所は main、参照元は読むだけ、名前空間、XML の要素名と値の意味を変えない、関数内コメントは「なぜ他の案を採らなかったか」だけ、URP アセットを書き換えない、Releases へ公開しない、`restart-verify` での実機確認、コミットは `commit` スキル、逆コンパイル結果を取り込まない）
- ビルドは `dotnet build -p:GameDir="D:\CRC 3D 3"`、テストは `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`。各 Task の終わりでビルド（エラー 0・警告 0）とテストが通ること
- 内蔵エフェクトは**実行時のインスタンスの有効フラグだけ**を書く（パラメーターは上書きしない。設計書 5.3(6)）。書き換えた対象と元の値は `OverrideTracker` で覚え、`gameEffect` の OFF・対象の項目の OFF・`effectsEnabled = false`・`PostEffectManager.RestoreAll` のどれでも戻す。アセットのファイル（`.asset`）や `UniversalRenderPipelineAsset` の設定は変えない
- `gameEffect` が OFF、または止める項目が 1 つも立っていないフレームは、内蔵エフェクトに一切触らない（探すこともしない。アンチゴール「全部 OFF で絵や負荷が変わる」）
- 新しい XML の項目は既定で「触らない」（`false`）。その項目を持たないプリセット（COM3D2 版のもの・同梱サンプル）を読んでも「触らない」のまま。既存の `bloom.gameEffectDisabled`・`vignetting.gameEffectDisabled` の要素名と意味は変えない（`vignetting` は CRC に相手が無いので何もしない。GUI にも出さない）
- SceneCapture の取り込みは参照元と同じく「全リセット後に `<Effects>` にある Def だけを埋める」。`<Effects>` が無い・空なら設定を変えない。`SceneCaptureCompat`（併用対策）は入れない
- 実機確認は次のことだけを行い、確認の後に戻す: 設定の ON/OFF と値の変更（eval）、取り込み用フォルダへの試験用 XML の配置と削除、プリセットの読み込み。ゲーム内でセーブしない
- 再現できない・同じ見た目にならないものは自分で外さず、`docs/progress.md` の「ユーザーの判断待ち」に書いて次へ進む

## Review Focus

1. `gameEffect` を ON にして項目を立てる → OFF に戻す・項目だけ OFF にする・プラグインを無効化（`effectsEnabled = false`）・シーン遷移でレンダラーやプロファイルが入れ替わる → 触った対象がすべて元の有効状態に戻る。入れ替わりで対象の一覧から外れた古い対象は、生きていればその場で元へ戻して手放し、壊れていれば記録だけ捨てる（例外を出さない）。項目が立っていれば新しい対象も止める（Task 2 のテスト `Suppressor_*` と実機の 2-n・2-o）
2. ゲームが自分で内蔵エフェクトを ON/OFF する（オプション画面・シーン・演出）→ `gameEffect` が OFF の間はゲームの操作がそのまま効く。ON の間に止めた対象は、OFF の後に「止め始めたときの値。ただし止めている間にゲームが true を書いたのを観測したら、その値」へ戻す（設計書 5.3(6) の「取得時の値を覚えて戻す」に、計画 5 の `OverrideTracker` の観測を足したもの）。止めている間にゲームが同じ false を書いても区別できず、OFF の後に止める前の true へ戻る。これは既知の制約として扱い、Task 1 でゲームがこれらのフラグを書くか・いつ書くかを調べて、書くなら影響を「ユーザーの判断待ち」に書く（Task 2 のテスト `Suppressor_SameValueWriteByGame_IsNotDetected` が制約を固定する）
3. 項目を持たない古い XML・COM3D2 版のプリセット・同梱サンプルを読む → 新しい 5 項目は `false`（触らない）、`bloom.gameEffectDisabled` は書いてあるとおり（Task 2 のテスト `GameEffect_MissingNewFields_DefaultToFalse`）
4. 壊れた・想定外の SceneCapture XML（XML として読めない、`<Effects>` が無い・空、知らない Def、型の合わない値、色・ベクトル・カーブの書式違い。参照元で個別の変換関数を通る項目を含む）→ 例外で設定を壊さず、読めない XML は false、`<Effects>` 無し・空は true で設定そのまま（未保存扱いにもしない）、知らない Def と読めない値は「未対応の項目」として 1 行のログにまとめて残りを適用（Task 3 のテスト）
5. 取り込み用フォルダが無い・空・XML 以外のファイルがある・同名のプリセットがある・一覧を出した後にファイルが消えた → フォルダは作るだけで例外なし、一覧は `.xml` だけ、取り込みはプリセットファイルを作らず現在の設定を変えて未保存扱いにする。消えたファイルは false とログで、設定は変えない（Task 3 の実機 3-m・3-n）

---

## 各 Task 共通の実機確認

計画 2〜5 の x-a〜x-o のうち、その Task に当てはまるものを使う（`restart-verify` で配備・再起動し、`D:\CRC 3D 3\SaveData\` で更新日時が最も新しいスロットをロード）。加えて:

- x-p: 内蔵エフェクトの状態の一覧。Task 1 で作る eval の式（各スイッチの対象の数と有効フラグ）を、操作の前後で読んで比べる

---

### Task 1: 実機調査

**Files:**
- Modify: `docs/crc-porting-notes.md`（「計画 6 の調査」を新しく足す）、`docs/progress.md`

**Interfaces:**
- Produces（Task 2 が読む事実。すべて `docs/crc-porting-notes.md` に書く）:
  - メインカメラのレンダラー（`UniversalAdditionalCameraData.scriptableRenderer`）の機能一覧への届き方（`ScriptableRendererData.rendererFeatures` は内部のため、どの型・メンバーをリフレクションで読むか）。各機能の型名・`name`・`isActive`・並び。設計書 3 の 7 種（`URPBloomEffect`×2、`URPSepiaEffect`、`URPMonochromeEffect`、`URPNoiseEffect`、`URPKawaseBlurEffect`、`URPHueSaturationEffect`）がどれか
  - 各機能が実際に絵を変えているか（既定で `isActive` が true か、パラメーターが 0 で効いていないだけか）と、`SetActive(false)` で画面がどう変わるか（ON/OFF のスクリーンショット）
  - Volume の `Bloom`: どの Volume（グローバルか、どの GameObject か）・どのプロファイルにあるか、`VolumeProfile` が実行時のインスタンスか共有のアセットか、`Bloom.active` と `intensity` の値、`active = false` で画面が変わるか
  - ゲームが有効フラグを書き戻すか: `SetActive(false)`・`Bloom.active = false` の後、数百フレーム・シーン遷移（エレベーターなど別のシーンへの移動はしない。セーブの読み直しで代える）・オプション画面を開く操作の後に値が戻るか（`watch_add` で追う）。書き戻す場合は、どこで書くか（型・メソッド名だけ。逆コンパイル結果は写さない）
  - セーブの読み直しでレンダラー・機能・プロファイルのインスタンスが入れ替わるか（`GetInstanceID` で比べる）。入れ替わるなら、古いインスタンスが生きたまま残るか（Review Focus 1）
  - ゲームが有効フラグを書くなら、止めている間に同じ false を書く場面があるか（Review Focus 2 の制約が実際に効くか）
  - x-p の eval の式

- [ ] **Step 1:** 上の各項目を eval・`watch_add`・スクリーンショットで調べ、`docs/crc-porting-notes.md` に書く。触った値は調べ終わったら元へ戻す
- [ ] **Step 2:** 調べた結果が下の Task 2 の前提（実行時のインスタンスの有効フラグだけで止められる・戻せる）と食い違うものは、設計書 5.3(6) に照らして決め、`docs/progress.md` の「裁定」に書く。止め方が見つからない内蔵エフェクトは「ユーザーの判断待ち」に書き、Task 2 ではその項目を GUI に「（未対応）」で出す
- [ ] **Step 3:** コミット（`docs: 計画 6 の実機調査を記録する`）

### Task 2: gameEffect（内蔵エフェクトの無効化）

**Files:**
- Create: `src/Effects/GameEffectController.cs`（参照元を複製して下の変更点を入れる。関数内のコメントは規約どおり「なぜ他の案を採らないか」だけに直す）、`src/Effects/GameEffectSetting.cs`、`src/Effects/GameEffectSwitches.cs`（`IGameEffectSwitch` と、Task 1 で決めた対象ごとの実装: レンダラー機能を型名で探すもの、Volume の `Bloom`）、`src/Effects/GameEffectSuppressor.cs`（Unity に依存しない、項目ごとの止める・戻すの記録。テストから使う）
- Modify: `src/Effects/BloomController.cs`（`canDisableGameEffect` と `gameEffectDisabled` を戻す）、`src/Effects/EffectControllerBase.cs`（必要なら `SuppressGameEffect` を外す）、`src/EffectSettings.cs`・`src/PostEffectsPreset.cs`・`src/Manager/PostEffectManager.cs`（`Other` の末尾に `gameEffect` を登録。参照元と同じく `ComponentOrder` には入れない）、テストの csproj
- Test: `tests/CRC3D3.PostEffects.Plugin.Tests/GameEffectTests.cs`、`PresetXmlTests.Preset_HasFieldForPortedEffect` に `gameEffect`

**Interfaces:**
- Consumes: 計画 5 の `OverrideTracker<TKey, TValue>`（`Apply(key, Func<TKey,TValue>, Action<TKey,TValue>, value)`・`Prune`・`RestoreAll`）
- Produces:
  - `public class GameEffectSetting { public bool enabled; public bool sepiaDisabled; public bool monochromeDisabled; public bool noiseDisabled; public bool blurDisabled; public bool hueSaturationDisabled; }`（XML の要素名 `gameEffect`。参照元は `enabled` だけ。足す 5 項目は既定 `false`）
  - `public interface IGameEffectSwitch { string label { get; } void CollectTargets(List<UnityEngine.Object> targets); bool ReadActive(UnityEngine.Object target); void WriteActive(UnityEngine.Object target, bool active); }`
  - `public static class GameEffectPolicy { public static bool ShouldSuppress(bool controllerEnabled, bool itemDisabled); }` … `gameEffect` が ON で、その項目が立っているときだけ true。参照元の「プラグイン側のブルームが有効な間は抑制しない」は採らない（参照元はゲームのブルームのコンポーネントをプラグインが使い回していたが、CRC のブルームは自前のコンポーネントで、ゲームのブルームとは別に掛かるため）。裁定として台帳へ
  - `public sealed class GameEffectSuppressor<TTarget> where TTarget : class`:
    - `void Sync(int item, bool suppress, IReadOnlyCollection<TTarget> currentTargets, Func<TTarget, bool> read, Action<TTarget, bool> write, Func<TTarget, bool> isAlive)` … 項目ごとに `OverrideTracker<TTarget, bool>` を 1 つ持つ。`suppress` が true なら `currentTargets` を false で止め（`OverrideTracker.Apply`）、記録にあって `currentTargets` に無い対象は、生きていれば元へ戻して記録から外し、壊れていれば記録だけ捨てる。`suppress` が false ならその項目の記録をすべて戻して空にする（`currentTargets` は見ない）
    - `void RestoreAll(Action<TTarget, bool> write, Func<TTarget, bool> isAlive)` … 全項目を戻して空にする
    - `int CountSuppressed(int item)`
  - `GameEffectController.Apply()`: 項目ごとに `ShouldSuppress` を見て `GameEffectSuppressor.Sync` を呼ぶ。対象の探し直しは、次のどれかのフレームでは即時、それ以外は 30 フレームごと: `gameEffect` を ON にした最初のフレーム、項目を立てたフレーム、メインカメラが変わったフレーム、`SceneManager.sceneLoaded` の後の最初のフレーム。項目を下ろしたとき・OFF・`Restore()` は探さずにすぐ戻す
  - `GameEffectController.ResetSetting()`: 6 項目（`bloom.gameEffectDisabled` と新しい 5 項目）をすべて false に戻し、`gameEffect.enabled` は保つ（行のリセットと同じ契約。カテゴリの一括リセットは呼び出し側が OFF にする）。戻す処理は次の `Apply` が行う
  - `bloom.gameEffectDisabled` は `URPBloomEffect`×2 と Volume の `Bloom` をまとめた 1 項目（ブルームの画面の「ゲーム標準のブルームを無効化」と、`gameEffect` の画面の両方から操作する。参照元と同じ）

- [ ] **Step 1: テストを書く** `GameEffectTests`:
  - `ShouldSuppress_RequiresControllerAndItem`: (true, true) だけ true、(true, false)・(false, true)・(false, false) は false
  - `GameEffect_MissingNewFields_DefaultToFalse`: `<gameEffect><enabled>true</enabled></gameEffect>` だけの XML を `PresetXml.Load` で読むと、5 項目が false
  - `GameEffect_RoundTrip`: 5 項目を true にしたプリセットを書いて読むと true のまま
  - 以下は `GameEffectSuppressor<string>` と文字列キーの値の辞書（偽の対象）で書く:
  - `Suppressor_RestoresOnlyReleasedItem`: 項目 0（対象 a）と項目 1（対象 b）を止めてから項目 1 だけ下ろす → b だけ元の値へ戻り、a は false のまま
  - `Suppressor_TargetLeftOutOfSet_IsRestoredOrDropped`: 項目 0 で a・b・c を止めた後、`currentTargets` を {a} にして `Sync` → 生きている b は元へ戻り、壊れたことにした c は書かれずに記録から消える（`CountSuppressed(0)` が 1）
  - `Suppressor_SameValueWriteByGame_IsNotDetected`: 元が true の a を止め、ゲームが false を書いたことにしてから項目を下ろす → a は true に戻る（既知の制約。Review Focus 2）。あわせて、止めている間にゲームが true を書いたことにすると、`Sync` で止め直され、下ろした後に true へ戻る
  - あわせて `Preset_HasFieldForPortedEffect` に `gameEffect`
- [ ] **Step 2:** テスト実行 → Expected: コンパイルエラー（`GameEffectPolicy`・`GameEffectSuppressor`・`gameEffect` が無い）
- [ ] **Step 3:** 実装する。GUI は参照元の `DrawContent`（項目ごとのトグル）に、Task 1 で止め方が見つからなかった項目の「（未対応）」を足す。`vignetting` の項目は出さない
- [ ] **Step 4:** ビルド・テスト（Expected: 97 + 6 = 103 件 PASS）
- [ ] **Step 5: 実機確認**（x-a・x-e・x-p）。加えて:
  - 2-m: 6 項目（ブルーム・セピア・モノクロ・ノイズ・ぼかし・色相彩度）を 1 つずつ立てて、対象の有効フラグが false になり、画面が Task 1 のスクリーンショットどおり変わる。項目を下ろすと元に戻る
  - 2-n: 全部立てたまま `gameEffect` を OFF・`effectsEnabled = false`・`RestoreAll` → 全対象が元の値に戻る（x-p で比べる）
  - 2-o: 立てたままセーブを読み直す → 例外が無く、入れ替わった新しい対象も止まる。OFF で新しい対象が元に戻る
  - 2-p: `gameEffect` を OFF のまま、ブルームの画面の「ゲーム標準のブルームを無効化」だけ立てる → 内蔵エフェクトに触らない（参照元と同じく、`gameEffect` が ON のときだけ効く）
  - 2-q: 6 項目を立てて ON のまま行のリセット → 6 項目が false になり `gameEffect.enabled` は true のまま、次のフレームで全対象が元に戻る。ON にした最初のフレームと読み直しの直後のフレームで、対象がすぐ止まる（探し直しを 30 フレーム待たない）
- [ ] **Step 6:** コミット（`feat: ゲーム内蔵エフェクトの無効化を追加する`）

### Task 3: SceneCapture 取り込み

**Files:**
- Create: `src/Manager/SceneCaptureImporter.cs`（参照元を複製する。変えるのは、名前空間の置換、CRC で未移植のエフェクトがあればその Def を「未対応」へ回すこと、個別の変換関数（`custom`）が失敗を返せるようにすること（下の Interfaces）、関数内のコメントを規約どおり「なぜ他の案を採らないか」だけに直すこと）
- Modify: `src/Manager/PresetManager.cs`（`ApplySceneCaptureXml(string xml)` を参照元から写す。`SceneCaptureDirPath`・`GetSceneCaptureFileNames()`・`ImportSceneCaptureFile(string name)` を足す）、`src/MainWindow.cs`（プリセット画面に取り込みの欄）、テストの csproj
- Test: `tests/CRC3D3.PostEffects.Plugin.Tests/SceneCaptureImporterTests.cs`

**Interfaces:**
- Produces:
  - `public static PostEffectsPreset SceneCaptureImporter.Parse(string xml, out List<string> unresolved)` … 参照元のまま（`<Effects>` が無い・空なら null）。ただし `DefMap.custom` の型を参照元の `Action<object, string>` から `Func<object, string, bool>` に変え、false（数値・`Vector3`・カーブを読めなかった）の項目を `unresolved` へ `"<Def名>/<フィールド名>"` で入れる。参照元は読めない値を黙って捨てていた
  - `public bool PresetManager.ApplySceneCaptureXml(string xml)` … 参照元のまま（読めない XML は参照元と同じく `LogException` と `LogError` の 2 行を出して false。`<Effects>` 無し・空は true で `dirty` も立てない。適用したときだけ `dirty = true`）
  - `public static readonly string PresetManager.SceneCaptureDirPath` = `PluginUtils.UserDataPath` + `PostEffects\SceneCapture`。`GetSceneCaptureFileNames()` はフォルダが無ければ作って空を返し、`.xml` の拡張子なしの名前を自然順で返す。`ImportSceneCaptureFile(name)` は読んで `ApplySceneCaptureXml` へ渡し、読めなければ false（ログ 1 行）
  - CRC に SceneEditor が無いため、参照元に無い取り込みの入口をプリセット画面に足す（フォルダの XML のドロップダウン・「取り込む」ボタン・「フォルダを開く」は付けない）。裁定として台帳へ

- [ ] **Step 1: テストを書く** `SceneCaptureImporterTests`（XML は参照元の設計書 `docs/superpowers/specs/2026-08-16-scenecapture-import-design.md` と `SceneCaptureImporter` の Def 表から、テストの中に文字列で書く）:
  - `Parse_NoEffects_ReturnsNull`: `<Preset><Models/></Preset>` → null、unresolved 空
  - `Parse_SepiaDef_EnablesOnlySepia`: `SepiaDef` だけ → `sepia.enabled` が true、他（例: `bloom`・`paraffin`）は既定（無効）
  - `Parse_FieldRename_And_Vector3Split`: 参照元の表で名前の付け替えと `Vector3` の分割を使う Def を 1 つずつ選び、値が対応する項目へ入る
  - `Parse_UnknownDefAndField_ReportedOnce`: 知らない Def と知らないフィールド → unresolved に両方が入り、残りは適用される
  - `Parse_EmptyEffects_ReturnsNull`: `<Preset><Effects/></Preset>` → null、unresolved 空
  - `Parse_BadValue_IsUnresolved`: 通常のフィールド（数値の欄）に文字 → 例外なく unresolved に入る
  - `Parse_CustomConverterFailures_AreUnresolved`: 個別の変換関数を通る 3 種（`BloomDef` の `bloomIntensity`、`Vector3` の分割を使う Def の欄、カーブを使う Def の欄）に読めない文字 → 3 つとも unresolved に入り、同じ Def の読める欄は適用される
  - `ApplySceneCaptureXml` の「読めない XML で false・設定が変わらない」「`<Effects>` 無しで true・`dirty` が立たない」は `PresetManager` が Unity 依存なので実機（3-m）で確かめる
- [ ] **Step 2:** テスト実行 → Expected: コンパイルエラー（`SceneCaptureImporter` が無い）
- [ ] **Step 3:** 実装する
- [ ] **Step 4:** ビルド・テスト（Expected: 103 + 7 = 110 件 PASS）
- [ ] **Step 5: 実機確認**（x-a・x-e）。加えて:
  - 3-m: 取り込み用フォルダに試験用 XML を 4 つ置く（`SepiaDef` と `BloomDef` を持つもの、`<Effects>` の無いもの、`<Effects/>` が空のもの、XML として壊れたもの）と、XML 以外のファイル 1 つ。一覧には XML の 4 つだけが出る。それぞれ取り込むと、1 つ目はセピアとブルームだけ ON・ほかは既定で `dirty` が立ち、2・3 つ目は設定も `dirty` も変わらず、4 つ目は false と 2 行のログ（例外と失敗）で設定が変わらない。一覧を出した後に 1 つ目のファイルを消して取り込む → false とログで設定が変わらない。プリセットのフォルダにファイルが増えていないこと。終わったら試験用のファイルを消す
  - 3-n: フォルダを消した状態で画面を開く → フォルダが作られ、一覧が空で例外なし
- [ ] **Step 6:** コミット（`feat: SceneCapture のプリセット取り込みを追加する`）

### Task 4: 同梱サンプルプリセットの見た目

**Files:**
- Modify: `docs/progress.md`（結果）、必要なら `docs/crc-porting-notes.md`

- [ ] **Step 1:** 9 本を順に読み込み、それぞれ数フレーム描いてからスクリーンショットを撮る。`tail_log` にプラグイン由来の例外が無いこと、破綻（真っ黒・上下反転・色化け・UI への漏れ）が無いことを見る
- [ ] **Step 2:** 各プリセットで ON になっているエフェクトの一覧と、気づいた点を `docs/progress.md` の Task 4 のメモに書く。参照元と見比べないと判断できない見た目は「ユーザーの判断待ち」にまとめる（1 項目にまとめ、プリセット名とスクリーンショットのパスを書く）
- [ ] **Step 3:** 「デフォルト」へ戻し、パスが積まれないこと・カメラ設定が元の値であること（x-e）を確かめる
- [ ] **Step 4:** コミット（`docs: 同梱サンプルプリセットの確認を記録する`）

### Task 5: README・LICENSE・THIRD-PARTY-NOTICES と docs の整理

**Files:**
- Create: `README.md`、`LICENSE`（参照元と同じ MIT。著作権者の表記は参照元の `LICENSE` に合わせる）
- Modify: `THIRD-PARTY-NOTICES.md`、`docs/crc-porting-notes.md`、`docs/roadmap.md`

- [ ] **Step 1:** `README.md` を書く。参照元の README の構成（概要・導入・使い方・エフェクト一覧・設定ファイル・変更履歴）に合わせ、CRC 固有の点を書く: 導入先（`BepInEx\plugins\CRC3D3.PostEffects.Plugin\`）と BepInEx の `HideManagerGameObject = true` が要ること、`Alt+P`（ギアメニューは無い）、データの置き場所、SceneCapture の取り込み方（Task 3 のフォルダ）、内蔵エフェクトの無効化（Task 2）、参照元との違い（`maidHide` が影も消す・メイン以外のカメラにも映らない、`lightShafts` のスポットの制約、`filmicBokeh` の六角形ボケなど `docs/progress.md` の裁定と判断待ちから利用者に関係するものだけ）。判断待ちのまま決まっていないものは「既知の問題」として書く
- [ ] **Step 2:** `LICENSE` を置き、`THIRD-PARTY-NOTICES.md` を見直す（同梱バンドルの出典、計画 5 で足した自前シェーダー、計画 2 の判断待ち `imageeffects`・`filmic` は判断待ちである旨を残す）
- [ ] **Step 3:** `docs/` を整理する。`docs/crc-porting-notes.md` の「計画 N への申し送り」のうち済んだものを消すか「済」にし、`docs/roadmap.md` に計画 6 の計画ファイル名を書く。`docs/progress.md` は台帳なので消さない
- [ ] **Step 4:** ビルド・テスト（コードを変えていないことの確認）
- [ ] **Step 5:** コミット（`docs: README と LICENSE を追加し docs を整理する`）

### Task 6: 最終確認

- [ ] **Step 1:** ビルド（警告 0）とテスト → Expected: エラー 0、110 件 PASS
- [ ] **Step 2:** `code-review` スキルで計画 6 の全変更（計画 6 の計画をコミットした直後から HEAD まで）をレビューし、指摘の取捨・修正はスキルに従う
- [ ] **Step 3:** 修正があれば再ビルド・再テストし、実機で 2-m・2-n・3-m を再確認する
- [ ] **Step 4:** 設計書「2. ゴール」の 6 項目を実機で順に確かめ、項目ごとに結果を `docs/progress.md` に書く:
  1. 全エフェクトが動き GUI で調整できる → 「エフェクト一覧」の全行が「完了」か判断待ちであること、各カテゴリから 1 つずつ ON にしてスクリーンショット
  2. 設定の自動保存・プリセットの保存と読込・同梱サンプル → 分けて確かめる:
     - 自動保存されるのは `Config`（ウィンドウの位置・倍率・起動時プリセットなど。`PostEffects.xml`）。保存の条件（`ConfigManager.Update` の `config.dirty` とマウスの左ボタンを離したとき）は合成入力が届かないので eval では通せない。`SaveConfigXml` を直接呼んで確かめたことにはせず、計画 1 の Alt+P と同じく「ユーザーの判断待ち」の手での確認に足す。eval では、`config` の値を変えて `dirty` が立つことと、手で保存した `PostEffects.xml` を再起動後に読めることまでを見る
     - エフェクトの値は自動保存されない（起動のたびに起動時プリセットを読む。参照元と同じ）。試験用のプリセットを保存し、起動時プリセットに指定して再起動すると値が戻ること、読み込み直しで値が戻ることを見る（試験用のプリセットと指定は後で消して戻す）
     - 同梱サンプルは Task 4
  3. COM3D2 版のプリセット XML をそのまま読める → 参照元の同梱プリセット（`W:\COM3D2_5\work\COM3D2.PostEffects.Plugin` 内）を 1 本、プリセットのフォルダへ写して読み、例外が無いこと（後で消す）
  4. SceneCapture の取り込み → Task 3 の 3-m
  5. 内蔵エフェクトの操作 → Task 2 の 2-m
  6. OFF でプラグインが触る前の状態へ戻る → 全 OFF でパスが積まれず、カメラ設定・内蔵エフェクト・キャラの Renderer が元の値
- [ ] **Step 5:** `docs/progress.md` を更新する。「エフェクト一覧」の `gameEffect` は、6 項目すべての止め方が実機で確かめられたら「完了」、判断待ちの項目があれば「完了（<項目名> は判断待ち）」。「計画の状態」の計画 6 も同じく、判断待ち・手での確認待ちが残れば「完了（<残り> は判断待ち）」と書く。Step 4 の 6 項目は、実機で確かめたもの・手での確認待ちのもの・判断待ちのものが分かるように書く。「次にやること」は「全体の完了条件の確認（判断待ちの項目をユーザーに決めてもらう）」にする
- [ ] **Step 6:** `commit` スキルでコミットする（Step 5 の台帳更新も同じコミットに入れる）

## 裁定の候補（実装時に台帳へ書く）

- `gameEffect` は参照元の「プラグイン側のエフェクトが有効な間は抑制しない」を採らない（Task 2 の理由）
- 足す 5 項目は、対応するプラグインのコントローラーではなく `GameEffectSetting` に置く。CRC の内蔵エフェクトとプラグインのエフェクトは 1 対 1 に対応しない（モノクロ・ぼかし・色相彩度に同名の相手が無い）ため
- SceneCapture の取り込みの入口はプリセット画面のフォルダ選択（Task 3 の理由）

## レビュー却下メモ

- なし（plan-review 1 回目の M1・I1〜I9 はすべて取り込んだ。M1 は「止めている間のゲームの同じ値の書き込みは区別できない」を既知の制約として契約とテストに書き、Task 1 で実際に起きるかを調べる形にした）
