# URP の機能を使った画質向上（法線・SMAA/TAA・レンダースケール） Implementation Plan

**Goal:** 非 URP から直移植した部分のうち、URP が持つ機能で置き換えると画質が上がる 3 点を入れる。

1. 深度法線（`_CameraDepthNormalsTexture`）を、深度からの復元ではなく URP の法線プリパス（`_CameraNormalsTexture`）から作る
2. アンチエイリアスに URP の SMAA と TAA を「手法」として足す
3. レンダースケール（スーパーサンプリング / FSR）を新しいエフェクトとして足す

描画ホスト（`LegacyEffectHost` / `LegacyEffectPass`）の作りは変えない。

**Tech Stack:** C# (netstandard2.1, BepInEx 5)、URP 14 (Unity 2022.3.62)、HLSL（`crcposteffects`、`tools/build-shaders.ps1`）、xunit。

## 試作で確かめたこと（2026-12-03、実機、スロット 1 のラウンジ、1920×1080）

- `_CameraNormalsTexture`（`R8G8B8A8_SNorm`、ワールド空間）は、全 2,073,600 画素で長さ 0.9〜1.1 だった。壁・床・天井・椅子・植物・モブのどれも滑らかな法線が入っている。`ARGBFloat` の RT へ写して読んだ（画像は試作の一時ファイル）
  - `docs/crc-porting-notes.md` の「URP の `_CameraNormalsTexture` は使えない。大半が白い」は、SNorm の負の値が LDR の画像で切り捨てられた見え方だった可能性が高い。Unit 1 でスロット 0 の部屋でも同じ読み方で確かめ、記述を直す
- カメラの `antialiasing = TemporalAntiAliasing` だけでは TAA は走らない（URP が「MSAA が ON」で止める。色バッファの `antiAliasing` は 8）。`camera.allowMSAA = false` にすると `MotionVectorRenderPass@401` が積まれ、`_MotionVectorTexture` ができ、画面は崩れない
- TAA の設定は `UniversalAdditionalCameraData.taaSettings`（`ref TemporalAA.Settings` を返す。`quality`・`baseBlendFactor`・`jitterScale`・`mipBias`・`varianceClampScale`・`contrastAdaptiveSharpening`）
- `UniversalRenderPipeline.asset.renderScale = 1.5f` で色・深度とも 2880×1620 になり、エフェクトもゲームの UI も崩れない。ゲームは `renderScale` を書かない（`ApplicationConfigManager` は MSAA の段数だけを、オプション変更時に書く）
- URP のポスト処理は実質何もしていない（トーンマップ None、色調整 0）。TAA・SMAA は `PostProcessPass@550` の中で走り、プラグインのポスト処理後の段（600）はその後に掛かる

## Global Constraints

- 既存の XML の要素名と値の意味を変えない。新しい要素を足すだけで、無い XML では今までどおりに動く
- ゲームの値（カメラの AA・MSAA・TAA 設定、URP アセットのレンダースケールと拡大フィルタ）は、書き換える前の値を覚え、エフェクト OFF・`pluginEnabled = false`・プラグインの後始末のどれでも元へ戻す。ファイルには書かない
- 有効なエフェクトが 0 のフレームはカメラ設定を触らない
- 関数・クラスの中のコメントは「却下した案は採らない。採ると起きる問題」の形だけ
- 逆コンパイル結果をソースに取り込まない。URP の API は公開のものだけを呼ぶ（`taaSettings` は公開プロパティ）
- git worktree を使わない。`main` で直接作業し、Unit ごとにコミットする。`git push` はしない

## ゲームの値を書いて戻す仕組み（Unit 2・3 共通、Unit 2 の最初に作る）

既存の `OverrideTracker.Apply` は「今の値が今回の要求値と違えば外が書いた」とみなす。要求値が変わりうる設定（TAA の値、倍率）に使うと、ユーザーがスライダーを動かしただけで自分の書いた値を元の値として覚えてしまう。新しく次の純粋なクラスを作る（Unity に依存しない。テストする）。

