# 環境遮蔽の「水に適用しない」 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 環境遮蔽 (AO) が噴水の水しぶきなどの水に掛からないようにする。設定 `obscurance.excludeWater`（既定 true）と UI のトグル「水に適用しない」で切り替える。

**Architecture:** 水の材質を名前で見分け、ゲームの材質の `renderQueue` を未使用の値 2499 に一時的に移して印にする。URP のパス（`WaterMaskPass`）がカリング結果からそのキューの物だけを `DrawingSettings.overrideShader`（元の材質の `_MainTex`・`_Color`・`_Cutoff`・UV スクロールの値を保ったままシェーダーだけ差し替える）で描く。元の材質と同じアルファで抜いたうえで、フラグメントの深度が `_CameraDepthTexture` と狭い許容差で一致した画素（＝最前面に見えている水）だけを白にしたマスクを作る。`ObscuranceEffect` はキャラマスクと同じ消し込みシェーダー（`ObscuranceMask`）で、ぼかし後の遮蔽 RT から水の画素の遮蔽量を 0 にする。要求が 2 フレーム途絶えたら材質のキューを元に戻し、RT を返す。

**Tech Stack:** C# (netstandard2.1, BepInEx 5)、URP 14 (Unity 2022.3.62)、ShaderLab/CG（crcposteffects バンドル、`tools/build-shaders.ps1`）、xunit。

**Spec:** ユーザーの依頼「AO が噴水の水にも反映されるので除外したい」（2026-11-30）。実機調査の結果は下の「調査結果」。

## 調査結果（実機 2026-11-30）

- 噴水の水は `MyURP/MyURPShader` の材質で、`ParticleWater_Jet`・`ParticleWater_Grain`・`ParticleWater_GrainN`（ParticleSystemRenderer）と `ParticleWater_Diagonal_LOD2_UVScroll`（MeshRenderer）がキュー 2450・ZWrite 1 で深度を書く。そのため深度から作る AO が水の表面に掛かる（AO の強度を 0 にすると水しぶきが明るくなるのを画面で確認）
- 池・水槽の水にもキュー 2000・ZWrite 1 の材質がある（`crc_ShootingRangeGarden_Water_UVScroll`、`crc_Aquarium_TransWater_*` など）。キュー 3000 の水は深度を書かないので対象外
- 全シーンの物は `DontDestroyOnLoad` に読まれていて、シーン読み込みのイベントでは拾えない
- `CommandBuffer.DrawRenderer` では ParticleSystemRenderer が描かれない（実機で確認）。カリング結果からの `DrawRenderers` なら粒子も描ける
- `FindObjectsOfType<Renderer>` は約 12ms（16,561 個）。`Resources.FindObjectsOfTypeAll<Material>` は約 0.6ms（4,177 個）
- 不透明域で使われているキューは 2000・2449・2450 だけ（2499 は未使用）
- `DrawingSettings.overrideShader` はこのランタイムにある（リフレクションで確認）。水の材質のアルファは `_MainTex.a * _Color.a * 頂点色.a` を `_Cutoff`（Jet は 0.01）で抜く形と見られ、`_UVScrollEnable`・`_UVScrollSpeed` を持つ
- `config.pluginEnabled=false` では `PostEffectManager.LateUpdate` が呼ばれない（`Plugin.cs`）。`RenderPipelineManager.beginCameraRendering`（`LegacyEffectHost`）はそれと関係なく呼ばれる
- renderingLayerMask の上位ビットを持つのは `ParticleWater_Jet` だけで、Grain や Mesh は 1。renderingLayerMask では水を全部は拾えない
- カメラは CopyDepth が AfterOpaques、深度プリパス無し。MSAA 8

## Global Constraints

- 設定・プリセットの XML の既存の要素名と値の意味を変えない（新しい要素 `excludeWater` を足すだけ。無い XML では既定値 true）
- 有効なエフェクトが 0 のフレームは描画パスを積まない。ゲームの材質の変更は要求が途絶えたら必ず戻す
- コメントは「却下した案は採らない。採ると起きる問題」の形だけ（ユーザーのグローバル規約）

## Review Focus

1. AO を OFF にした・「水に適用しない」を OFF にした・プラグインを止めた（`pluginEnabled=false` で LateUpdate が止まる場合、`OnDestroy`）とき、2 フレーム以内か即座に材質の `renderQueue` が元に戻ること
2. 水が壁などの奥にあるとき、手前の物の AO を消さないこと（深度一致で判定するので消さないはず）
3. 粒子のアルファで抜けた部分（水しぶきの隙間）の奥の地面は AO が残ること
4. 2 秒ごとの材質の走査で、新しく読まれた水の材質も拾うこと
5. キャラ除外と水の除外を両方 ON にしたとき、両方とも消えること

---

