# CRC3D3.PostEffects.Plugin 計画 5: キャラマスク系 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task（このワークスペースでは subagent-driven-development を使わない）. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 計画 1 で空にしたキャラマスク（`CharacterMask`）を URP で描けるようにし、「キャラに適用しない」・キャラ別ブルーム・Hub のマスク指定・リムライトの顔除外を実機で効かせる。あわせて、キャラ構造やサブカメラに頼る残りの 3 種（`maidHide`・`outlineColor`・`lightShafts`）を移植する。

**Architecture:** 参照元はサブカメラの `RenderWithShader`（置換シェーダー）でキャラを白く塗ったマスク RT を作る。URP には置換シェーダー描画が無いので、描画ホストに 3 本目のパス `CharacterMaskPass` を足し、メインカメラのカリング結果をレイヤー（`Charactor`・`Face`）で絞って、上書きマテリアル（CRC 用に新しく作るシェーダー）で RT へ描く（`ScriptableRenderContext.DrawRenderers`）。マスクを使うエフェクトは今までどおり `OnPreCull` で `CharacterMask.Render` を呼ぶが、その呼び出しは「このフレームにこのカメラで要る」という申告になり、描画ホストがパスを積む。頭部マスクは Hub の描画の直前に、頭部スロットの Renderer を `CommandBuffer.DrawRenderer` で R=顔 / G=髪に塗って作る。輪郭マスクと光の筋の錐台合成は、カメラの深度テクスチャを自前の深度バッファへ写してから深度テストして描く。`lightShafts` のライト視点の深度マップは、上書きマテリアルで Renderer を直接描いて作る。

**Tech Stack:** C#（`netstandard2.1`）、BepInEx 5.4.21、Unity 2022.3.62 / URP 14、xUnit（`net9.0`）、シェーダーのビルドに Unity Editor 2022.3.62f2（`tools/build-shaders.ps1`）、実機確認は MCP `crc3d3-devbridge`。

**Spec:** `docs/superpowers/specs/2026-11-29-postfx-port-design.md`（5.3(1)(4)、6 の段階 6、7、8）。範囲は `docs/roadmap.md` の「計画 5」。前提は `docs/crc-porting-notes.md`（特に「計画 5 への申し送り」）と `docs/progress.md` の「裁定」。

## この計画の対象

| Task | 対象 | 中身 |
|---|---|---|
| 1 | 実機調査 | キャラを画面に映す手順、キャラの描画（パス・LightMode・レイヤー・頭部スロット）、輪郭の描かれ方、参照元バンドルのシェーダーが URP で描けるか |
| 2 | `CharacterMask` | URP のマスクパスと CRC 用マスクシェーダー |
| 3 | マスクを使う側 A | `sepia`・`ramp`・`halftone`・`isoline`・`kuwahara`・`diffusion` の「キャラに適用しない」 |
| 4 | マスクを使う側 B | `edgeDetect`・`filmicLetterBox`・`radialBlur`・`obscurance` の除外 |
| 5 | キャラ別ブルームと Hub のマスク | `bloom`・`cinematicBloom`・`filmicBloom` の分離（共通の `SeparatedBloom`）、`paraffin` のマスク指定 |
| 6 | リムライトのマスクと頭部マスク | `rimlight` のマスク指定・「顔にかけない」「髪には適用」 |
| 7 | `maidHide` | 女性キャラを描画から外す |
| 8 | `outlineColor` | 輪郭の色にじみ |
| 9 | `lightShafts` | 光の筋 |
| 10 | 最終確認 | code-review |

カテゴリと並び（参照元 `Init`・`ComponentOrder`）: Bloom: `lightShafts`（`sunShafts` の後）、EdgeLine: `outlineColor`（`kuwahara` の後）、Other: `maidHide`（`casSharpen` の後、`rimlight` の前）。`ComponentOrder` での位置は実装時に参照元の配列から写す（`outlineColor` は `[ImageEffectOpaque]`、`maidHide` はカメラ上の描画を持たない）。

## 用語: 「キャラ」の範囲

マスクの対象は、参照元と同じく**レイヤー `Charactor`・`Face` に居る描画中の Renderer すべて**（メイドも、透けたシルエットで描かれるプレイヤーの男性も含む）。「キャラに適用しない」「キャラのみ」もこの範囲を指す。女性だけを対象にするのは `maidHide`（Task 7）と頭部マスク（Task 6。参照元もメイドの頭部スロットだけ）で、どちらも `boMAN` で選ぶ。

## Global Constraints