```csharp
/// 1 つの値の所有。元の値と、最後に自分が書いた値を持つ
public sealed class ValueOverride<T>
{
    public bool isOwned { get; }
    // 未所有なら今の値を元の値として覚える。所有中で今の値が lastWritten と違えば、外が書いたとみなして元の値をその値にする。
    // その後 value を書き、lastWritten = value
    public void Apply(Func<T> read, Action<T> write, T value);
    // 所有中なら、今の値が lastWritten と同じときだけ元の値を書く (違えば外が書いた値を残す)。未所有にする。何度呼んでもよい
    public void Release(Func<T> read, Action<T> write);
    // 書かずに未所有にする (対象が破棄されたとき)
    public void Forget();
}
```

- 所有は**項目ごと**（AA の方式、SMAA の品質、`allowMSAA`、TAA の各値、レンダースケール、拡大フィルタ）。ゲームが 1 項目だけ書いても、他の項目の元の値に自分の書いた値が混ざらない
- 限界: 外が `lastWritten` と同じ値を書いたのは区別できない（その場合は元の値へ戻す）
- 対象（カメラ / URP アセット）の切り替えも純粋なクラス（`OverrideTarget<TTarget>` など。形は実装者が決める）に入れてテストする。契約:
  - 対象が別のインスタンスに変わったら、古い対象が生きていれば全項目を `Release` してから新しい対象へ `Apply` する。破棄済みなら `Forget`
  - 対象が null（メインカメラが無い、URP 以外のパイプライン）のフレームは、古い対象が生きていれば `Release` する
  - `Apply` の途中で例外が出ても、所有済みの項目は次の `Release` で戻る（項目ごとに独立）
- 今回の要求で所有しない項目は、その場で `Release` する（手法を TAA → SMAA → ポストエフェクトと変えたとき、TAA が持っていた `allowMSAA`・TAA の値・AA の方式が順に戻る）
- **`pluginEnabled = false` の経路**: `Plugin.LateUpdate` は `pluginEnabled` が false だと即 return するので、今は `RestoreAll` に届かない。`Plugin` に「前のフレームは有効で、今は無効」を検知して `postEffectManager.RestoreAll()` を 1 回呼ぶ処理を足す（`isEnable` = ウィンドウの表示とは別。起動時から無効なら何も書かれていないので何もしない）。既存の `gameEffect` の戻し漏れも同じ修正で塞がる

## Unit の順序と依存

| Unit | 内容 | 依存 | 触るファイル（主なもの） |
|---|---|---|---|
| 1 | 法線を URP の法線から作る | なし | `unity/Assets/Shaders/DepthNormalsFromDepth.shader`、`src/Rendering/DepthNormalsSupplier.cs`、`src/Rendering/LegacyEffectPass.cs`、`src/Config.cs`、設定タブの描画、`assets/PostEffects/Shaders/crcposteffects` |
| 2 | SMAA / TAA | なし（1 と同じファイルは触らない。ただし直列に進める） | `src/Effects/AntialiasingSetting.cs`、`AntialiasingController.cs`、新規 `src/Effects/CameraAntialiasingOverride.cs`、新規 `src/Effects/AntialiasingPlan.cs`、新規 `src/Effects/ValueOverride.cs` ほか、`src/Plugin.cs`（無効化の検知）、`tests/…Tests.csproj`（純粋なファイルのリンク） |
| 3 | レンダースケール | 2（ゲームの値を戻す仕組みと `EffectSettings`・登録の行が重なる） | 新規 `src/Effects/RenderScaleSetting.cs`・`RenderScaleController.cs`・`RenderScalePlan.cs`、`src/EffectSettings.cs`、`src/PostEffectsPreset.cs`、`src/Manager/PostEffectManager.cs`、`tests/…Tests.csproj` |
| 4 | 文書と最終確認 | 1〜3 | `README.md`、`docs/progress.md`、`docs/crc-porting-notes.md` |

1 人の担当が 1 → 2 → 3 → 4 の順に進める（実機は 1 つしか無く、`EffectSettings.cs` と登録の行が重なるため、並列にしない）。

## 性能の測り方（全 Unit 共通）

- 場面: スロット 1 をロードした直後のラウンジ、1920×1080、起動時プリセット「サンプルCRC」
- 測るもの: `QualitySettings.vSyncCount` が 0 であることを確かめ、`Application.targetFrameRate` の元の値を覚えてから -1 にする。60 フレーム捨てた後、300 フレームの `Time.unscaledDeltaTime` の平均（ms）。測り終えたら覚えた値へ戻す。`live-inspect` スキルの watch を使う
- 各 Unit の作業前に、その時点の `main` で基準値を先に測って `docs/progress.md` に書く
- 基準も変更後も 3 回ずつ測る。合否は「変更後の 3 回の中央値 − 基準の 3 回の中央値」で見て、基準の 3 回の幅（最大 − 最小）より小さい差は「差なし」と書く。不合格の線は「幅を超え、かつ +0.3 ms を超える」