### Task 1: 水の材質の判定とキューの付け替え（純粋ロジック）

**Files:**
- Create: `src/Effects/WaterMaterialTagger.cs`
- Test: `tests/CRC3D3.PostEffects.Plugin.Tests/WaterMaterialTaggerTests.cs`
- Modify: `tests/CRC3D3.PostEffects.Plugin.Tests/CRC3D3.PostEffects.Plugin.Tests.csproj`（リンク追加）

**Interfaces:**
- Produces:
  - `public static class WaterMaterialRule { public const int TagQueue = 2499; public static bool IsWater(string name, int renderQueue); }` — 名前に `water`（大文字小文字無視）を含み、キューが 2000〜2500 で、TagQueue でないもの。null・空の名前は false
  - `public sealed class WaterQueueTagger<T> where T : class` — コンストラクタ `(Func<T,string> getName, Func<T,int> getQueue, Action<T,int> setQueue, Func<T,bool> isAlive)`。`int Tag(IEnumerable<T> materials)`（null の列挙は 0。新たに付け替えた数を返す。付け替え済みでキューが TagQueue から変わっていた物は記録から外して「除外」に入れ、RestoreAll まで二度と触らない＝ゲームの変更を尊重。破棄済みの記録はここで掃除する）、`void RestoreAll()`（生きていてキューが TagQueue のままの物だけ元に戻し、記録と除外を空にする。何度呼んでもよい）、`int count`

- [ ] **Step 1:** テストを書く: `IsWater` が `ParticleWater_Jet`/2450→true、`WATER`/2000→true、`crc_Pool_Trans_Water`/3000→false、1999→false、2500→true、2501→false、`crc_SquarePark_009`/2450→false、`x_water`/2499→false、null・空→false。`Tag` が対象だけ 2499 にして数を返し、2 回目は 0、空・null 入力は 0。`RestoreAll` で 2000 と 2450 がそれぞれ元に戻り、2 回呼んでも壊れない。破棄済み（isAlive=false）は飛ばして記録から消える。Tag → 外から 2450 に変更 → Tag → Tag → RestoreAll で、その材質は 2450 のまま（再取得しない）
- [ ] **Step 2:** `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3" --filter WaterMaterialTagger` がコンパイルエラー（型が無い）で失敗するのを見る
- [ ] **Step 3:** 実装する
- [ ] **Step 4:** テストが通るのを見る
- [ ] **Step 5:** コミット `feat(obscurance): 水の材質を見分けてキューで印を付ける部品を足す`

### Task 2: 水のマスク（共有の要求・リソース・URP パス・シェーダー）

**Files:**
- Create: `unity/Assets/Shaders/WaterMaskUrp.shader`（`Hidden/CRC3D3/WaterMask`、アセット名 `watermaskurp`）
- Create: `src/Effects/WaterMask.cs`、`src/Rendering/WaterMaskPass.cs`
- Modify: `src/Rendering/LegacyEffectHost.cs`（不透明段のパスより先に積む）、`src/Manager/PostEffectManager.cs`（`WaterMask.Tick()` / `WaterMask.Release()` を CharacterMask と同じ場所で呼ぶ）、`assets/PostEffects/Shaders/crcposteffects`（再ビルド）

**Interfaces:**
- Consumes: Task 1 の `WaterMaterialRule`・`WaterQueueTagger<Material>`、`CharacterMaskRequest`（要求の記録と 2 フレームでの解放判定を流用）
- Produces:
  - `public static class WaterMask { static bool isAvailable; static void Request(Camera); static RenderTexture texture; static void Tick(); static void Release(); internal static bool IsRequested(Camera); internal static bool EnsureResources(int w, int h, out RenderTexture target, out Material material); internal static void MarkRendered(Camera); }`
  - `Request` はメインカメラ以外を無視し（CharacterMask と同じ）、要求を記録し、初回か前回の走査から 2 秒（`Time.realtimeSinceStartup`）たっていれば `Resources.FindObjectsOfTypeAll<Material>()` を走査して `Tag` する。`Release` 後の再有効化は即走査する
  - `texture` は CharacterMask と同じく、メインカメラで今フレームに `MarkRendered` 済みのときだけ返す。RT は `CharacterMask.preferredR8Format`・Linear・深度なしで、大きさが変わったら作り直す
  - `Tick` は、RT・材質・タグの記録のどれかが残っていて、要求が途絶えて 2 フレームたったら `Release`（材質を `RestoreAll`、RT と材質を破棄）。シェーダーが使えない・パスが走らない・途中で例外のときも、要求が途絶えればこの経路で戻る
  - `Tick` は `LegacyEffectHost.OnBeginCameraRendering` の先頭で呼ぶ（LateUpdate が止まる `pluginEnabled=false` でも走る）。`Release` は `PostEffectManager.RestoreAll` と `LegacyEffectHost.Uninstall` で呼ぶ
  - `WaterMaskPass : ScriptableRenderPass` — `renderPassEvent = AfterRenderingSkybox + 1`、`ConfigureInput(Depth)`。RT を黒でクリアし、`FilteringSettings(new RenderQueueRange(2499, 2499))`・`overrideShader`（パス 0）で `UniversalForward`/`UniversalForwardOnly`/`SRPDefaultUnlit` を描く。描画先をカメラの色・深度へ戻す