- 計画 1〜4 の Global Constraints をすべて引き継ぐ（作業場所は main、参照元は読むだけ、名前空間、XML の要素名と値の意味を変えない、関数内コメントは「なぜ他の案を採らなかったか」だけ、URP アセットを書き換えない、Releases へ公開しない、`restart-verify` での実機確認、コミットは `commit` スキル、逆コンパイル結果を取り込まない、1 Task 6 エフェクトまで）
- ビルドは `dotnet build -p:GameDir="D:\CRC 3D 3"`、テストは `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`。各 Task の終わりでビルド（エラー 0・警告 0）とテストが通ること
- マスクを要求するエフェクトが無いフレームは `CharacterMaskPass` を積まない。マスク RT と上書きマテリアルは、最後の要求から 2 フレーム目の `PostEffectManager.LateUpdate`（`CharacterMask.Tick`）で返す（参照元と同じ猶予。継続して使う間に作り直さないため）
- カメラの設定（`cullingMask`・`depthTextureMode`・`requiresDepthTexture` など）を書き換えない。`maidHide` もカメラではなくキャラの Renderer で隠す（Task 7 の裁定）
- キャラのレイヤーは名前 `Charactor`・`Face` で引く。名前が引けないときの既定値は CRC の 6・10（COM3D2 は 10・11）
- 新しいシェーダーは `unity/Assets/Shaders/` に置き、`tools/build-shaders.ps1` で `crcposteffects` を作り直して `assets/PostEffects/Shaders/` ごとコミットする。参照元のバンドルは変えない
- 即時に描く処理（`Graphics.ExecuteCommandBuffer`、`Graphics.SetRenderTarget`、`GL` の行列）は、`RenderTexture.active` と `GL` の行列を最初に控え（`GL.PushMatrix`）、finally で戻す（`GL.PopMatrix`、`RenderTexture.active` の復元）。`CommandBuffer.SetViewProjectionMatrices` で行列を変えた CommandBuffer は、最後にメインカメラの行列（`camera.worldToCameraMatrix`・`GL.GetGPUProjectionMatrix(camera.projectionMatrix, …)`）を置き直してから実行を終える（ライト視点などの行列を後続の描画へ残さない）。各 Task の実機確認で、後続のエフェクトとゲームの描画（UI・半透明）が崩れていないことを見る`CommandBuffer`・一時 RT も finally で返す。URP のパス（`CharacterMaskPass`）は計画 1 の `LegacyEffectPass` と同じく、終わりにカメラの色と深度を描画先へ戻す
- ゲームのキャラ（`Maid`・`TBody`）・Renderer・マテリアルの値は読むだけ。書き換えるのは `maidHide` の `Renderer.forceRenderingOff` だけで、書き換えた Renderer と元の値を覚えて必ず戻す
- `Renderer` を自分で列挙して描く処理（頭部マスク・輪郭マスク・ライト視点の深度）は、描く直前に毎回 null・`enabled`・`gameObject.activeInHierarchy`・`forceRenderingOff`・カメラの `cullingMask` のレイヤーを確かめ、`sharedMaterials` の全サブメッシュを描く
- 実機確認は次のことだけを行い、確認の後に戻す: カメラを向ける（`UltimateOrbitCamera.SetAroundAngle` など Task 1 で決めた方法）、`maidHide` で隠す、`Screen.SetResolution`（元の幅・高さ・`fullScreenMode` を控えて戻す）。キャラの `SetActive` や位置は変えない。ゲーム内でセーブしない（メニューの「ゲームデータを保存」に触らない）
- `DepthCopy.Blit` が false（シェーダーが無い・例外）のフレームは、深度なしで輪郭・錐台を描かず、`source` をそのまま `destination` へ出す。原因は 1 回だけログに出す
- 再現できない、同じ見た目にならないエフェクトは自分で外さず、`docs/progress.md` の「ユーザーの判断待ち」に、確かめたこと・理由・残る作業を書いて次の Task へ進む（`outlineColor`・`lightShafts` で起こりうる）

## Review Focus

1. マスクを使うエフェクトを ON にしてから全 OFF に戻す → 次のフレームから `CharacterMaskPass` が積まれず、2 フレーム目の `LateUpdate` でマスク RT と上書きマテリアルが返り、カメラ設定は x-a と同じ（各 Task の x-e。Task 2 のテスト `MaskRequest_ShouldRelease_SecondFrameAfterLastRequest`）
2. キャラが画面に居ない・`maidHide` で女性を隠した（プレイヤーだけ映る）→ 例外が無く、マスクは映っているキャラ（プレイヤー）だけ白、居なければ黒（Task 2 の 2-n、Task 7 の 7-n）
3. 半透明の描画順（`renderQueue` 3000 前後）のキャラの部位（顔の一部・前髪）→ マスクに入る（Task 2 の 2-o）
4. 解像度の変更・カメラの差し替え → マスク RT がカメラの描画の大きさで作り直され、前のカメラの要求・RT を使い回さず、マスクと画面の位置がずれない（Task 2 の 2-p、テスト `MaskRequest_OtherCamera_IsIgnored`）
5. 輪郭マスク・光の筋の錐台 → 本体の内側や壁越しの輪郭・筋が描かれない（Task 8 の 8-m、Task 9 の 9-m）

---

## 各 Task 共通の実機確認