## Unit 1: 法線を URP の法線から作る

**データの形**

```csharp
// Config.cs（設定タブ。プリセットには入れない。画面ごとの好みではなく環境の逃げ道なので）
public NormalSource normalSource = NormalSource.Urp;   // XmlType("NormalSource") { Urp, Depth }
```

- `Urp`: 画素ごとに `_CameraNormalsTexture` の長さが 0.5 を超えるならそれをビュー空間へ回して使い、そうでなければ今の復元を使う（空・DepthNormals パスを持たないシェーダーの画素）
- `Depth`: 今までどおり全画素を深度から復元する

**作業**

- [x] 作業前の基準値を測る（上の測り方。環境遮蔽 CORTAO が ON のプリセットで）
- [x] `DepthNormalsFromDepth.shader`: `_CameraNormalsTexture` と `_WorldToView`（`camera.worldToCameraMatrix`。カメラが -Z を向くビュー空間で、今の復元と同じ向き）を足し、`_UseUrpNormals`（float）で切り替える。法線は方向として `normalize(mul((float3x3)_WorldToView, normalWS))` で回す。回した後、今の復元と同じく `dot(n, p) > 0` ならカメラ側へ反転する（両面の材質がプリパスで裏向きの法線を書く場合に備える）。符号化（`EncodeDepthNormal`）と深度の扱いは変えない
- [x] `DepthNormalsSupplier.Supply`: `Config.normalSource` に応じて `_UseUrpNormals` と `_WorldToView` を渡す。`_CameraNormalsTexture` が null のフレームは復元にする
- [x] `LegacyEffectPass.SetRequestedInput`: 法線が要り、`normalSource == Urp` のとき `ScriptableRenderPassInput.Normal` も頼む（今は DBuffer のために毎フレームあるが、当てにしない）
- [x] 設定タブに「法線の作り方」（URP の法線 / 深度から復元）のコンボを足す。ツールチップか横の説明は足さない（既存の行と同じ形）
- [x] `tools/build-shaders.ps1` で `crcposteffects` を作り直し、`assets/PostEffects/Shaders/` ごとコミットする
- [x] 単体テスト: `ConfigXmlTests` に、`normalSource` の無い XML が `Urp` になること、`Depth` を書いて読めることを足す

**実機確認（合格の条件）**

- [x] （一部不合格: 斜めに見上げた天井。`docs/progress.md` の Unit 1 の行）1-a スロット 1 のラウンジで、`_CameraDepthNormalsTexture` を `Urp` と `Depth` の両方で `ARGB32` のまま読み、`DecodeViewNormalStereo` 相当で戻して比べる。床・壁・天井の平らな面の中央（各 3 点）で、法線の差（成分ごとの絶対差）が 0.05 以下。向きが逆（符号が反転）なら不合格。カメラを 90 度回した向き（`CameraMain` と `FPSCamera` を一時的に止めて transform を書く）と、斜めに見下ろした向きでも同じ比較をする（ワールド → ビューの回し忘れ・転置はカメラを回すと出る）
- [x] 1-a2 画面全体で、`Urp` と `Depth` の法線の内積が 0 未満（向きが逆）の画素の割合を数える。輪郭を除いて 1% を超えたら原因を調べる（植物の葉など両面の材質）
- [x] 1-b 同じ場面でモブの体・椅子の背の画素を拡大した法線の画像を 2 枚撮る。`Urp` では三角形の面の段が見えず、`Depth` では見える
- [x] 1-c 環境遮蔽（CORTAO、Kino の両方）・輪郭検出（法線を使うモード）・折り目・リムライトを 1 つずつ ON にして、真っ黒・上下反転・例外が無い。CORTAO は `Urp` と `Depth` のスクリーンショットを並べて、椅子やモブの面の縞が減っている
- [x] 1-d スロット 0 の部屋（移植メモで「使えない」と書いた場面）と、空が見える屋外で、`_CameraNormalsTexture` を `ARGBFloat` 経由で読み、深度と突き合わせて次の 2 つを数える: (i) 深度は物があるのに法線の長さが 0.5 以下の画素、(ii) 深度は背景（空）なのに法線の長さが 0.5 を超える画素。(i) の画素は復元に落ちていること（法線が (0,0,1) 固定などになっていないこと）を画像で見る。パスの並びから、深度テクスチャが法線と同じプリパス由来か（`CopyDepthPass` が不透明の描画より前か）も記録する。同じプリパス由来なら、法線を書かない物は深度にも入らないので、手前の物の深度に奥の物の法線が付く食い違いは起きない。別由来だった場合は、食い違う材質を移植メモに書き、既定を `Depth` にするかをユーザーの判断待ちにする
- [x] 1-e 全エフェクト OFF でパスが積まれず、カメラは `depthTextureMode` None・`requiresDepthTexture` false のまま
- [x] 性能: 上の測り方で `Urp` と基準を比べる。`ScriptableRenderPassInput.Normal` を頼む前後でパスの並びが変わらないこと（プリパスが増えていないこと）も記録する。増えていた場合はその分の時間を別に書く