- シェーダー: 元の材質のプロパティ `_MainTex`（`_MainTex_ST`）・`_Color`・`_Cutoff`・`_UVScrollEnable`・`_UVScrollSpeed` と頂点色を使い、`clip(alpha - _Cutoff)` で元と同じ形に抜く。深度はフラグメントの `SV_POSITION.z`（このフラグメントのデバイス深度）と、`SV_POSITION.xy / _ScreenParams.xy` で読んだ `_CameraDepthTexture` を、ともに `LinearEyeDepth` にして比べ、差が `0.001 + 0.0005 * 深度` 以下なら 1、それ以外は `discard`（20m で約 1cm。アルファで抜けた奥の地面や、数 cm 手前の壁は通らない）。`Cull Off`・`ZWrite Off`・`ZTest Always`。マスクと深度テクスチャはどちらも RT なので上下の向きは揃う。MSAA の輪郭の画素は一致せず AO が残ることがある（許容）
- 許容差は実機で、近距離・20m 前後・画面端で水しぶきが白く抜け、すぐ奥の地面が抜けないことを見て決め直す

- [ ] **Step 1:** シェーダーを書き、`tools/build-shaders.ps1` でバンドルを作り直す。Expected: 「配置しました」、`Shader error` 無し
- [ ] **Step 2:** `WaterMask`・`WaterMaskPass` を書き、`LegacyEffectHost.Prepare` で `CharacterMask` の次・`_opaquePass` の前に積む（同じイベント値なので積んだ順に走る）。`PostEffectManager` に Tick/Release を足す
- [ ] **Step 3:** `dotnet build -p:GameDir="D:\CRC 3D 3"` が通る
- [ ] **Step 4:** コミット `feat(obscurance): 水の画素を深度の一致で拾うマスクのパスを足す`

### Task 3: AO への組み込みと設定・UI

**Files:**
- Modify: `src/Effects/ObscuranceEffect.cs`（`excludeWater` を足し、OnPreCull で要求、遮蔽 RT の消し込みをマスク引数の汎用 `ApplyMask(rt, mask)` にしてキャラ→水の順に掛ける）
- Modify: `src/Effects/ObscuranceSetting.cs`（`public bool excludeWater = true;`）、`src/Effects/ObscuranceController.cs`（Apply/Capture/Restore とトグル「水に適用しない」）
- Test: `tests/.../PresetXmlTests.cs` に、`excludeWater` の無い XML を読むと true、false を書いて読むと false のテスト
- Modify: `README.md`（「COM3D2 版との違い・既知の問題」に、水に AO を掛けない設定と、名前に Water を含む不透明の水だけが対象であること）

- [ ] **Step 1:** PresetXml のテストを書き、失敗を見る（`excludeWater` が無いのでコンパイルエラー）
- [ ] **Step 2:** 実装し、`dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"` が通る（件数は 162 + 追加分。`docs/progress.md` のテスト件数を更新）
- [ ] **Step 3:** 実機確認（ゲーム停止→配備→起動→ロード。`crc3d3-devbridge:restart-verify`）:
  - 噴水前で AO ON・水除外 ON/OFF のスクリーンショットを比べ、水しぶきが沈まないこと。マスクを PNG に書き出し、水しぶきの隙間の奥の地面・水より手前の物が白くないこと（近距離と遠距離）
  - キャラ除外と水除外の両方 ON で、両方とも AO が消えること
  - 「水に適用しない」OFF、AO OFF、`config.pluginEnabled=false`（eval で切り替え）それぞれの 2 フレーム後に、キュー 2450 の `ParticleWater_Jet` と 2000 の水（例 `crc_ShootingRangeGarden_Water_UVScroll`）が元の値に戻ること。再び ON にすると即座に付け替わること
  - 新しく読まれた水の材質: eval で水の材質を `Object.Instantiate` で複製して名前を付け、2 秒後の走査で 2499 になり、OFF で元に戻ること
  - キュー 3000 の水の材質が変わらないこと。プラグイン由来のエラーログが無いこと
- [ ] **Step 4:** コミット `feat(obscurance): 環境遮蔽を水に掛けない設定を足す`

## レビュー却下メモ

- （却下なし。2026-11-30 の plan-review の M1・M2・R1〜R7 はすべて取り込んだ）
