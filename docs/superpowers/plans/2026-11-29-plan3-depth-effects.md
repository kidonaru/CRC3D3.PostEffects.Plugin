# CRC3D3.PostEffects.Plugin 計画 3: 深度・法線を使うエフェクト Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task（このワークスペースでは subagent-driven-development を使わない）. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 深度テクスチャか深度法線テクスチャを読むエフェクト 12 種を、GUI から ON/OFF でき、実機で破綻（真っ黒・上下反転・色化け・UI への漏れ・奥行きのずれ）なく掛かる状態にする。全 OFF ではカメラ設定もパスの入力も元のままにする。

**Architecture:** 計画 1・2 の描画ホスト（`LegacyEffectHost` / `LegacyEffectPass`）に、「このフレームに有効なエフェクトが要る深度入力」を集計して URP の `ScriptableRenderPass.ConfigureInput` で頼む仕組みを足す（カメラの `requiresDepthTexture` や `depthTextureMode` は書き換えない）。URP に無い `_CameraDepthNormalsTexture` は、CRC 用に新しく作るシェーダーバンドルの変換シェーダーで、パスの中で毎フレーム作ってグローバルに渡す。参照元に定義のあるエフェクトは複製し、COM3D2 ではゲームが持っていた旧 Standard Assets のクラス（`ColorCorrectionCurves`、`Crease`、`GlobalFog`、`SunShafts`、`DepthOfFieldScatter`）は計画 2 と同じく自前で書く。

**Tech Stack:** C#（`netstandard2.1`）、BepInEx 5.4.21、Unity 2022.3.62 / URP 14、xUnit（`net9.0`）、シェーダーのビルドに Unity Editor 2022.3.62f2（`C:\Program Files\Unity\Hub\Editor\2022.3.62f2`、バッチモード）、実機確認は MCP `crc3d3-devbridge`。

**Spec:** `docs/superpowers/specs/2026-11-29-postfx-port-design.md`（5.3(1)(2)(4)(5)、6 の段階 4、7、8）。範囲は `docs/roadmap.md` の「計画 3」。前提は `docs/crc-porting-notes.md`（特に「計画 3 以降への申し送り」）と `docs/progress.md` の「裁定」。

## この計画のエフェクト（12 種）

| Task | エフェクト（`EffectSettings` の ID） | 出典 | 深度入力 |
|---|---|---|---|
| 3 | `bokeh`、`isoline`、`stylisticFog`、`cinematicDepthOfField` | 参照元（Kino・Cinematic） | 深度 |
| 4 | `edgeDetect`、`obscurance`、`filmicBokeh` | 参照元 | 深度法線（edgeDetect はモードで深度だけ／深度法線／不要）、filmicBokeh はサブカメラの置き換え |
| 5 | `globalFog`、`sunShafts`、`crease`、`colorCorrectionCurves` | 旧 Standard Assets（自前） | 深度（colorCorrectionCurves は深度補正が ON のときだけ、sunShafts は `useDepthTexture` のときだけ） |
| 6 | `depthOfField` | 旧 Standard Assets（`DepthOfFieldScatter`、自前） | 深度 |

参照元の `ComponentOrder` での相対順（計画 2 までの ID との並び）: `colorCorrectionCurves` は `contrast` の前、`crease`・`edgeDetect` は `contrast` と `filmicMedianFilter` の間、`sunShafts` は `tiltShiftHdr` と `analogGlitch` の間、`isoline` は `digitalGlitch` と `halftone` の間、`obscurance`・`globalFog`・`stylisticFog` は `kuwahara` と `cinematicBloom` の間、`depthOfField`・`cinematicDepthOfField`・`bokeh`・`filmicBokeh` は `diffusion` と `blur` の間（この順）。カテゴリは ColorTone: `colorCorrectionCurves`、Bloom: `sunShafts`、Dof: `depthOfField`・`bokeh`・`filmicBokeh`・`cinematicDepthOfField`、EdgeLine: `edgeDetect`・`crease`・`isoline`、Fog: `globalFog`・`stylisticFog`・`obscurance`（各カテゴリ内の並びは参照元 `Init` の登録順）。

## Global Constraints