## Unit 2: SMAA / TAA

**データの形**

```csharp
// AntialiasingSetting.cs に足す（既存の mode などは変えない）
public AntialiasingMethod method = AntialiasingMethod.PostEffect;   // XmlType("AntialiasingMethod") { PostEffect, Smaa, Taa }
public AntialiasingQuality smaaQuality = AntialiasingQuality.High;   // 自前の enum { Low, Medium, High }。URP の enum を XML に出さない
public TaaQuality taaQuality = TaaQuality.High;                     // { VeryLow, Low, Medium, High, VeryHigh }
public float taaFrameInfluence = 0.1f;        // baseBlendFactor = 1 - これ。0.01〜1
public float taaJitterScale = 1f;             // 0〜1
public float taaMipBias = 0f;                 // -1〜0
public float taaVarianceClampScale = 0.9f;    // 0.001〜10
public float taaSharpening = 0f;              // contrastAdaptiveSharpening 0〜1
```

- 既定値は URP の `TemporalAA.Settings.Create()` と同じにする（実装時に手元の DLL で値を確かめ、違えば合わせる）
- 純粋関数 `AntialiasingPlan.From(AntialiasingSetting, bool enabled)` が「カメラへ書く値」を返す。XML は UI を通らないので、ここで範囲へ収め、NaN・無限大は既定値にする

```csharp
public struct CameraAntialiasingState   // カメラへ書く値、兼、覚えておく元の値
{
    public int mode;            // AntialiasingMode の値
    public int smaaQuality;     // AntialiasingQuality の値
    public bool allowMsaa;
    public TaaValues taa;       // quality, baseBlendFactor, jitterScale, mipBias, varianceClampScale, contrastAdaptiveSharpening
}
```

- `method == PostEffect`: カメラは触らない（今までどおり `AntialiasingAsPostEffect` が描く）
- `method == Smaa`: `mode = SMAA`、`smaaQuality`。`allowMsaa` と `taa` は元の値のまま
- `method == Taa`: `mode = TAA`、`allowMsaa = false`、`taa` を書く
- `AntialiasingPlan` は値に加えて「どの項目を所有するか」を返す。`PostEffect` または無効 = 何も所有しない、`Smaa` = 方式と SMAA の品質、`Taa` = 方式・`allowMSAA`・TAA の 6 値（`quality`・`baseBlendFactor`・`jitterScale`・`mipBias`・`varianceClampScale`・`contrastAdaptiveSharpening`）
- `CameraAntialiasingOverride`（Unity に触る側。薄くする）: 上の「ゲームの値を書いて戻す仕組み」で項目ごとに所有する。対象はメインカメラ
- TAA が動く条件（URP の `CameraData.IsTemporalAAEnabled`）: MSAA が無い、カメラのポスト処理が ON、カメラスタックが無い、Overlay カメラでない、動的解像度が無い。CRC のメインカメラは今すべて満たす。満たさない条件があっても値は書き、URP が TAA を止める（AA 無しになる）。条件を補う書き換え（`renderPostProcessing` を立てるなど）はしない

**作業**