計画 2〜4 の x-a〜x-m のうち、その Task に当てはまるものを使う（`restart-verify` で配備・再起動し、`D:\CRC 3D 3\SaveData\` で更新日時が最も新しいスロットをロード。ON/OFF と値の変更は eval）。加えて:

- x-n: キャラ（メイド）が画面に映る場面で確かめる。映し方は Task 1 で決めて `docs/crc-porting-notes.md` に書いた手順を使い、確認の後に戻す
- x-o: マスクの中身。マスク RT を eval で小さな `Texture2D` に読み戻し（`RenderTexture.active` + `ReadPixels`、終わったら active を戻す）、キャラの居る画素が白・背景が黒・上下が画面と合っていること

---

### Task 1: 実機調査

**Files:**
- Modify: `docs/crc-porting-notes.md`（「計画 5 の調査」を新しく足す）、`docs/progress.md`

**Interfaces:**
- Produces（Task 2〜9 が読む事実。すべて `docs/crc-porting-notes.md` に書く）:
  - メイドを画面に映す手順と戻し方（候補: メニューの「フィールド撮影モード」、`UltimateOrbitCamera.SetAroundAngle`・`SetTransformDirect` でカメラを向ける、メイドの居る場所のスロット）。キャラの位置や `SetActive` は変えない
  - キャラの Renderer の各パスの `LightMode` タグ（`MyURP/MyURPShader`・`MyURPOutlineShader` の `Forward`・`HairOwnerMask`・`ShadowCaster`・`Outline`・`DepthOnly`・`DepthNormals`、プレイヤーの `MyURPPlayerSilhouette`）。`DrawRenderers` の `ShaderTagId` に何を並べれば、キャラの本体が上書きマテリアルで描けるか（輪郭パスを含めるかも）
  - キャラの Renderer のレイヤー（調べた時点で本体・顔・髪・プレイヤーとも 6、イベント用のスプライトは 0）と `renderQueue`（2000〜3173）
  - メインカメラの `useOcclusionCulling` と、CRC のシーンにオクルージョンカリングのデータがあるか
  - 頭部スロット: `TBody.SlotID` の顔系（`head`・`eye`・`accHa`・`accHana`・`megane`・`accFace`）と髪系（参照元 `HeadMask` の一覧）が CRC でどの Renderer になるか。顔の Renderer（`Face002` のように 1 つに 17 サブメッシュ）が顔系スロットに入るか
  - 輪郭: `OutlineRenderObjectsFeature`（`DrawOpaqueOutline`・`DrawTransparentOutline`）の描画タイミング・対象レイヤー・使うパス・輪郭幅のプロパティ名。`Outline` パスが本体を膨らませた裏面か（深度で本体の内側を消せるか）
  - 参照元バンドルの `posteffects`（`CharMaskComposite`・`CharMaskChannel`・`OutlineColor`）と `lightshafts`（`depth`・`colorfilter`・`coord`・`depthbreaks`・`raymarch`・`interpolatealongrays`・`finalinterpolation`）のシェーダーが読めて `isSupported` か。`isSupported` だけで使えると判断せず、用途ごとに描いて値を確かめる:
    - 全画面の合成（`CharMaskComposite`・`OutlineColor`・`depthbreaks`・`raymarch`・`interpolatealongrays`）: 一様なテクスチャを入れて Blit し、期待どおりの値が出るか（計画 3 の `debugProbe` と同じ数値の確かめ方）
    - 物の描画（`depth`・`colorfilter`・`CharMaskChannel`）: CommandBuffer に既知の行列（ライト側の near/far を持つ正射影）を置いて、既知の距離の面（Quad）を `DrawRenderer` し、RFloat に出る値がライト側の near/far に従う線形の深度か（メインカメラの `_ProjectionParams`・`_ZBufferParams` に引きずられないか）。`colorfilter` は色の違う 2 枚の面で出る値が違うか（元のマテリアルの色・テクスチャをどの名前で読むか）
    - MRT（`coord`）と錐台メッシュ（`finalinterpolation`）: `Graphics.SetRenderTarget` の MRT で 2 枚に書けるか、`DrawMeshNow` の錐台が深度テストされるか
    - 使えない用途があれば、どの用途で何が出たかを記録する（Task 9 を判断待ちにする根拠にする）
  - 光の筋が描くべき物（`cullingMask` のレイヤーに居る Renderer。Terrain などの Renderer 以外の描画物がシーンにあるか。あれば Task 9 で `Terrain.drawHeightmap` 相当を描くか、遮蔽物から抜けることを判断待ちに書くかを決める）
  - 輪郭の対象キュー: `DrawOpaqueOutline`・`DrawTransparentOutline` がそれぞれどの `renderQueue` の材質の輪郭を描くか（前髪・顔の 3000 前後のサブメッシュを含むか）
  - CRC の `HairOwnerMaskRenderFeature` が髪のマスクを作っているか（参考。使うかは Task 6 で決める）

- [ ] **Step 1:** 上の項目を eval で調べる。カメラを向けた場合は戻す
- [ ] **Step 2:** `docs/crc-porting-notes.md` に「計画 5 の調査」を書く。Task 2〜9 の前提と違う事実が出たら、`docs/progress.md` の「裁定」に 1 行書き、その Task の Step を実装時にその裁定どおりに読み替える
- [ ] **Step 3:** コミット（`docs: 計画 5 の実機調査を記録する`）。コードの変更は無いので、`dotnet test` が 84 件 PASS のままであることだけ確かめる

### Task 2: CharacterMask の URP 実装

**Files:**
- Create: `src/Rendering/CharacterMaskPass.cs`、`src/Effects/CharacterMaskRequest.cs`（Unity の描画に依存しない要求の集計と解放の判定）、`unity/Assets/Shaders/CharMaskWhiteUrp.shader`（白で塗る。ZWrite On・ZTest LEqual・Cull Off）、`unity/Assets/Shaders/CharMaskOccluderUrp.shader`（深度だけ書く。ColorMask 0）
- Modify: `src/Effects/CharacterMask.cs`、`src/Rendering/LegacyEffectHost.cs`（`CallHooks(isPreCull: true)` の後で要求があれば `CharacterMaskPass` を積む）、`assets/PostEffects/Shaders/crcposteffects*`
- Test: `tests/CRC3D3.PostEffects.Plugin.Tests/CharacterMaskRequestTests.cs`、テストの csproj（`CharacterMaskRequest.cs` をリンク）

**Interfaces:**
- Consumes: 計画 1〜4 の `LegacyEffectHost`（`Prepare` で `CallHooks(isPreCull: true)` が各エフェクトの `OnPreCull` を呼ぶ）、`EffectShaders.CrcPostEffects`
- Produces:
  - `public sealed class CharacterMaskRequest`:
    - `public void Request(int cameraId, int frame, bool includeOccluders)` … 同じカメラ・同じフレームの要求は `includeOccluders` を OR する。別のカメラか前のフレームの要求は上書きする
    - `public bool IsRequested(int cameraId, int frame)`、`public bool IncludeOccluders(int cameraId, int frame)`
    - `public bool ShouldRelease(int frame)` … 最後の要求のフレームから 2 以上進んだら true（要求が一度も無ければ true）
  - `CharacterMask`（公開の形は今のまま）: `isAvailable`（2 つのシェーダーが読めて `isSupported`）、`Render(Camera, bool includeOccluders = false)`（メインカメラの要求の登録だけ）、`texture`（このフレーム・このカメラでパスが描いたマスク。まだなら null）、`Composite`・`Tick`（`ShouldRelease` で RT とマテリアルを返す）・`Release`・`characterLayerMask`
  - `internal sealed class CharacterMaskPass : ScriptableRenderPass`（`renderPassEvent = RenderPassEvent.AfterRenderingSkybox`。描画ホストの不透明直後の段（`AfterRenderingSkybox + 1`）より前）。`Execute`:
    - マスク RT は `renderingData.cameraData.cameraTargetDescriptor` の幅・高さ（描画ホストの一時 RT と同じ大きさ）、`CharacterMask.preferredR8Format`、深度 24、Linear。大きさが変わったら作り直す
    - 黒と深度 1 でクリア → `includeOccluders` なら `Charactor`・`Face` 以外のレイヤーの不透明（`RenderQueueRange.opaque`）を Occluder で描く → `Charactor`・`Face` のレイヤーを `RenderQueueRange.all` で White で描く。カリング結果は `renderingData.cullResults`、`ShaderTagId` は Task 1 で決めた一覧
    - 終わりにカメラの色と深度を描画先へ戻す。実機確認用に `internal static int lastExecutedFrame`

- [ ] **Step 1: テストを書く** `CharacterMaskRequestTests`:
  - `MaskRequest_NotRequestedThisFrame_IsNotRequested`: カメラ 1・フレーム 10 に要求 → `IsRequested(1, 11)` が false
  - `MaskRequest_SameFrame_OrsIncludeOccluders`: カメラ 1・フレーム 10 に `false`、`true` の順で要求 → `IsRequested(1, 10)`・`IncludeOccluders(1, 10)` が true。フレーム 11 に `false` だけ → `IncludeOccluders(1, 11)` が false
  - `MaskRequest_OtherCamera_IsIgnored`: カメラ 1・フレーム 10 に要求 → `IsRequested(2, 10)` が false
  - `MaskRequest_ShouldRelease_SecondFrameAfterLastRequest`: 要求なしで `ShouldRelease(0)` が true。フレーム 10 に要求 → `ShouldRelease(10)`・`ShouldRelease(11)` が false、`ShouldRelease(12)` が true
- [ ] **Step 2:** テスト実行 → Expected: コンパイルエラー（`CharacterMaskRequest` が無い）
- [ ] **Step 3:** 実装する。シェーダー 2 本を書いて `tools/build-shaders.ps1` でバンドルを作り直す。`CharacterMask` から参照元のサブカメラ（`_maskCamera`・`EnsureResources`・`RenderMask`）を消す。`Composite` と `CharacterMaskableEffect` は今のまま（`isAvailable` が true になるだけで有効になる）
- [ ] **Step 4:** ビルド → エラー 0・警告 0。テスト → Expected: 88 件 PASS
- [ ] **Step 5: 実機確認**（x-a〜x-e・x-n・x-o）。加えて:
  - 2-m: `sepia` を ON にして `excludeCharacters = true` → キャラ（メイド・プレイヤー）だけセピアにならない。false → キャラもセピアになる
  - 2-n: キャラが画面に居ない場面（今のスロットの既定の向き）→ 例外が無く、マスクが黒で、全体に掛かる
  - 2-o: 前髪・顔（`renderQueue` 3000 前後のサブメッシュ）の画素がマスクで白
  - 2-p: 解像度を変える（Global Constraints の方法）→ マスク RT が作り直され、キャラとマスクの位置が合う。戻す
  - 2-q: `includeOccluders` を true・false の両方で、壁の裏に居るキャラの扱いを見る。true で壁の裏のキャラが入らない。false の結果（メインカメラのカリング結果を使うので、オクルージョンカリングで落ちたキャラは入らない）を台帳に書く
  - 2-r: 全 OFF の後、`CharacterMaskPass.lastExecutedFrame` が進まず、2 フレーム目の `LateUpdate` の後でマスク RT が null（返った）
- [ ] **Step 6:** コミット（`feat: キャラマスクを URP で描く`）

### Task 3: マスクを使う側 A（キャラに適用しない）

**Files:**
- Modify: 必要なときだけ `src/Effects/SepiaToneEffect.cs`・`RampEffect.cs`・`HalftoneEffect.cs`・`IsolineEffect.cs`・`KuwaharaEffect.cs`・`DiffusionEffect.cs` とそのコントローラー（`DrawExcludeCharactersToggle` はすでに `isAvailable` で操作可否が決まる）

**Interfaces:**
- Consumes: Task 2 の `CharacterMask`（`isAvailable` が true）

- [ ] **Step 1:** 6 種それぞれ ON・`excludeCharacters = true` にして撮る → キャラにだけ掛からない。境界（`maskSpread` を持つもの）でにじみが不自然に途切れない
- [ ] **Step 2:** 掛かり方が参照元と違う、境界が崩れるものがあれば `superpowers:systematic-debugging` で原因を突き止めて直す。直したら該当ファイルだけ変更し、ビルド・テスト（88 件）
- [ ] **Step 3: 実機確認**（x-a〜x-e・x-n）。GUI の「キャラに適用しない」が操作できる（「（未対応）」が消える）ことを、ウィンドウを開いて撮る（計画 4 と同じく `Plugin.instance.isEnable = true`）
- [ ] **Step 4:** コミット（変更があれば `fix: キャラ除外の…を直す`、無ければ台帳だけ `docs: 計画 5 Task 3 の実機確認を記録する`）

### Task 4: マスクを使う側 B（輪郭・帯・放射ブラー・AO）

**Files:**
- Modify: 必要なときだけ `src/Effects/EdgeDetectEffect.cs`・`FilmicLetterBoxEffect.cs`・`RadialBlurEffect.cs`・`ObscuranceEffect.cs` とそのコントローラー

**Interfaces:**
- Consumes: Task 2 の `CharacterMask`

- [ ] **Step 1:** 4 種の除外を ON にして撮る → キャラの扱いが設定どおり
- [ ] **Step 2:** 違うものがあれば Task 3 の Step 2 と同じく直す。ビルド・テスト（88 件）
- [ ] **Step 3: 実機確認**（x-a〜x-e・x-n・x-o）
- [ ] **Step 4:** コミット

### Task 5: キャラ別ブルームとパラフィンのマスク指定

**Files:**
- Modify: 必要なときだけ `src/Effects/SeparatedBloom.cs`・`BloomController.cs`・`CinematicBloomController.cs`・`FilmicBloomController.cs`、`src/Effects/ColorParaffinEffectModel.cs`・`ParaffinController.cs`

**Interfaces:**
- Consumes: Task 2 の `CharacterMask`。Hub のモデルは `CharacterMask.isAvailable` が true になると保存値の `maskMode` を GPU へ渡す（計画 4）

- [ ] **Step 1:** `bloom`・`cinematicBloom`・`filmicBloom` の `separation.enabled` を ON にして撮る → キャラとそれ以外で別の強さになる。OFF で計画 2 の見た目に戻る
- [ ] **Step 2:** `paraffin` の `maskMode` を 0・1・2 にして撮る → 0 は全体、1 はキャラ以外、2 はキャラだけ
- [ ] **Step 3:** 違うものがあれば直す。ビルド・テスト（88 件）
- [ ] **Step 4: 実機確認**（x-a〜x-e・x-n）。GUI の「（未対応）」の表示が消える
- [ ] **Step 5:** コミット

### Task 6: リムライトのマスクと頭部マスク

**Files:**
- Create: `src/Effects/HeadMask.cs`（参照元を複製し、メイドの列挙を `GameMain.CharacterManager.allCharaList` の `!boMAN && Visible` に、スロットを CRC の `TBody.SlotID` に合わせる。`isAvailable` を持つ）、`unity/Assets/Shaders/CharMaskChannelUrp.shader`（`_ColorMask` で書き込むチャンネルを選び 1 を書く）
- Modify: `src/Effects/PostEffectHub.cs`（`Render` の `Graphics.Blit` の前で、段の描けるモデルが `needsHeadMask` なら頭部マスク RT を作って `material.SetTexture("_HeadMaskTex", rt)`、描いた後に返す）、`src/Effects/PostEffectModelBase.cs`（`needsHeadMask` を基底の仮想プロパティへ戻す）、`src/Effects/RimlightEffectModel.cs`（`override`。GPU へ渡す `excludeFace` は `HeadMask.isAvailable` で決める）、`src/Effects/RimlightController.cs`（「顔にかけない」「髪には適用」の「（未対応）」は `HeadMask.isAvailable` に従う）、`assets/PostEffects/Shaders/crcposteffects*`

**Interfaces:**
- Consumes: Task 1 の頭部スロットの調査、Task 2 のシェーダーの置き方
- Produces: `public static class HeadMask { public static bool isAvailable { get; } public static void CollectRenderers(out List<Renderer> face, out List<Renderer> hair); internal static Material faceMaterial { get; } internal static Material hairMaterial { get; } public static void Release(); }`。マテリアルは顔用（`_ColorMask` = R）・髪用（= G）の 2 枚を `HeadMask` が持ち（1 枚の値を描く途中で書き換えない）、`PostEffectHub.ReleaseResources` と `PostEffectManager.RestoreAll` で返す

- [ ] **Step 1:** 実装する。頭部マスクは `CommandBuffer` を作り、`SetRenderTarget(rt)`・`ClearRenderTarget(true, true, Color.black)`・`SetViewProjectionMatrices(camera.worldToCameraMatrix, GL.GetGPUProjectionMatrix(camera.projectionMatrix, renderIntoTexture))` の後、髪 → 顔の順で各 Renderer の全サブメッシュを `DrawRenderer`（参照元と同じ順。Global Constraints の描く直前の確かめ）し、`Graphics.ExecuteCommandBuffer` で即時に描く。RT は Hub の `source` と同じ幅・高さ、`CharacterMask.preferredRGFormat`・深度 24。`renderIntoTexture` は 6-o で頭部マスクと画面の上下が合う値を選ぶ（`DepthNormalsSupplier` は false で合わせた）
- [ ] **Step 2:** ビルド・テスト（88 件）
- [ ] **Step 3: 実機確認**（x-a〜x-e・x-n）。加えて:
  - 6-m: リムライトを ON・`maskMode` 0・1・2 → 0 は全体、1 はキャラ以外、2 はキャラだけ。既定（キャラのみ）で部屋の壁や床が光らなくなる（計画 4 Task 2 の裁定が解消する）
  - 6-n: `maskMode = 2`・`excludeFace = true` → 顔にリムライトが乗らず、体の縁は光る。`applyHair = true` → 髪の縁は光り、顔は光らない
  - 6-o: 頭部マスク RT を eval で読み戻し、顔の画素が R、髪の画素が G、上下が画面と合う
  - 6-p: `excludeFace = false` のときは頭部マスクを作らない（`needsHeadMask` が false）。シェーダーが無いとき（`HeadMask.isAvailable` を false にした場合）は「（未対応）」になり、顔除外なしで掛かる
- [ ] **Step 4:** コミット（`feat: リムライトのマスク指定と顔除外を効かせる`）

### Task 7: maidHide

**Files:**
- Create: `src/Effects/MaidHideController.cs`（参照元を複製して下の変更点を入れる。`MaidHideEffect` は作らない）、設定 `MaidHideSetting`（`enabled` だけ。XML の要素名 `maidHide`）、`src/Effects/OverrideTracker.cs`（Unity に依存しない「書き換えた対象と元の値」の記録）
- Modify: `src/EffectSettings.cs`・`src/PostEffectsPreset.cs`・`src/Manager/PostEffectManager.cs`、テストの csproj
- Test: `PresetXmlTests.Preset_HasFieldForPortedEffect` に `maidHide`、`tests/CRC3D3.PostEffects.Plugin.Tests/OverrideTrackerTests.cs`

**Interfaces:**
- Produces:
  - `public sealed class OverrideTracker<TKey, TValue> { public void Apply(TKey key, Func<TValue> read, Action<TValue> write, TValue value); public void RestoreAll(Func<TKey, bool> isAlive, Action<TKey, TValue> write); public int count { get; } }` … 初めて書き換える対象だけ元の値を覚える（2 回目以降の `Apply` は元の値を上書きしない）。`RestoreAll` は生きている対象だけ元の値へ戻し、記録を空にする（2 回呼んでも何もしない）
  - `MaidHideController.Apply()`: 毎フレーム、`CharacterManager.allCharaList` の `!boMAN` のキャラの Renderer に `forceRenderingOff = true` を立てる（`OverrideTracker` に記録）。`Restore()`: 記録した Renderer を元の値へ戻す。`PostEffectManager.RestoreAll` からも戻る

- [ ] **Step 1: テストを書く** `OverrideTrackerTests`:
  - `Apply_Twice_KeepsFirstOriginal`: 元が false の対象に 2 回 `Apply(true)` → `RestoreAll` で false に戻る
  - `Apply_OriginalTrue_RestoresTrue`: 元が true の対象 → `RestoreAll` で true のまま
  - `RestoreAll_SkipsDeadKeys_AndIsIdempotent`: 2 つ記録し 1 つを死んだことにする → 生きている方だけ戻り、2 回目の `RestoreAll` は何も書かない
  - あわせて `Preset_HasFieldForPortedEffect` に `maidHide`
- [ ] **Step 2:** テスト実行 → Expected: コンパイルエラー（`OverrideTracker`・`maidHide` が無い）
- [ ] **Step 3:** 実装する。参照元はメインカメラの `cullingMask` から `Charactor`・`Face` を外していたが、CRC ではプレイヤー（男性・透けたシルエット）も `Charactor` レイヤーに居るため、カリングマスクでは男性まで消える。設計書 5.3(4) の「CRC のキャラ API へ合わせる」に従い、`boMAN` で女性だけを選んで Renderer 単位で隠す（裁定として台帳へ）。影も消える違いは `docs/crc-porting-notes.md` に書く
- [ ] **Step 4:** ビルド・テスト（Expected: 92 件 PASS）
- [ ] **Step 5: 実機確認**（x-a〜x-e・x-n）。加えて:
  - 7-m: ON でメイドが消え、透けたプレイヤーは残る。OFF で元に戻り、もともと `enabled = false` の Renderer（`bra` など）は描かれないまま
  - 7-n: ON のまま `sepia` の「キャラに適用しない」を ON → 例外が無く、マスクはプレイヤーだけ白（プレイヤーが映らなければ黒）で、メイドの居た場所にも掛かる
  - 7-o: ON のままセーブを読み直す → 例外が無く、OFF で全員が戻る。`effectsEnabled = false`・`RestoreAll` でも戻る
- [ ] **Step 6:** コミット（`feat: メイド非表示を追加する`）

### Task 8: outlineColor

**Files:**
- Create: `src/Effects/OutlineColorEffect.cs`・`OutlineColorController.cs`（参照元を複製して下の変更点を入れる）、設定 `OutlineColorSetting`、`unity/Assets/Shaders/CopyDepthUrp.shader`（`_CameraDepthTexture` を `SV_Depth` に書く。ColorMask 0）、必要なら `unity/Assets/Shaders/OutlineColorUrp.shader`
- Modify: `src/EffectSettings.cs`・`src/PostEffectsPreset.cs`・`src/Manager/PostEffectManager.cs`、`assets/PostEffects/Shaders/crcposteffects*`
- Test: `Preset_HasFieldForPortedEffect` に `outlineColor`

**Interfaces:**
- Consumes: Task 1 の輪郭の調査
- Produces: `public static class DepthCopy { public static bool Blit(RenderTexture depthTarget); }`（`src/Rendering/DepthCopy.cs`。`_CameraDepthTexture` を `depthTarget` の深度バッファへ写す。シェーダーが無ければ false）。Task 9 も使う

- [ ] **Step 1: テストを書く** → 失敗を見る
- [ ] **Step 2:** 実装する。参照元はカメラの `CommandBuffer`（`AfterForwardOpaque`）で、`CM3D2/Toony_Lighted` 系の `OUTLINE` パスを「マスクの色 + カメラの深度」へ描き直していた（深度で本体の内側と壁越しの輪郭が消える）。CRC では:
  - `OutlineColorEffect` は `[ImageEffectOpaque] OnRenderImage` を持ち、`IDepthInputConsumer` で `Depth` を申告する
  - `OnRenderImage` の中で、マスク RT（`source` と同じ大きさ、ARGB32・Linear、深度 24）を作り、`DepthCopy.Blit` で画面の深度を写してから、透明でクリア（深度は消さない）→ Task 1 で確かめた輪郭パスを `CommandBuffer.DrawRenderer`（全サブメッシュ、ZTest LEqual）で描き、`Graphics.ExecuteCommandBuffer` で即時に描く。行列は Task 6 と同じ置き方
  - `SupportsOutline` は CRC のシェーダー名と輪郭幅のプロパティ名（Task 1）に合わせる。参照元の `renderQueue <= GeometryLast` の制限は、Task 1 で CRC の `DrawTransparentOutline` が 3000 前後の材質の輪郭も描くと分かれば外し、描かないなら残す（裁定として台帳へ）
  - `DepthCopy.Blit` が false のフレームは `source` をそのまま出す（Global Constraints）
  - 合成シェーダー `OutlineColor` は Task 1 で `posteffects` のものが数値どおりに描けると分かれば流用し、描けなければ `crcposteffects` に書き直す
- [ ] **Step 3:** ビルド・テスト（Expected: 93 件 PASS）
- [ ] **Step 4: 実機確認**（x-a〜x-e・x-n）。加えて:
  - 8-m: `showMask = true` で輪郭のマスクが表示され、キャラの輪郭線に沿っている。本体の内側や、壁・他のキャラの後ろの輪郭がマスクに入らない。前髪・顔の輪郭が、ゲームの描く輪郭と同じ範囲で入る
  - 8-n: `intensity`・`sampleRadius`・`tint`・`tintStrength` を変えて、輪郭の色が周りの色に染まる
  - 8-o: 見た目が参照元（COM3D2.5 の同じ設定）と大きく違う、または輪郭が取れないときは「ユーザーの判断待ち」に書く（ロードマップの完了条件）
- [ ] **Step 5:** コミット（`feat: 輪郭の色にじみを追加する`）

### Task 9: lightShafts

**Files:**
- Create: `src/Effects/LightShaftsEffect.cs`・`LightShaftsController.cs`（参照元を複製して下の変更点を入れる）、`LightShaftsSetting`（列挙の `[XmlType("LightShaftsShadowmapMode")]`・`[XmlType("LightShaftsResolution")]` を保つ）、`src/Effects/LightShaftsStage.cs`（メインカメラに付けて描画ホストの後処理の段から呼ばれる入口。`IDepthInputConsumer` で `Depth` を申告）、必要なら `unity/Assets/Shaders/LightShaftsDepthUrp.shader`・`LightShaftsColorFilterUrp.shader`
- Modify: `src/EffectSettings.cs`・`src/PostEffectsPreset.cs`・`src/Manager/PostEffectManager.cs`、テストの csproj（設定と列挙をリンク）
- Test: `Preset_HasFieldForPortedEffect` に `lightShafts`。`LightShaftsSetting_RoundTrip`（列挙 2 つ・`CurveData` を含む XML 往復）

**Interfaces:**
- Consumes: Task 1 の `lightshafts` バンドルの調査、Task 8 の `DepthCopy`
- Produces: `LightShaftsController` の接続:
  - `Prepare()`: カメラに `LightShaftsStage` を無効で付ける（無ければ）。光源の GameObject はまだ作らない
  - `Apply()`: 光源の GameObject（`Light` と `LightShaftsEffect`）を作るか使い回し、設定を写し、`LightShaftsStage.effect` に渡して `enabled = true`。無効→有効の変化で `LegacyEffectHost.instance.ClearFault(stage)`
  - `Restore()`: `LightShaftsStage.enabled = false`、光源の GameObject と RT を破棄する。カメラが替わったら `PrepareAll` が新しいカメラに Stage を付け、前のカメラの Stage は `Restore` で止まる

- [ ] **Step 1: テストを書く**（フィールドと XML 往復）→ 失敗を見る
- [ ] **Step 2:** 実装する。参照元からの変更点:
  - 光源の `Light` は作るが `enabled = false` にし、値（位置・向き・角度・範囲・色・cookie）を読むだけにする（URP がシーンのライトとして使うと、指向性ライトが主光源を奪う）
  - 参照元の `camera.depthTextureMode |= DepthTextureMode.Depth`（`LightShaftsController` の `Apply` と `LightShaftsEffect` の 2 か所）を消す。深度は `LightShaftsStage` の `IDepthInputConsumer` で申告する
  - ライト視点の深度マップ: 隠しカメラの `RenderWithShader` をやめ、`CommandBuffer` に参照元の隠しカメラと同じ行列（指向性は正射影・`size`、スポットは透視・`spotAngle`・`spotNear`/`spotFar`）を `SetViewProjectionMatrices` で置き、描く物を描く。描く物は `FindObjectsOfType<Renderer>` を 30 フレームごとに集め直したもののうち `cullingMask` のレイヤーに居るもの（Global Constraints の描く直前の確かめ）。値の形は参照元と同じ（RFloat に線形の深度、白でクリア。深度 24 を付ける）。線形化の基準になるライト側の near/far は、旧 `depth` シェーダーが読む組み込み変数（Task 1 で確かめた `_ProjectionParams` など）を `CommandBuffer.SetGlobalVector` でライトの値にして描き、描いた後にメインカメラの値へ戻す。旧シェーダーで合わないときは、near/far をプロパティで受け取る `LightShaftsDepthUrp` を書いて同じ値の形を出す。色フィルター（`colored`）は `colorFilterMask` のレイヤーで同じ形（ARGB32、`colorBalance` の灰色でクリア）。上書きマテリアルは元のマテリアルの色・テクスチャを持たないので、サブメッシュごとに元のマテリアルから Task 1 で決めた名前の色・テクスチャを `MaterialPropertyBlock` で渡して描く
  - Task 1 で Renderer 以外の描画物（Terrain など）が見つかった場合は、その決定（描くか、判断待ちに書くか）に従う
  - `OnRenderObject` の描画を `LightShaftsStage.OnRenderImage` の中へ移す。`source` → `destination` を Blit した後、エピポーラの各パスを参照元どおりに描き、最後の合成は `destination` の色と、`DepthCopy.Blit` で画面の深度を写した一時の深度 RT を `Graphics.SetRenderTarget(destination.colorBuffer, depthRT.depthBuffer)` で組んで描く（錐台は ZTest LEqual、全画面は Always）。`Graphics.activeColorBuffer` は使わない
  - エピポーラの各パスは参照元のバンドルのシェーダーを使う。Task 1 で `lightshafts` のシェーダーが CRC で正しく描けないと分かった場合は、この Task を「ユーザーの判断待ち」に書き（書き直すか、外すか。確かめたことと残る作業を添える）、Task 10 へ進む
- [ ] **Step 3:** ビルド・テスト（Expected: 95 件 PASS）
- [ ] **Step 4: 実機確認**（x-a〜x-e・x-i）。加えて:
  - 9-m: 指向性・スポットの両方で光の筋が出て、物の陰で筋が切れる。スポットの錐台が遮蔽物の前後にある場合、カメラが光の体積の内と外にある場合（ニア面と交わる場合を含む）で、壁越しに筋が出ない
  - 9-m2: ライト視点の深度 RT を読み戻し、既知の距離の物の値が near/far に従う。描いた後、メインカメラの描画（UI・半透明・後続のエフェクト）が崩れていない
  - 9-n: `shadowmapMode` の Dynamic・Static（Static で設定を変えたら作り直される）、解像度 4 段、`colored`（色の付いた物を通ると筋に色が付く）、`attenuationCurveEnabled`（カーブを変えると減衰が変わる）で、出力が設定どおりに変わり例外が無い
  - 9-o: 光源の `Light` がシーンの明るさを変えていない（ON/OFF で筋以外の画素が変わらない）
  - 9-p: `lightShafts` だけを ON/OFF → OFF の後、深度の要求とパスが残らない（x-e）。描画例外で止まった後、OFF→ON で再び描かれる
- [ ] **Step 5:** コミット（`feat: 光の筋を追加する`）

### Task 10: 最終確認

- [ ] **Step 1:** ビルド（警告 0）とテスト → Expected: エラー 0、95 件 PASS（Task 9 が判断待ちになった場合は 93 件）
- [ ] **Step 2:** `code-review` スキルで計画 5 の全変更（計画 4 完了時のコミット `4c910d2` から HEAD まで）をレビューし、指摘の取捨・修正はスキルに従う
- [ ] **Step 3:** 修正があれば再ビルド・再テストし、実機で x-b・x-e・x-n・x-o を再確認する
- [ ] **Step 4:** 同梱サンプルプリセット 9 本を描画させながら順に読み込み、例外が無いことを確かめる
- [ ] **Step 5:** `docs/progress.md` の「エフェクト一覧」で `lightShafts`・`outlineColor`・`maidHide` を「完了」（判断待ちになったものはそのまま）、「計画の状態」で計画 5 を完了、「次にやること」を「計画 6 を書く」にする。`docs/crc-porting-notes.md` に「計画 6 への申し送り」を足す
- [ ] **Step 6:** `commit` スキルでコミットする（Step 5 の台帳更新も同じコミットに入れる）

## 裁定の候補（実装時に台帳へ書く）

- `maidHide` はカメラの `cullingMask` ではなく、女性キャラの Renderer の `forceRenderingOff` で隠す（Task 7 の理由）。参照元との違いは、影も消えることと、メインカメラ以外（鏡・撮影用などの別カメラ）にも映らなくなること
- キャラマスクはメインカメラのカリング結果を使う。参照元のサブカメラはオクルージョンカリングを切っていたので、`includeOccluders = false` でも壁の裏のキャラがマスクに入ったが、こちらではオクルージョンカリングで落ちたキャラは入らない（壁の裏のキャラは画面に映っていないので、除外の見た目は自然になる）。2-q で確かめた結果を書く
- 頭部マスク・輪郭マスク・ライト視点の深度は、CommandBuffer の即時実行で描く（計画 4 の申し送りどおり）。頭部マスクは参照元と同じく遮蔽の判定が無い

## レビュー却下メモ

- なし（plan-review 1 回目の M1〜M3・I1〜I13、2 回目の N-M1・N-I1〜N-I8 はすべて取り込んだ）