- 計画 1・2 の Global Constraints をすべて引き継ぐ（作業場所、参照元は読むだけ、名前空間、XML 互換、コメント規約、URP アセットを書き換えない、Releases へ公開しない、`restart-verify` での実機確認、コミットは `commit` スキル、逆コンパイル結果を取り込まない、エフェクト 1 種を足す手順、1 Task 6 エフェクトまで）
- ビルドは `dotnet build -p:GameDir="D:\CRC 3D 3"`、テスト実行は `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`。各 Task の終わりでビルド（エラー 0・警告 0）とテスト実行が通ること
- **カメラの `depthTextureMode`・`UniversalAdditionalCameraData.requiresDepthTexture` / `requiresColorTexture` を書き換えない**。参照元の `GetComponent<Camera>().depthTextureMode |= ...` は削除し、Task 1 の `IDepthInputConsumer` で需要を申告する形に置き換える（設計書 5.3(2) の「`requiresDepthTexture` を立てる」を、パス単位の `ConfigureInput` へ読み替える。理由は Task 1 の裁定に書く）
- 有効なエフェクトが要らない深度入力は頼まない（深度だけのエフェクトしか無いフレームで法線を作らない、深度不要のエフェクトだけのフレームで `ConfigureInput` を呼ばない）
- XML の値は GUI の範囲を超えうる。反復回数・サンプル数・サイズ・縮小段数は描画側で上限を付け、一時 RT は null で初期化して try の中で取り finally で返す（計画 2 の申し送り）
- 新しいシェーダーは `unity/`（このリポジトリ内の最小の Unity プロジェクト）で書き、`tools/build-shaders.ps1` でビルドした `crcposteffects` バンドルを `assets/PostEffects/Shaders/` に置いてコミットする。参照元のバンドル 6 本は変えない
- 「メイドにピントを合わせる」系（`maidFocus`・`maidIndex`）は、対象が居ない・番号が範囲外・頭のボーンが取れないとき、例外を出さず固定距離のピントに戻る

## Review Focus

1. 深度を使うエフェクトを ON にしてから全 OFF に戻す → カメラの `depthTextureMode`・`requiresDepthTexture`・`requiresColorTexture` が x-a と同じで、次のフレームからパスが積まれず、深度のコピーも法線の生成も起きない（各 Task の x-e。Task 1 のテスト `Collect_NoConsumers_ReturnsNone`）
2. GUI で `edgeDetect` のモードを深度不要 → 深度 → 深度法線と切り替える、`colorCorrectionCurves` の深度補正を ON/OFF する → 次のフレームから必要な入力だけが頼まれ、例外が無い（Task 4・5 の実機確認と Task 1 のテスト）
3. `maidFocus` が ON で、メイドが居ない・`maidIndex` が範囲外・シーン遷移でメイドが消えた → 例外が無く固定距離のピントで掛かる（Task 3・6 の実機確認）
4. ゲームの解像度を変える・MSAA が 8x のまま → 深度・深度法線と色の位置が合っている（輪郭が物の縁に重なる、フォグが距離どおりに掛かる）（各 Task の x-i と x-j）
5. 不透明直後に掛かるエフェクト（`obscurance`・`globalFog`）と半透明の髪・ガラス → 半透明の物に二重に掛からず、髪の縁に黒い縁取りが出ない（Task 4・5 の実機確認。出る場合は症状を `docs/crc-porting-notes.md` に書き、直せなければ「ユーザーの判断待ち」）

---

## 各 Task 共通の実機確認

計画 2 の「各 Task 共通の実機確認」x-a〜x-i をそのまま使う（`restart-verify` で配備・再起動し、`D:\CRC 3D 3\SaveData\` で更新日時が最も新しいスロットをロード。ON/OFF と値の変更は eval）。キャラが映る場面で確かめるため、ロード後にカメラの前にメイドが居ない場合は、メイドが居る場所へ移るか、居る場面のスロットを選ぶ（選んだスロットを台帳に書く）。加えて:

- x-e の追加: 全 OFF の後、`LegacyEffectPass` の入力要求（Task 1 の `requestedInput`）が `None` で、`Shader.GetGlobalTexture("_CameraDepthNormalsTexture")` を作る処理が走っていない（Task 2 の `DepthNormalsSupplier.lastSuppliedFrame` が進まない）
- x-j: 奥行きの合い方。エフェクトの効き方が物の位置と合っていること（フォグは遠い物ほど濃い、被写界深度はピント位置の物がくっきり、輪郭は物の縁に乗る、AO は物の接地面が暗い）。カメラを動かした後も、1 フレーム遅れや上下反転が無い

---

### Task 1: 深度入力の集計とパスへの申告

**Files:**
- Create: `src/Rendering/DepthInput.cs`（`[Flags] enum DepthInput`、`interface IDepthInputConsumer`、`static class DepthInputPlanner`）
- Modify: `src/Rendering/LegacyEffectHost.cs`、`src/Rendering/LegacyEffectPass.cs`
- Test: `tests/CRC3D3.PostEffects.Plugin.Tests/DepthInputPlannerTests.cs`、テストの csproj（`DepthInput.cs` をリンク）

**Interfaces:**
- Produces（名前空間 `CRC3D3.PostEffects.Plugin`）:
  - `[Flags] public enum DepthInput { None = 0, Depth = 1, Normals = 2, DepthNormals = Depth | Normals }`
  - `public interface IDepthInputConsumer { DepthInput depthInput { get; } }` … エフェクトのコンポーネントが実装し、今の設定で要る入力を返す
  - `public static DepthInput DepthInputPlanner.Collect<T>(IList<T> components, Func<T, DepthInput> inputOf)` … 全要素の和。`Normals` を含むときは必ず `Depth` も立てる
  - `LegacyEffectPass.requestedInput`（`DepthInput`、読み取り専用プロパティ。積む直前にホストが設定し、`ConfigureInput` に渡したもの）
- Consumes: 計画 1 の `LegacyEffectHost.Prepare`、`EffectChainPlanner`

- [ ] **Step 1: 失敗するテストを書く**

```csharp
public class DepthInputPlannerTests
{
    [Fact] public void Collect_NoConsumers_ReturnsNone()
    // new[] { DepthInput.None, DepthInput.None } → DepthInput.None。空リスト → None