- [x] 作業前の基準値を測る
- [x] `AntialiasingSetting` に上の要素を足す
- [x] `AntialiasingPlan`（純粋関数）と `CameraAntialiasingState` を書き、テストする
- [x] `ValueOverride<T>` と対象の切り替えのクラスを書き、テストする。テストの `.csproj` は純粋なファイルを明示的にリンクしているので、新しいファイル（`ValueOverride`・`AntialiasingPlan`・enum・状態の型）を足す
- [x] `Plugin` に `pluginEnabled` の true → false を検知して `RestoreAll` を 1 回呼ぶ処理を足す
- [x] `CameraAntialiasingOverride` を書く。`Apply(Camera, plan)` と `Restore()`
- [x] `AntialiasingController`: `method != PostEffect` の間は `AntialiasingAsPostEffect` コンポーネントを描画に出さない（`EffectControllerBase<,>` の仕組みに沿い、コンポーネントの `enabled` を false にする形を取る。描画ホストは `isActiveAndEnabled` で外す）。毎フレームの適用の中で `CameraAntialiasingOverride.Apply` を呼び、エフェクト OFF・`Restore`・プラグインの後始末で `Restore` を呼ぶ。メインカメラを取れないフレームも `Apply(null, …)` を通して古いカメラを手放す
- [x] （実装中に追加）`TaaJitterRestorer`: ゲームの影の描画パス（`DirectionalLightCustomShadowRendererFeature` の `CustomRenderPass.RenderShadow`）が `camera.projectionMatrix` で行列を設定し直して TAA のジッターを外すので、Harmony の postfix でジッター付きの行列を設定し直す。ジッターが無いフレームは何もしない。これが無いと TAA は輪郭を滑らかにせず、MSAA だけが外れる（`docs/progress.md` の Unit 2 の 2-d）
- [x] UI: 「手法」コンボ（ポストエフェクト / SMAA / TAA）を先頭に足す。`PostEffect` のときだけ今の「方式」以下を出す。SMAA は「品質」、TAA は「品質」「フレームの混ぜ具合」「ジッターの大きさ」「ミップバイアス」「ばらつきの許容」「シャープ」。TAA のときは「MSAA は無効になります」の 1 行を出す
- [x] 単体テスト: `AntialiasingPlan`（3 手法の出力と所有する項目、範囲外・NaN の収め方）、`PresetXmlTests`（`method` の無い XML が `PostEffect`、新要素の読み書き）、`ValueOverride`（要求値の変更で元の値が変わらない、外が 1 項目だけ書いたときその項目だけ元の値が更新される、`Release` 直前に外が書いた値は残る、二重の `Release`、`Forget`）、対象の切り替え（生きている古い対象は戻す、破棄済みは書かない、null、A → B → A、途中の例外の後の `Release`）

**実機確認（合格の条件）**