    [Fact] public void Collect_DepthAndNormals_ReturnsUnion()
    // { Depth, None, DepthNormals } → DepthNormals

    [Fact] public void Collect_NormalsOnly_AddsDepth()
    // { Normals } → DepthNormals（法線の変換は深度も読むため）
}
```

テストの要素は `DepthInput` そのものを並べ、`inputOf` は `x => x` を渡す。

- [ ] **Step 2:** テスト実行 → Expected: 3 件がコンパイルエラー（型が無い）で FAIL
- [ ] **Step 3:** `DepthInput.cs` を書く。`LegacyEffectHost.Prepare` は、早期 return するどの経路（`isApplying` が false、全コントローラー OFF、両チェーンが空。メインカメラでないときは除く）でも、先に両パスの `requestedInput` を `None` にして `ConfigureInput(ScriptableRenderPassInput.None)` を呼んでから戻る。`Uninstall` でも同じく戻す。そのうえで、2 段それぞれのコンポーネントのうち `IDepthInputConsumer` を実装するものの `depthInput` を `Collect` し、パスに `ConfigureInput` で頼む（`Depth` → `ScriptableRenderPassInput.Depth`。`Normals` は Task 2 で自前に作るので URP には頼まない）。`None` のときも毎フレーム `ConfigureInput(ScriptableRenderPassInput.None)` で戻す。不透明直後のパスの `renderPassEvent` を `AfterRenderingSkybox + 1` に変える（URP の深度コピーと同じ位置だと、先に積んだこちらが前に並び、まだコピーされていない深度を読む。Step 5 で確かめる）
- [ ] **Step 4:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 61 件 PASS（58 + 3）
- [ ] **Step 5: 実機確認（スパイク）**。描画ホストだけで深度が読めることを、エフェクトを足す前に確かめる。eval で一時的に、`IDepthInputConsumer` を実装したテスト用 MonoBehaviour をカメラに足す代わりに、既存エフェクト（例: `sepia`）を ON にし、`LegacyEffectHost` の集計に `Depth` を足すデバッグ用の静的フラグ（`LegacyEffectHost.debugForceInput`、`internal`、既定 `None`）を設けて立てる。次を確かめ、結果を `docs/crc-porting-notes.md` の「深度・法線（計画 3）」に書く:
  - 5-a: `Depth` を頼んだフレームに、両段のパスの中で `Shader.GetGlobalTexture("_CameraDepthTexture")` が null でなく、大きさがカメラの色と同じ。不透明直後の段ではキャラ・背景の深度が入っている（`capture` の `rt:_CameraDepthTexture` で撮る。撮れなければ `depthfetchshader`（`Hidden/ConvertDepth`）で深度を色に変えて画面に出す Blit をデバッグ用に一時的に入れて撮る）
  - 5-b: 即時の `Graphics.Blit` の中で `_ZBufferParams`・`_ProjectionParams`・`unity_CameraInvProjection` がカメラの値のまま（`Shader.GetGlobalVector` で読んでカメラの near/far と比べる）。違えば、各エフェクトの描画前にホストが設定し直す処理を Task 1 に足す
  - 5-c: `AfterRenderingSkybox + 1` で深度が読める。読めなければ `BeforeRenderingTransparents` まで下げて試し、決めた値と理由を「裁定」に書く
  - 5-d: `debugForceInput` を `None` に戻すと、`requestedInput` が `None` になり、カメラの `depthTextureMode`・`requiresDepthTexture` が x-a と同じ。最後の深度エフェクトを OFF にした次のフレーム、片方の段だけ空になったフレーム、プラグインを無効にしたときも同じ
  - 5-e: 前段だけ・後段だけ・両段に `Depth` を頼んだ場合をそれぞれ別に確かめる（後段の要求が前段の確認を助けないように）。全 OFF に戻した後、URP の深度コピーとプリパスが x-a の時点から増えていないことを確かめる（`UnityEngine.Profiling.Recorder.Get("CopyDepth")` などのサンプルの呼び出し回数。取れなければ取れた手段と結果を書く）（R9）
- [ ] **Step 6:** コミット（`feat: エフェクトが要る深度入力をパスへ申告する`）

### Task 2: CRC 用シェーダーバンドルと深度法線の供給

**Files:**
- Create: `unity/`（`Assets/Shaders/DepthNormalsFromDepth.shader`、`Assets/Editor/BuildBundles.cs`、`ProjectSettings/ProjectVersion.txt` ほか最小構成。`Library/`・`Temp/`・`Logs/` は `.gitignore`）
- Create: `tools/build-shaders.ps1`（Unity 2022.3.62f2 をバッチモードで起動し `BuildBundles.Build` を呼び、出力を `assets/PostEffects/Shaders/crcposteffects` へコピーする）
- Create: `assets/PostEffects/Shaders/crcposteffects`（ビルド結果）
- Create: `src/Rendering/DepthNormalsSupplier.cs`
- Modify: `src/Effects/EffectShaders.cs`（`public const string CrcPostEffects = "crcposteffects";`）、`src/Rendering/LegacyEffectPass.cs`、`THIRD-PARTY-NOTICES.md`（自作である旨は不要。変更なしなら触らない）、本体 csproj（新しいバンドルが配備に含まれること）

**Interfaces:**
- Consumes: Task 1 の `DepthInput`・`requestedInput`
- Produces:
  - シェーダー `Hidden/CRC3D3/DepthNormalsFromDepth`（アセット名 `depthnormalsfromdepth`）。入力 `_CameraDepthTexture`、出力は旧来の `_CameraDepthNormalsTexture` と同じ符号化（`UnityCG.cginc` の `EncodeDepthNormal(Linear01Depth, ビュー空間法線)`）
    - 遠平面・空: `EncodeFloatRG` は 1 を 0 に戻す（`frac`）ので、深度は `min(depth01, 1 - 1/65025)` に丸める。生の深度が遠平面（reversed-Z なら 0、そうでなければ 1）の画素は「背景」とし、深度は上の上限値、法線はビュー空間の `(0, 0, -1)`（カメラ向き）を書く（R1）
    - 法線: 深度から復元したビュー空間位置について、上下左右の 4 近傍のうち深度差の小さい方を選んで差分を取り、外積を正規化して求める（`ddx`/`ddy` のままだと前景と背景をまたいだ面を作る）。向きはカメラ側を向くよう揃える（R5）
    - 逆投影: C# から `_InvProjection` を受ける。`GL.GetGPUProjectionMatrix` の第 2 引数（`renderIntoTexture`）は固定せず、Step 5 の画面上部・下部の既知の点で深度 RT の UV と一致する組を選んで「裁定」に書く（R6）
  - `public static class DepthNormalsSupplier { public static bool Supply(Camera camera, RenderTextureDescriptor colorDesc); public static void Release(); internal static int lastSuppliedFrame; }`
    - `Supply` は成功で true。シェーダーが無い・非対応・RT 確保や描画で例外のときは false を返し、エラーログは原因の種類ごとに 1 回だけ出す。例外は外へ出さない（R3）
    - 同じフレーム・同じカメラ・同じ大きさなら作り直さず true を返す（両段で共有する）。大きさが変わったら作り直す
    - 作った RT（`ARGB32`、MSAA 無し、色と同じ大きさ、名前 `PostEffects_DepthNormals`）を `Shader.SetGlobalTexture("_CameraDepthNormalsTexture", rt)` で渡す
    - `Release` は何度呼んでもよく、RT を返し、グローバルを `Texture2D.blackTexture` に戻し、キャッシュの判定（フレーム・大きさ）を消す。呼ぶのは `LegacyEffectHost.Prepare` の開始時（前フレームの RT を返す）と `Uninstall`。`OnCameraCleanup` からは呼ばない（2 段のどちらが先に片付くかに依存させないため）（R4）
  - `LegacyEffectPass` は、`requestedInput` が `Normals` を含み `Supply` が false のフレームでは、`depthInput` が `Normals` を含むコンポーネントだけを呼ばずに飛ばし（故障にはしない）、深度だけのエフェクトは続けて呼ぶ（R3）

- [ ] **Step 1:** `unity/` を作る。プロジェクトは空の 3D（ビルトイン）で、シェーダーは CG（`UnityCG.cginc`）で書く。`BuildBundles.Build` は `Assets/Shaders/` のシェーダーにバンドル名 `crcposteffects` を付け、`BuildTarget.StandaloneWindows64`・`BuildAssetBundleOptions.None` で `unity/AssetBundles/` に出す
- [ ] **Step 2:** `tools/build-shaders.ps1` を実行 → Expected: 終了コード 0、`assets/PostEffects/Shaders/crcposteffects` ができる。Unity のライセンスやバッチモードが使えず 2 回続けて失敗したら、「行き詰まりの記録」に書き、「ユーザーの判断待ち」に「Unity Editor でのバンドルのビルドを手で 1 回行ってほしい（手順は `tools/build-shaders.ps1` の先頭のコメント）」と書く。`DepthNormalsSupplier` と `LegacyEffectPass` の変更はバンドル無しでも入れ（`Supply` が false を返す経路で動く）、Task 2 を「途中（バンドル待ち）」として台帳に書いてコミットし、その回を終える。次の回から Task 3 へ進み、Task 4 の深度法線を使うモードは素通しのまま進める。バンドルができたら Task 2 の Step 5 に戻る（R11）
- [ ] **Step 3:** `DepthNormalsSupplier` を書き、`LegacyEffectPass.Execute` の最初（エフェクトを呼ぶ前、`context.Submit()` の後、try の中）で `requestedInput` が `Normals` を含むときだけ `Supply` を呼ぶ。Task 1 の `Collect` は `Normals` を含むとき `Depth` も立てるので、深度は URP が用意している
- [ ] **Step 4:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 61 件 PASS
- [ ] **Step 5: 実機確認**: Task 1 の `debugForceInput` を `DepthNormals` にして、`capture` で `rt:PostEffects_DepthNormals` を撮る。結果を `docs/crc-porting-notes.md` に書く
  - 5-a: 床は上向き・壁は横向きの色になり、法線が上下反転していない（床と天井の色が逆でない）。画面上部・下部の既知の点（天井の角・床の物）で、復元した位置の上下が合っている。カメラを傾けた後と解像度を変えた後も同じ（R6）
  - 5-b: 空（または遠平面）を含む場面で、空の画素を読み戻した深度が 1 近くの有限値で、最前面（0）にならない（R1）
  - 5-c: 近景のキャラと遠景の境目を拡大して撮り、境目の画素の法線が前景か背景のどちらかの面の向きになっている（前景と背景を結ぶ斜めの面にならない）。細い髪で崩れる場合は症状を書く（R5）
  - 5-d: `lastSuppliedFrame` が毎フレーム進み、`None` に戻すと止まる。両段で `Normals` を頼んだフレームでも作るのは 1 回。解像度を変えた後に古い大きさの RT が使われない（R4）
  - 5-e: 配備した `crcposteffects` を一時的に別名に変えて起動したとき（確認後に戻す）、`Supply` が false でログが 1 回だけ出て、深度だけのエフェクトは掛かり、例外が無い（R3）
- [ ] **Step 6:** コミット（`feat: CRC 用シェーダーバンドルと深度法線の供給を追加する`）

### Task 3: 深度だけを読む参照元のエフェクト 4 種

**Files:**
- Create: `src/Effects/` に `Bokeh*`、`Isoline*`、`StylisticFog*`、`CinematicDepthOfField*`（Controller・Effect・Setting。Effect 内の列挙型は計画 2 と同じく `<Name>Effect.<Enum>.cs` の partial に分けてテストへリンク）、`src/Effects/MaidFocus.cs`
- Modify: `src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`、テストの csproj
- Test: `tests/.../PresetXmlTests.cs`（`Preset_HasFieldForPortedEffect` に 4 件）

**Interfaces:**
- Consumes: Task 1 の `IDepthInputConsumer`
- Produces: `public static class MaidFocus { public static Transform GetHeadTransform(int maidIndex); }` … `MTEUtils.GetReadyMaidList()` の `maidIndex` 番目の頭のボーン（参照元は `maid.body0.trsHead`。CRC での名前は実機で確かめる）。取れなければ null（呼び出し側は固定距離に戻る）。参照元で 4 つのエフェクトに複製されていた `GetMaidHeadTransform` をここへまとめ、Task 4・6 でも使う

- [ ] **Step 1:** `Preset_HasFieldForPortedEffect` に `bokeh`・`isoline`・`stylisticFog`・`cinematicDepthOfField` を足す → テスト実行 → Expected: 4 件 FAIL
- [ ] **Step 2:** 4 種を「エフェクトの複製手順」で足す。変更点:
  - `depthTextureMode |=` の行を消し、`IDepthInputConsumer.depthInput => DepthInput.Depth` を実装する
  - `isoline` の「キャラに適用しない」は計画 1 の `CharacterMaskableEffect` のまま（マスクが使えない間は全体に掛かる）
  - `cinematicDepthOfField` のボケ画像は `TextureFileCache(SUB_DIR_BOKEH)`。`supportsTextureBokeh`（DX11・コンピュートシェーダー）は CRC の実機の値を台帳に書く
  - `stylisticFog` のランプ画像は `TextureFileCache(SUB_DIR_RAMP)` を 2 つ
  - 反復・サンプル数の上限（Global Constraints）: `bokeh` の `kernelSize`、`cinematicDepthOfField` の品質設定は列挙型なので、範囲外の整数値が XML から来たとき既定値として扱う
- [ ] **Step 3:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 65 件 PASS
- [ ] **Step 4: 実機確認**（x-a〜x-j）。加えて:
  - 3-k: `bokeh` と `cinematicDepthOfField` で `maidFocus = true` にし、(1) メイドが映る場面でピントがメイドに合う (2) `maidIndex` を 99 にしても例外が無い (3) `MaidFocus.GetHeadTransform` が null の場面（メイドが居ない場所）でも例外が無い（Review Focus 3）
  - 3-l: `stylisticFog` のランプ画像を、存在しないファイル名・1KB のゴミファイルにした場合 → ランプ無しの色で掛かり、ログは同じパスにつき 1 回
- [ ] **Step 5:** コミット（`feat: 深度を読むボケ・等高線・スタイリッシュフォグ・シネマティック被写界深度を追加する`）

### Task 4: 法線とサブカメラを使う 3 種

**Files:**
- Create: `src/Effects/` に `EdgeDetect*`、`Obscurance*`、`FilmicBokeh*`（Controller・Effect・Setting、列挙型の partial）
- Modify: `src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`、テストの csproj、Task 2 で `unity/` に足すシェーダーがあれば `crcposteffects` を再ビルド
- Test: `tests/.../PresetXmlTests.cs`（3 件）

**Interfaces:**
- Consumes: Task 1・2（`IDepthInputConsumer`、`_CameraDepthNormalsTexture`）、Task 3 の `MaidFocus`

- [ ] **Step 1:** `Preset_HasFieldForPortedEffect` に `edgeDetect`・`obscurance`・`filmicBokeh` を足す → テスト実行 → Expected: 3 件 FAIL
- [ ] **Step 2:** 3 種を「エフェクトの複製手順」で足す。変更点:
  - `edgeDetect.depthInput`: `TriangleDepthNormals`・`RobertsCrossDepthNormals` → `DepthNormals`、`SobelDepth`・`SobelDepthThin` → `Depth`、輝度・色のモード → `None`（参照元 `SetCameraFlag` と同じ分け方）
  - `obscurance.depthInput`: `occlusionSource` が `DepthTexture` なら `DepthNormals`（参照元は両方を立てていた）、`DepthNormalsTexture`・`GBuffer` なら `DepthNormals`（CRC は Forward なので `GBuffer` は参照元と同じく深度法線へ落とす）。`[ImageEffectOpaque]` は残す（不透明直後の段）。キャラ除外は `CharacterMask.isAvailable` が false の間は行わない（`excludeCharacters` の既定は true のまま、全体に掛かる）
  - `filmicBokeh` の深度用サブカメラ（`OnPreCull` の `RenderWithShader`）は削除する。`_DepthTex` には、`renderdepthcutoutshader` の出力と同じ符号化の深度を `_CameraDepthTexture` から作って渡す。符号化は `filmicbokehshader` の `_DepthTex` の読み方で決まる。先に `FilmicBokehEffect.cs` と、実機で `renderdepthcutoutshader` のプロパティ（`Shader.GetPropertyCount`・名前）と `filmicbokehshader` のキーワードを調べ、(a) `_CameraDepthTexture` をそのまま渡して合うならそれ、(b) 線形化が要るなら Task 2 のバンドルに変換シェーダー `Hidden/CRC3D3/DepthForFilmicBokeh` を足す。どちらにしたかと根拠を「裁定」に書く。合わせられなければ「ユーザーの判断待ち」に書く。その場合も `filmicBokeh` の登録・設定・XML は入れ（テスト件数は変わらない）、描画は素通しにし、GUI のエフェクト名に「（未対応）」を付け、保留を解いたら戻る Step（この Step 2）を台帳に書く（R11）
  - 符号化の確かめ方（R7）: `FilmicBokehEffect.cs` の `_DepthTex` の使い方、`filmicbokehshader` のバンドル内の文字列（`_DepthTex` の近くのプロパティ名・キーワード）、`renderdepthcutoutshader` のパス数とプロパティを調べる。決まらなければ、既知の距離の物（キャラの頭）にピントを合わせ、(a)(b) それぞれでピント面がその物に来るかで校正する。複数チャンネルへのパックが疑われる場合も同じ校正で決める
- [ ] **Step 3:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 68 件 PASS
- [ ] **Step 4: 実機確認**（x-a〜x-j）。加えて:
  - 4-k: `edgeDetect` の 7 モードを順に切り替え、それぞれ輪郭が物の縁に乗り、モードを変えた次のフレームから `requestedInput` が上の対応どおりに変わる（Review Focus 2）
  - 4-l: `obscurance` で物の接地面・角が暗くなり、半透明の髪やガラスの上に AO が重ならない（Review Focus 5）
  - 4-m: `filmicBokeh` で `maidFocus` が Task 3 の 3-k と同じ 3 条件で例外無く動き、OFF→ON を 10 回繰り返してもサブカメラ（`PostEffectsFilmicBokehDepthCamera`）の GameObject が作られない
- [ ] **Step 5:** コミット（`feat: 輪郭検出・環境遮蔽・フィルミックボケを追加する`）

### Task 5: 旧 Standard Assets の深度系 4 種

**Files:**
- Create: `src/StandardAssets/GlobalFog.cs`、`SunShafts.cs`（列挙型 `SunShaftsResolution`・`ShaftsScreenBlendMode` は別ファイル `SunShaftsEnums.cs`）、`Crease.cs`、`ColorCorrectionCurves.cs`（列挙型 `ColorCorrectionMode` は別ファイル）
- Create: `src/Effects/` に `GlobalFogController.cs`・`SunShaftsController.cs`・`CreaseController.cs`・`ColorCorrectionCurvesController.cs` と各 `*Setting.cs`
- Modify: `src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`、テストの csproj
- Test: `tests/.../PresetXmlTests.cs`（4 件）

**Interfaces:**
- Consumes: Task 1 の `IDepthInputConsumer`、計画 2 の `ImageEffectMaterials`
- Produces（公開フィールド・列挙型の名前と並びは参照元 controller が読み書きするものに合わせる。列挙型の名前と並びは COM3D2.5 の型で確かめる。シェーダーは `imageeffects`）:
  - `GlobalFog`（`fogMode`、`startDistance`、`globalDensity`、`heightScale`、`height`、`globalFogColor`、`fogShader`、入れ子の `FogMode`。`fogshader`、`depthInput => Depth`。`[ImageEffectOpaque]` を付けて不透明直後の段に置く）
  - `SunShafts`（`sunShaftsShader`、`simpleClearShader`、`sunTransform`、`resolution`、`screenBlendMode`、`useDepthTexture`、`sunColor`、`maxRadius`、`sunShaftBlurRadius`、`radialBlurIterations`（1〜4 に丸める）、`sunShaftIntensity`、`useSkyBoxAlpha`。`sunshaftsshader`・`simpleclearshader`。`depthInput => Depth`。理由は Step 4 の 5-n）
  - `Crease`（`intensity`、`softness`、`spread`、`blurShader`、`depthFetchShader`、`creaseApplyShader`。`separableblurshader`・`depthfetchshader`・`creaseapplyshader`。`depthInput => Depth`。`softness` は 0〜8 に丸める）
  - `ColorCorrectionCurves`（参照元 controller の一覧どおり: `mode`、`useDepthCorrection`、`saturation`、`selectiveCc`、`selectiveFromColor`、`selectiveToColor`、`redChannel`・`greenChannel`・`blueChannel`・`zCurve`・`depthRedChannel`・`depthGreenChannel`・`depthBlueChannel`、3 つのシェーダー、`UpdateParameters()`。シェーダーは `Shader.Find` ではなく `simplecolorcorrectioncurvesshader`・`colorcorrectioncurvesshader`・`colorcorrectionselectiveshader`。`depthInput => useDepthCorrection ? Depth : None`）

- [ ] **Step 1:** `Preset_HasFieldForPortedEffect` に `globalFog`・`sunShafts`・`crease`・`colorCorrectionCurves` を足す → テスト実行 → Expected: 4 件 FAIL
- [ ] **Step 2:** 4 クラスを自前で書き、4 種を「エフェクトの複製手順」で足す。変更点:
  - `ColorCorrectionCurvesController` の「深度補正中は selective のシェーダー欄に curves のシェーダーを入れる」回避策は、自前の実装では不要なので外す（各シェーダー欄にそれぞれのシェーダーを入れる）
  - `SunShaftsController` の `GameMain.Instance.MainLight` は、CRC のメインの平行光源へ読み替える。取り方（`RenderSettings.sun`、無ければシーンの最初の有効な `LightType.Directional`）を実機で確かめて「裁定」に書く。光源が無いときは `lightDistance` に置いた固定方向（カメラの前方上）を使い、例外を出さない
  - `SunShafts` の太陽の位置はカメラの `WorldToViewportPoint`。太陽がカメラの後ろにあるときは参照元と同じく光芒を出さない
- [ ] **Step 3:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 72 件 PASS
- [ ] **Step 4: 実機確認**（x-a〜x-j）。加えて:
  - 5-k: `colorCorrectionCurves` の `useDepthCorrection` を ON/OFF し、`requestedInput` が `Depth` / `None` に変わり、ON のとき遠近で色が変わる（Review Focus 2）
  - 5-o: `colorCorrectionCurves` で、各カーブ（赤・緑・青・深度・深度の赤緑青）と `saturation`・`selectiveCc` を 1 つずつ代表値に変えて画面が変わる。深度補正と選択的色補正の同時有効は、参照元 controller と同じく GUI で止める（深度補正中は selective を無効にする）。XML で両方 true が来た場合は深度補正を優先する（R10）
  - 5-l: `globalFog` の 3 つの `fogMode` で、遠い物ほど濃い・高さで変わる。半透明の髪・ガラスにフォグが二重に掛からない（Review Focus 5）
  - 5-m: `sunShafts` の `useDepthTexture` を ON/OFF し、光源の無い場面（屋内でメインの平行光源が無効など）でも例外が無い
  - 5-n: 空と遮蔽物がある場面で、`useDepthTexture` の ON/OFF と `useSkyBoxAlpha` の両値の 4 通りで撮る。CRC のカメラ色はアルファを持たない（`RGB111110Float`）ので、色のアルファでは遮蔽を判断できない。このため遮蔽の判定は `useDepthTexture` に関わらず深度で行い（`depthInput` は常に `Depth`）、`useDepthTexture = false` と `useSkyBoxAlpha` は深度から作る遮蔽の取り方の違い（空だけを光源にするか、遠い物も光源にするか）として残す。どう作ったかを「裁定」に書き、4 通りで光芒の遮蔽が変わることを確かめる（R8）
- [ ] **Step 5:** コミット（`feat: フォグ・光芒・折り目・色補正カーブを追加する`）

### Task 6: 被写界深度（DepthOfFieldScatter）

**Files:**
- Create: `src/StandardAssets/DepthOfFieldScatter.cs`（入れ子の列挙型 `BlurSampleCount`・`BlurType` は partial の別ファイル `DepthOfFieldScatter.Enums.cs`。XML 型名が他と衝突するなら `[XmlType("DofBlurSampleCount")]` などを付ける）
- Create: `src/Effects/DepthOfFieldController.cs`・`DepthOfFieldSetting.cs`
- Modify: `src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`、テストの csproj
- Test: `tests/.../PresetXmlTests.cs`（1 件）

**Interfaces:**
- Consumes: Task 1 の `IDepthInputConsumer`、Task 3 の `MaidFocus`、計画 2 の `TextureFileCache`
- Produces: `DepthOfFieldScatter`（公開フィールドは参照元 controller の一覧どおり: `visualizeFocus`、`focalLength`、`focalSize`、`aperture`、`maxBlurSize`、`highResolution`、`nearBlur`、`foregroundOverlap`、`blurSampleCount`、`focalTransform`、`blurType`、`dx11BokehScale`、`dx11BokehIntensity`、`dx11BokehThreshhold`、`dx11SpawnHeuristic`、`dx11BokehTexture`、シェーダー `dofHdrShader`（`dofhdrshader`）・`dx11BokehShader`（`dx11bokehshader`）。`depthInput => Depth`）

- [ ] **Step 1:** `Preset_HasFieldForPortedEffect` に `depthOfField` を足す → テスト実行 → Expected: 1 件 FAIL
- [ ] **Step 2:** `DepthOfFieldScatter` を自前で書く。`blurType = DiscBlur` は `dofhdrshader` のパスで、焦点距離から求めた錯乱円を深度から計算し、縮小 → ぼかし → 合成する。`blurType = DX11` は `dx11bokehshader` で、明るい点を `ComputeBuffer`（Append）に集めて `Graphics.DrawProceduralIndirectNow` でボケ画像を貼る。DX11 が使えない（`SystemInfo.graphicsShaderLevel < 50` か `!SystemInfo.supportsComputeShaders`）か、`dx11bokehshader` が読めないときは `DiscBlur` で描く。実装の前に、`dofhdrshader`（23 パス）のうち使うパスと、それぞれの入力・出力・プロパティ名、`dx11bokehshader` の Append バッファの要素の形とバッファの上限（画面の画素数に対する割合）を、実機の `Shader.GetPropertyName`・`Shader.GetPassCountInSubshader` とバンドル内の文字列で確かめ、`docs/crc-porting-notes.md` に表で書く（R7）。DX11 のボケが実機で作れなかった場合は `DiscBlur` で描き、「ユーザーの判断待ち」に書く（XML の値は読み捨てない）
- [ ] **Step 3:** `depthOfField` を「エフェクトの複製手順」で足す（ボケ画像は `TextureFileCache(SUB_DIR_BOKEH)`、`maidFocus` は `MaidFocus`）
- [ ] **Step 4:** ビルド → エラー 0・警告 0。テスト実行 → Expected: 73 件 PASS
- [ ] **Step 5: 実機確認**（x-a〜x-j）。加えて:
  - 6-k: `blurType` の 2 種 × `blurSampleCount` の全値 × `highResolution` の ON/OFF で撮り、ピント面がくっきり、前後がぼける。`visualizeFocus` でピント面が色で見える
  - 6-l: `maidFocus` を Task 3 の 3-k と同じ 3 条件で確かめる
  - 6-n: `focalSize`・`aperture`・`maxBlurSize`・`nearBlur`・`foregroundOverlap`・`dx11BokehScale`・`dx11BokehIntensity`・`dx11BokehThreshhold` を 1 つずつ代表値（最小・既定・最大）に変え、ぼけ方が値に応じて変わる（R10）
  - 6-m: DX11 のボケで、ON/OFF を 20 回繰り返した前後で `ComputeBuffer` を含む資源が増え続けない（x-d に `ComputeBuffer` の解放をログで確かめる手順を足す）
- [ ] **Step 6:** コミット（`feat: 被写界深度（DepthOfFieldScatter）を追加する`）

### Task 7: 最終確認

- [ ] **Step 1:** ビルド（警告 0）とテスト実行 → Expected: エラー 0、73 件 PASS
- [ ] **Step 2:** `code-review` スキルで計画 3 の全変更（計画 2 完了時のコミット `1548d37` から HEAD まで）をレビューし、指摘の取捨・修正はスキルに従う
- [ ] **Step 3:** 修正があれば再ビルド・再テストし、実機で各 Task の x-b・x-j と x-e（全 OFF でカメラ設定と入力要求が戻る）を再確認する
- [ ] **Step 4:** 同梱サンプルプリセット 9 本を順に読み込み、例外と故障が無いことを確かめる
- [ ] **Step 5:** `docs/progress.md` の「エフェクト一覧」で 12 種を「完了」（または「ユーザーの判断待ち」）にし、「計画の状態」で計画 3 を完了、「次にやること」を「計画 4 を書く」にする。`docs/crc-porting-notes.md` に「計画 4 以降への申し送り」（深度入力の申告方法、`crcposteffects` のビルド手順、深度法線の作り方と限界）を足す。Task 1 の `debugForceInput` を残すか消すかを決めて「裁定」に書く
- [ ] **Step 6:** `commit` スキルでコミットする（Step 5 の台帳更新も同じコミットに入れる）

## レビュー却下メモ

- なし（plan-review の 11 件はすべて取り込んだ）