- [x] 2-0 確認の前に、カメラの元の値を既定でない値にしておく（eval で `antialiasing = FXAA`、`antialiasingQuality = Low`、`taaSettings` の 6 値を既定と違う値に書く）。以下の「元へ戻る」は、この値と一致することで見る。全部終えたら起動直後の値へ戻す
- [x] 2-a `method = Smaa` で、カメラの `antialiasing` が SMAA、`allowMSAA` は true のまま。OFF にすると 2-0 の値へ戻る
- [x] 2-b `method = Taa` で、`allowMSAA` が false、パスの並びに `MotionVectorRenderPass` があり、色バッファの `antiAliasing` が 1。OFF にすると方式・`allowMSAA`・TAA の 6 値が 2-0 の値へ戻る
- [x] 2-b2 ON のまま手法を PostEffect → Taa → Smaa → PostEffect と変える。Taa → Smaa で `allowMSAA` と TAA の 6 値が戻り、Smaa → PostEffect で方式と SMAA の品質が戻る。途中で TAA のスライダーを動かしても、最後に戻る値は 2-0 の値のまま
- [x] 2-b3 TAA の間に eval で `antialiasingQuality` だけを書き換え、OFF にする。方式と `allowMSAA` は 2-0 の値へ戻り、自分の書いた TAA / false が残らない
- [x] 2-c `pluginEnabled = false`、`effectsEnabled = false`、プリセット「デフォルト」の読み込み、のどれでも 2-a・2-b の値が元へ戻る。`pluginEnabled = false` のまま数フレーム置いても戻ったまま。ウィンドウを閉じただけ（`isEnable = false`）ではエフェクトは掛かり続ける
- [x] 2-d TAA・SMAA それぞれで、窓枠や植物の葉を 400×225 に切り抜いた画像を OFF と並べ、輪郭の段が減っている。真っ黒・上下反転・例外が無い
- [x] 2-e TAA を ON にしたまま、環境遮蔽（CORTAO）・ブルーム・被写界深度・キャラマスクを使うエフェクト（輪郭の色にじみ）を 1 つずつ ON にする。カメラも場面も止めた状態で、連続する 8 フレームの画面を取り、隣り合うフレームの画素の差の平均を出す。TAA だけのときの差と比べて 2 倍を超えたエフェクトは「揺れる」と判定し、名前と数値を `docs/progress.md` の判断待ちに書く（その項目は確認済みと書かない）。例外・真っ黒は不合格
- [x] 2-e2 TAA を OFF → ON、手法の切り替え、解像度の変更（1280×720 へ変えて戻す）の直後の数フレームに、前の絵の残像が残り続けない（30 フレーム後の画面が切り替え前と差なし）
- [x] 2-f TAA を ON にしてカメラを動かす（`CameraMain` を一時的に止めて transform を書く）。モブの周りの尾引きの有無を連続フレームで記録する。動いているキャラ（歩くモブ、またはモーション中のメイド）を映せれば同じく記録する。映せなければ「動くキャラは未確認」と書く。尾を引いても不合格にはしない。README には見えたとおりの制約を書き、原因（MotionVectors パスの有無）は `_MotionVectorTexture` のキャラの画素を読んで確かめた範囲だけ書く
- [x] 2-g TAA を ON にしたままオプションで MSAA の段数を変えても、TAA が走り続ける（`allowMSAA` はカメラごとの値なので影響しないはず。ゲームの設定画面を eval から操作できなければ、`QualitySettings.antiAliasing` と URP アセットの `msaaSampleCount` を直接書いて確かめ、元へ戻す）
- [x] 性能: `method = PostEffect` かつ OFF の状態が基準値と差なし（+0.3 ms 以内）。SMAA・TAA の ON の値は記録だけする

## Unit 3: レンダースケール

**データの形**

```csharp
// EffectSettings.renderScale（プリセットに入る。ID は renderScale、表示名「レンダースケール」、カテゴリ Other）
public class RenderScaleSetting
{
    public bool enabled = false;
    public float scale = 1.5f;                                   // 0.5〜2.0（URP の上限は 2.0）
    public RenderUpscaleFilter filter = RenderUpscaleFilter.Auto; // 自前の enum { Auto, Linear, Point, Fsr }
}
```

- 純粋関数 `RenderScalePlan.From(RenderScaleSetting, bool enabled)` が、倍率・拡大フィルタと「どの項目を所有するか」を返す。倍率は 0.5〜2.0 へ収め、NaN・無限大は 1.0 にする。URP は 1.0 との差が 0.05 未満の倍率を 1.0 として扱うので、その範囲は 1.0 にそろえる
- 拡大フィルタを所有するのは、そろえた後の倍率が 1.0 未満のときだけ。1.0 以上では所有しない（`Release` して元の値に戻す）。URP は等倍でもフィルタが FSR なら拡大の処理を通すので、0.5 + FSR から 1.0 以上へ動かしたときに FSR を残さないため
- `RenderScaleController`（`GameEffectController` と同じく自前のコンポーネントを持たない）: `UniversalRenderPipeline.asset` の `renderScale` と `upscalingFilter` を、元の値を覚えてから書く。上の「ゲームの値を書いて戻す仕組み」で項目ごとに所有し、OFF・`Restore`・後始末で戻す。対象は今の URP アセット。アセットが別のインスタンスに変わったら、古いアセットが生きていれば元の値へ戻してから新しいアセットで覚え直す。URP 以外（null）のときも古いアセットを戻す
- UI では倍率が 1.0 未満のときだけ「拡大の方法」を出す

**作業**

- [x] 作業前の基準値を測る
- [x] `RenderScaleSetting`・`RenderScalePlan`・`RenderScaleController` を書き、`EffectSettings` と `PostEffectManager.Init` の Other に登録する（`gameEffect` の次）
- [x] `src/PostEffectsPreset.cs` に初期化子付きの `renderScale` フィールドを足す（プリセットの読み書きはこのクラスのフィールドを起点に対応を組むので、`EffectSettings` に足すだけでは保存されない）。リセットとコピーに新しい要素が入ることも確かめる
- [x] SceneCapture の取り込みには対応する定義を作らない。取り込んだとき `renderScale` が無効へ戻ることだけ確かめる
- [x] テストの `.csproj` に `RenderScalePlan`・`RenderScaleSetting`・enum のリンクを足す
- [x] UI: 「倍率」のスライダー（0.5〜2.0、既定 1.5）と「拡大の方法」
- [x] 単体テスト: `RenderScalePlan`（範囲・NaN、0.96 と 1.04 が 1.0 になる、1.0 以上でフィルタを所有しない）、`PresetXmlTests`（`renderScale` の無い XML が無効、読み書き、プリセットへの取り込みと適用の往復）

**実機確認（合格の条件）**

- [x] 3-0 確認の前に、アセットの元の値を既定でない値にしておく（eval で `renderScale = 0.9`、`upscalingFilter = Linear`）。以下の「元へ戻る」はこの値と一致することで見る。全部終えたら 1.0・Auto へ戻す
- [x] 3-a ON・1.5 倍で、色バッファと `_CameraDepthTexture` が 2880×1620。OFF で 3-0 の値へ戻る
- [x] 3-a2 ON のまま 0.5 + FSR → 1.0 → 1.5 と動かす。1.0 以上では `upscalingFilter` が 3-0 の値（Linear）へ戻っている。倍率を何度動かしても、OFF で戻る値は 3-0 の値のまま
- [x] 3-b `pluginEnabled = false`、`effectsEnabled = false`、プリセット「デフォルト」の読み込みのどれでも元へ戻る
- [x] 3-c 0.5 倍 + FSR、0.5 倍 + Point、2.0 倍で、真っ黒・上下反転・UI の欠け・例外が無い。0.5 倍の Point と FSR は見た目が違う
- [x] 3-d 1.5 倍で、環境遮蔽（CORTAO）・ブルーム・被写界深度・キャラマスクを使うエフェクト・Unit 2 の TAA を 1 つずつ重ねて、ずれ・例外が無い
- [x] 3-e 解像度を 1280×720 へ変えて戻しても崩れない
- [x] 性能: OFF の状態が基準値と差なし（+0.3 ms 以内）。1.5 倍・2.0 倍の ON の値は記録だけする

## Unit 4: 文書と最終確認

- [x] `README.md`: 収録エフェクトに「レンダースケール」、アンチエイリアスの SMAA / TAA（TAA は MSAA が無効になる・動くキャラで尾を引くことがある）、設定の「法線の作り方」を足す
- [x] `docs/crc-porting-notes.md`: 「URP の `_CameraNormalsTexture` は使えない」の節を、Unit 1 の 1-d の結果で書き直す。TAA・レンダースケールで分かったことを足す
- [x] `docs/progress.md`: 現在地・エフェクト一覧（`renderScale` を足して 50 件）・テスト件数・裁定を更新する
- [x] ビルド警告 0、テスト全件成功
- [ ] code-review スキルを通し、妥当な指摘を取り込む
- [x] 全エフェクト OFF で、カメラの AA・MSAA・`taaSettings`、URP アセットの `renderScale`・`upscalingFilter` が起動直後の値と一致する

## 確かめられていないこと

- スロット 0 の部屋で URP の法線が有効かどうか（1-d で確かめる）
- TAA のジッターが、即時描画で作るマスク（頭部マスク・輪郭マスクは `camera.projectionMatrix` を使う）と 1 画素未満ずれることの見え方（2-e で見る）
- 動くキャラでの TAA の尾引きの程度（2-f で記録する）
- サンプルプリセット「サンプルCRC」に新機能を入れるかは決めていない（この計画では入れない）

## レビュー却下メモ

2026-12-03 の plan-review（codex-review、gpt-6.1-sol）。R1〜R3・Y1〜Y6・Y8 は取り込んだ。

- Y7 のうち「法線を書かない材質の物を、別の向きの面の前に置いて確かめる」 — 見送り。深度テクスチャが法線と同じプリパス由来なら食い違いは構造上起きないので、まずパスの並びと 1-d の画素数で確かめる。別由来と分かった場合だけ、既定を `Depth` にするかを判断待ちにする
- Y9 のうち「TAA が動かない条件での表示・ログ・フォールバック」 — 見送り。CRC のメインカメラは今すべての条件を満たす。満たさないときは URP が AA 無しにするだけで害が無く、条件を補う書き換えはカメラ設定を余計に触ることになる。条件は計画と README に書く
