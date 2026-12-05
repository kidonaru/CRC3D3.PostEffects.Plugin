# CRC 固有の事情（移植メモ）

実機で分かった CRC 3D 3 の事情と、それに合わせて参照元（COM3D2 版）から変えた点。後の計画はここを前提に書く。

## 計画 2 以降への申し送り（計画 1 完了時点）【済。後の計画で反映した。経緯として残す】

- 描画ホストは、ポスト処理後（`AfterRenderingPostProcessing`）も不透明直後（`AfterRenderingSkybox`）も使え、2 段同時でも動く。計画 3 の「不透明直後が不可だった場合の対処」は不要
- 不透明直後に掛けたエフェクトには、その後の URP のポスト処理（カラーグレーディング）が重なる。深度系を不透明直後で描くときは色味の差に注意する
- COM3D2 の標準シェーダー（`Shader.Find("Hidden/...")`）や、ゲーム標準のエフェクトコンポーネントは CRC に無い前提で移植する。同梱バンドル（`imageeffects` など）に同等品があるか先に調べる
- メインカメラはシーンをまたいで同じインスタンス。カメラ差し替え時の組み直し（`EffectControllerBase.ReleaseComponent`）はコードでは扱っているが、実機では通らない
- 合成したキー・クリックはゲームに届かない。GUI 操作の確認は eval で代用し、実操作の確認はユーザーに頼む（`docs/progress.md` の「ユーザーの判断待ち」）
- 単体テストはゲーム同梱の Unity モジュールを参照するので、テスト実行にも `-p:GameDir` が要る。`LegacyEffectInvoker` を呼ぶテストは `[Collection("LegacyEffectInvoker")]` に入れて並列実行を避ける

## 計画 3 以降への申し送り（計画 2 完了時点）【済。後の計画で反映した。経緯として残す】

- 画像（LUT・オーバーレイ・レンズダート・ランプ）は `TextureFileCache` で読む。読めない理由（無い・壊れている・不正なパス・権限）は例外にせず、同じコントローラでは同じパスにつき 1 回だけログに出す。画像が必須のエフェクトは素通し、任意のものはその処理だけ省く
- 旧 Standard Assets のクラスは原本を持ち込めない（Asset Store EULA）。計画 3 以降で要るもの（ColorCorrectionCurves、DepthOfField 系、GlobalFog、SunShafts、EdgeDetect、Crease など）も、公開フィールド名と列挙型の名前・並びだけ合わせて `src/StandardAssets/` に自前で書く。マテリアルと一時 RT は `ImageEffectMaterials` を使い、一時 RT は null で初期化して try の中で取り、finally で返す
- XML の値は GUI の範囲を超えうる。反復回数・サイズ・縮小段数は描画側で上限を付け、縮小は短辺を超えない段数にする（計画 2 の code-review で BlurFx・Bloom・シネマティック／フィルミックブルームに足した）
- バンドルに無かったシェーダー: COM3D2 の Blur の FastBlur 系（`separableblurshader` で代用）、NoiseAndGrain の DX11 版は使っていない。計画 3 で使う `dofhdrshader`・`dx11bokehshader`・`fogshader`・`sunshaftsshader`・`edgedetectshader`・`creaseapplyshader`・`colorcorrectioncurvesshader` は `imageeffects` にある（「同梱バンドルのシェーダー」の表）
- 複数のブルームを重ねると 1 を超えた明るさが Screen 合成に入り、色のしみが出る（参照元と同じ式）

## シーン・カメラ

- タイトル画面のシーン名は COM3D2 と同じ `SceneTitle`（ビルド設定のシーン: `_crc`、`SceneADV`、`SceneWorld`、`SceneTitle`、`SceneRomanceSystem`）。セーブをロードすると `SceneWorld`
- メインカメラは `GameMain.MainCamera`（static、`CameraMain` 型）。Unity の `Camera` は `.camera`
- メインカメラはシーンをまたいで同じインスタンスのまま（セーブの再ロード、`CRC.GameSessionManager.ReturnToTitle("")` でのタイトル復帰、タイトルからのロードで `GetInstanceID` が変わらない）。
  カメラ上のエフェクトのコンポーネントもそのまま残る。カメラ差し替え時の組み直し（`PostEffectManager` の `_preparedCamera`）は CRC では通らない
- タイトル画面は 2D の UI 画像なので、エフェクトは見た目に出ない
- カメラの初期状態（エフェクト全 OFF）: 色空間 Gamma、`allowHDR = true`、`allowMSAA = true`、`depthTextureMode = None`、
  `UniversalAdditionalCameraData` は `requiresDepthTexture = false`・`requiresColorTexture = false`・`renderPostProcessing = true`・`antialiasing = None`。画面は 1600×900 のウィンドウ

## 入力の遮断（計画 1 Task 4）

参照元は NGUI（`UICamera.InputEnable`）・`CameraMain.SetControl`・`GizmoRender.global_control_lock` で、ウィンドウ上の操作がゲームへ抜けないようにしていた。CRC にはどれも無い。

- **カメラ操作**: `CameraMain.inputEnabled`（中身は `UltimateOrbitCamera.mouseControl`）を false にする。自分が無効化したときだけ戻すガードは参照元と同じ
- **ゲーム UI**: CRC の UI は uGUI（`EventSystem` 1 個 + `StandaloneInputModule`）。カーソルがウィンドウ上にある間は `EventSystem.current` の `enabled` を false にし、離れたら戻す。
  無効化中は `EventSystem.current` が null になる（無効化した EventSystem は登録から外れる）ので、戻す相手は自分で持っておく
- **ギズモ**: CRC に `GizmoRender` は無いので、ロックは持たない
- 実機で確かめたこと: カーソルをウィンドウ上へ動かすと `inputEnabled == false`・EventSystem の `enabled == false`、離すと両方 true へ戻る
- 確かめられていないこと: 実際のクリック・ホイールがカメラへ抜けないか。下の「合成入力」の理由で、自動では試せない

## 合成入力が届かない

- `keybd_event` / `mouse_event` で送ったキー・クリックは、ゲームの `UnityEngine.Input`（`GetKey` / `GetMouseButton`）に届かない。カーソル位置（`SetCursorPos`）だけは届く
- このため、キーバインド（`Alt+P`）と、クリック・ホイールが抜けないことの確認は、ユーザーの実操作に頼る（`docs/progress.md` の「ユーザーの判断待ち」）
- 画面は 150% のスケーリングで、PowerShell から座標を扱うときは `SetProcessDPIAware` を呼んでから `ClientToScreen` する

## devbridge の注意

- UI 倍率を 100% 以外にすると、`list_imgui_windows` は倍率を掛ける前の矩形を返す（400×600 の窓が 125% で 320×480 と出る）。`screenshot` の `window` 指定はその矩形で切り抜くので、右下が欠ける。窓自体は正しく描かれている

## 描画ホスト（計画 1 Task 5）

- `RenderPipelineManager.beginCameraRendering` で `UniversalAdditionalCameraData.scriptableRenderer.EnqueuePass` したパスは、CRC の URP でそのまま実行される
- ポスト処理後（`AfterRenderingPostProcessing`）でカメラ色へ書き戻すと、3D 画面だけにエフェクトが掛かり、会話枠・名前・字幕などのゲーム UI は元の色のまま（セピアで確認）。上下反転・真っ黒は無い
- シェーダーバンドルが無い・壊れているときは、パスは毎フレーム積まれるが画面は素通しになり、エラーは 1 回だけ出る。
  壊れたバンドルでは Unity 自身も `Failed to read data for the AssetBundle` を 1 回出す
- 実機確認では `LegacyEffectHost.lastEnqueuedFrame` が internal なので、eval からはリフレクションで読む

## 単純なエフェクト 5 種（計画 1 Task 6）

- ガンマ色空間 + HDR バッファでも、セピア・ビネット・ホワイトバランス・CAS シャープ・GT トーンマップに白飛び・暗転・上下反転・UI への漏れは出なかった
- **ビネットのシェーダー**: COM3D2 は `Shader.Find("Hidden/Vignetting")` などでゲーム同梱の標準シェーダーを使っていたが、CRC には無い。ゲーム標準の Vignetting コンポーネント（`PostEffects_Dummy.Vignetting`）も無い。
  `imageeffects` バンドルの `vignetteshader`・`separableblurshader`・`chromaberrationshader` を使う形に直した（`Hidden/VignetteShader`・`Hidden/SeparableBlur`・`Hidden/ChromaticAberration` として読め、`isSupported` は true）
- **ビネットの既定値は弱い**: 既定値は COM3D2 のゲーム設定（`intensity = -3.98`）の写しで、CRC の画面では目に見える変化がほとんど無い。強度や色収差を上げると効く。既定値をどうするかは計画 6 のサンプルプリセット確認で見る
- 連結（セピア + ビネット + CAS シャープ）はすべて画面に効き、カメラ上の並びは `ComponentOrder` の順（ビネット → セピア → CAS シャープ）
- 解像度を 1280×720 へ変えて戻しても、崩れ・例外は無い
- 全エフェクト OFF でパスは積まれなくなり、カメラ設定は上の初期状態と全項目一致、見た目も基準と同じ

## 不透明直後の位置と 2 段同時（計画 1 Task 6 Step 4）

- **不透明直後の位置: 可**。`AfterRenderingSkybox` で描くと、不透明物（建物）だけにセピアが掛かり、後から描かれる半透明物（入口のガラス戸）は元の色のまま正しく重なる。ゲーム UI にも掛からない
- **2 段同時: 可**。不透明直後のセピアとポスト処理後のビネットを同時に ON にすると、両方が効き、ビネットの色収差は画面全体に掛かる
- 注意: 不透明直後に掛けたエフェクトには、その後の URP のポスト処理（カラーグレーディングなど）が重なる。同じセピアでも、ポスト処理後に掛けたときより赤みが強く見える
- この場面にはキャラが居なかったので、髪の透過部分では確かめていない。計画 3 で深度系を試すときにキャラの居る場面で見る


## 同梱バンドルのシェーダー（計画 2 Task 1）

2026-11-29 に実機で各バンドルを読み、全アセットのシェーダー名・`isSupported`・パス数を取った。全シェーダーが `isSupported = True`。
`EffectShaders.GetShader(<バンドル>, <アセット名>)` の第 2 引数は左列。`posteffects` はプラグインが読込済みのものを読んだ。

| バンドル | アセット名 → シェーダー名（パス数） |
|---|---|
| `imageeffects` | `blurandflaresshader` → Hidden/BlurAndFlares (5)、`brightpassfiltershader` → Hidden/BrightPassFilter2 (2)、`chromaberrationshader` → Hidden/ChromaticAberration (3)、`colorcorrectioncurvesshader` → Hidden/ColorCorrectionCurves (1)、`colorcorrectionlutshader` → Hidden/ColorCorrection3DLut (2)、`colorcorrectionselectiveshader` → Hidden/ColorCorrectionSelective (1)、`contrastcompositeshader` → Hidden/ContrastComposite (1)、`creaseapplyshader` → Hidden/CreaseApply (1)、`depthfetchshader` → Hidden/ConvertDepth (1)、`dlaashader` → Hidden/DLAA (3)、`dofhdrshader` → Hidden/Dof/DepthOfFieldHdr (23)、`dx11bokehshader` → Hidden/Dof/DX11Dof (3)、`dx11noiseshader` → Hidden/NoiseAndGrainDX11 (5)、`edgedetectshader` → Hidden/EdgeDetect (7)、`fisheyeshader` → Hidden/FisheyeShader (1)、`fogshader` → Hidden/GlobalFog (3)、`grayscaleeffect_shader` → Hidden/Grayscale Effect (1)、`lensflareshader` → Hidden/LensFlareCreate (1)、`motionblur_shader` → Hidden/MotionBlur (2)、`nfaashader` → Hidden/NFAA (2)、`noiseshader` → Hidden/NoiseAndGrain (3)、`overlayshader` → Hidden/BlendModesOverlay (5)、`screenblendshader` → Hidden/BlendForBloom (11)、`separableblurshader` → Hidden/SeparableBlur (1)、`sepiatoneeffect_shader` / `sepiatoneshader` → Hidden/Sepiatone Effect (1)、`shaderfxaaii` → Hidden/FXAA II (1)、`shaderfxaaiii` → Hidden/FXAA III (Console) (1)、`shaderfxaapreset2` → Hidden/FXAA Preset 2 (1)、`shaderfxaapreset3` → Hidden/FXAA Preset 3 (1)、`simpleclearshader` → Hidden/SimpleClear (1)、`simplecolorcorrectioncurvesshader` → Hidden/ColorCorrectionCurvesSimple (1)、`ssaashader` → Hidden/SSAA (1)、`sunshaftsshader` → Hidden/SunShaftsComposite (5)、`tiltshiftshader` → Hidden/Dof/TiltShiftHdrLensBlur (9)、`vignetteshader` → Hidden/VignetteShader (1) |
| `cinematic` | `bokehsplattingshader` → Hidden/DepthOfField/BokehSplatting (2)、`cinematicbloomshader` / `cinematicbloomstencilshader` / `emissionshader` → Hidden/Image Effects/Cinematic/Bloom (15)、`cinematicdepthoffieldshader` → Hidden/DepthOfField/DepthOfField (24)、`cinematiclensaberrationsshader` → Hidden/LensAberrations (8)、`cinematicscreenspacereflectionshader` → Hidden/ScreenSpaceReflection (9)、`cinematictemporalantialiasingshader` → Hidden/Temporal Anti-aliasing (3)、`medianfiltershader` → Hidden/DepthOfField/MedianFilter (2)、`stylisticfogshader` → Hidden/Image Effects/StylisticFog (4)、`tonemappingcolorgradingshader` → Hidden/TonemappingColorGrading (13)、SceneCapture 用の `render*shader` 7 本 |
| `filmic` | `filmiceconvolvedshader` → Hidden/DepthOfField/MedianFilter (1)、`filmiceletterboxshader` → Hidden/FilmicLetterbox (1)、`filmicmedianfiltershader` → Hidden/DepthOfField/MedianFilter (2)、`filmicbloomshader` → Hidden/Image Effects/Cinematic/Bloom (15)、`filmicstreakshader` → Hidden/Kino/Streak (6)、`filmicbokehshader` → Hidden/Image Effects/Cinematic/Bloom (32) |
| `kino` | `bokeh` → Hidden/Kino/Bokeh (8)、`analogglitch` → Hidden/Kino/Glitch/Analog (1)、`digitalglitch` → Hidden/Kino/Glitch/Digital (1)、`isoline` → Hidden/Kino/Isoline (1)、`obscurance` → Hidden/Kino/Obscurance (10)、`ramp` → Hidden/Kino/Ramp (2)、`streak` → Hidden/Kino/Streak (6) |
| `lightshafts` | `colorfilter` → Hidden/ColorFilter、`coord` → Hidden/Coord、`depth` → Hidden/Depth、`depthbreaks` → Hidden/DepthBreaks (2)、`finalinterpolation` → Hidden/Final Interpolation、`interpolatealongrays` → Hidden/InterpolateAlongRays、`raymarch` → Hidden/Raymarch、`samplepositions` → Hidden/Sample Positions（指定の無いものは 1 パス） |
| `posteffects` | `cassharpen`、`charmaskchannel`、`charmaskcomposite` (2)、`charmaskoccluder`、`charmaskwhite`、`diffusion` (4)、`gttonemap`（PostEffects/GTToneMap）、`halftone` (2)、`kuwahara`、`obscurancemask`、`outlinecolor` (2)、`posteffect`（PostEffects/PostEffect）、`radialblur` (2)、`separatedbloom` (2)、`whitebalance`。指定の無いものは `Hidden/PostEffects/<名前>` で 1 パス |

注意:
- 同じシェーダー名が複数のアセットにある（`Hidden/Image Effects/Cinematic/Bloom` が 5 本、パス数も 15 と 32 で違う）。`Shader.Find` 相当の名前引きは使わず、必ずアセット名で取る
- COM3D2 の `Blur`（BlurFx）が使っていた FastBlur 系のシェーダーはどのバンドルにも無い。計画 2 Task 6 で `separableblurshader` を使って作る

## ブルーム系（計画 2 Task 3）

- CRC のカメラの色バッファは `RGB111110Float`（HDR だがアルファ無し・精度低め）。旧 Standard Assets の Bloom の `hdr = Auto` は `ARGBHalf` だけを HDR と見ていたので、それに合わせて `RGB111110Float` は LDR 扱い（Screen 合成）にしている。HDR 扱いにすると COM3D2 版のプリセットでキャラが白飛びする
- シーンの明るさはほぼ 1 以下なので、しきい値が 1 前後の既定値（シネマティック・フィルミックブルーム、光条）は変化が小さい。実機確認ではしきい値を下げて効きを見た
- フィルミックブルームはブルームの結果を光条の入力にだけ使い、画面へ合成するのは光条だけ（参照元と同じ）。しきい値を下げると画面全体が横に流れる
- シネマティックブルームの後ろにフィルミックブルームを重ねると、1 を超えた明るさが Screen 合成に入り、窓の周りに色のしみが出る（参照元と同じ式。単独なら出ない）

## アンチエイリアスとブラー（計画 2 Task 6）

- `AntialiasingAsPostEffect` は `imageeffects` の 7 本のシェーダーを方式ごとに使い分ける（FXAA2 → `shaderfxaaii`、FXAA3Console → `shaderfxaaiii`、FXAA1PresetA/B → `shaderfxaapreset2`/`3`、NFAA → `nfaashader`、SSAA → `ssaashader`、DLAA → `dlaashader` の 2 段）。7 方式とも OFF との差、隣の方式との差が出ることを窓枠の拡大で確かめた。NFAA の「生成法線を表示」は法線の可視化になる
- `BlurFx`（COM3D2 の内蔵 Blur に当たるもの）は FastBlur 系のシェーダーが無いので、`separableblurshader`（7 タップ）で組み立てた
  - `downsample` で縮小し、反復ごとにタップ間隔を `blurSize / 2^downsample + 反復番号` ピクセルにして縦横にぼかす（元の Blur と同じ考え方）
  - `blurType = StandardGauss` は縦・横の 2 方向。`SgxGauss` は間隔を半分にして縦・横・斜め 2 方向の 4 方向でぼかす。同じ値でも形が違い（SGX の方が丸く、ほぼ同じ強さ）、XML の `sgxGauss` を読み捨てない
  - タップ間隔が 2 px を超えるときは、分散が同じになるよう間隔を √n 分の 1 にして n 回（奇数）に分ける。1 回で広い間隔をとると 7 タップの間が埋まらず、`blurSize = 10`・`downsample = 0` で輪郭が 10 px ごとに何重にも写った
  - 実機では `blurSize`（0・3・6・10）、`blurIterations`（1・4）、`downsample`（0・1・2）のどれを上げても、窓枠の切り抜きの平均勾配が単調に下がった。`blurSize = 0`・反復 1 はぼけない（元の Blur と同じ）
  - COM3D2.5 の同じ設定との見た目の比較はしていない（COM3D2.5 を起動していない）

## 深度・法線（計画 3）

- 描画ホストは、有効なエフェクトの `IDepthInputConsumer.depthInput` を段ごとに集め、`ScriptableRenderPass.ConfigureInput` で URP に頼む。カメラの `depthTextureMode`・`requiresDepthTexture` は書き換えない。全 OFF・早期 return のフレームは両段とも `None` に戻す
- 不透明直後の段は `AfterRenderingSkybox + 1`（= 401）に置いた。URP の `CopyDepthPass` は 201、`DrawSkyboxPass` は 350 なので、深度はコピー済みで読める
- 実機のパスの並び（深度を頼んだフレーム）: `DepthNormalOnlyPass@150`、`CopyDepthPass@201`、`DBufferRenderPass@201`、`DrawObjectsPass@250`（不透明）、`DrawSkyboxPass@350`、`LegacyEffectPass@401`、`DrawObjectsPass@450`（半透明）、`PostProcessPass@550`、`LegacyEffectPass@600`、`FinalBlitPass@1001`
- **CRC は深度を頼まなくても毎フレーム `DepthNormalOnlyPass` と `CopyDepthPass` を走らせている**（DBuffer のデカールのため）。深度を頼んでもパスは増えない。深度を頼んでいないフレームとパスの並びは同じだった
- パスの中（`context.Submit()` の後、即時の `Graphics.Blit`）で読めるグローバル:
  - `_CameraDepthTexture`: 1600×900（色と同じ大きさ）。両段で読める。半透明（プレイヤーの透けた影）は入らない
  - `_CameraNormalsTexture`: 1600×900、`R8G8B8A8_SNorm`（URP 14 のワールド空間法線）。毎フレームある
  - `_CameraDepthNormalsTexture`: 無い（URP に無い。Task 2 で作る）
  - `_ZBufferParams = (9999, 1, 10, 0.001)`（reversed-Z、near 0.1・far 1000）、`_ProjectionParams = (-1, 0.1, 1000, 0.001)`（x = -1 は RT へ描く上下反転の投影）、`unity_CameraInvProjection` はカメラの `projectionMatrix.inverse` と同じ。即時の Blit でもカメラの値が残っている
- 深度を `depthfetchshader`（`Hidden/ConvertDepth`）で色にして撮ると、部屋の形が画面と同じ向きで出た（上下反転なし）
- URP の `_CameraNormalsTexture` は使える（2026-12-03、URP の機能を使った画質向上の計画の Unit 1 で確かめ直した）。計画 3 で「大半が白く使えない」と見たのは、`R8G8B8A8_SNorm` の負の成分が LDR の画像で切り捨てられた見え方だった。`ARGBFloat` の RT へ Blit してから `ReadPixels` で読むと、壁・床・天井・家具・モブ・屋外の建物と地面のすべてに長さ 1 の法線が入っている
  - 1920×1080 で数えた結果: スロット 0 の部屋（窓の外に空と街）は、深度に物があるのに法線の長さが 0.5 以下の画素 0 / 1,787,790、深度が背景（空）なのに法線の長さが 0.5 を超える画素 0 / 285,810。スロット 0 の窓の外へカメラを出した屋外（空・海・建物・高架）は 0 / 593,061 と 0 / 1,480,539。スロット 1 のラウンジは物 2,073,600 画素で 0
  - パスの並びは `DepthNormalOnlyPass@150` → `CopyDepthPass@201` → `DrawObjectsPass@250`。深度テクスチャのコピーは不透明の描画より前なので、法線と同じプリパスの深度が入る。法線を書かない物は深度にも入らず、手前の物の深度に奥の物の法線が付く食い違いは構造上起きない（上の 0 件と合う）
  - URP の法線は頂点法線を補間した滑らかなもの（シェーディングに使う法線）。平らな面でも、メッシュの頂点法線が均されていれば傾く。スロット 1 のラウンジの天井は、壁際の範囲でワールド空間の法線が (0, −0.95〜−0.99, 0.12〜0.30) と最大 17° 傾いていた（深度からの復元では真下）。机の箱の側面も同じく均されている
  - URP は `_CameraNormalsTexture` を毎フレーム設定し直す（パスの中でグローバルを黒に差し替えても、次のフレームには元の RT に戻っていた）
- 深度法線（`_CameraDepthNormalsTexture`）は `DepthNormalsSupplier` が `crcposteffects` の `Hidden/CRC3D3/DepthNormalsFromDepth` で作る（旧来と同じ `EncodeDepthNormal` の符号化。RG = ビュー空間法線、BA = 線形 0〜1 の深度）
  - 法線は「設定」タブの「法線の作り方」（`Config.normalSource`。プリセットには含めない。2026-12-05 に一度プリセットの `normals.source` へ移し、同じ日に設定タブへ戻した）で選ぶ。「URP の法線」（`Urp`）は `_CameraNormalsTexture` を `camera.worldToCameraMatrix` でビュー空間へ回して使い、長さが 0.5 以下の画素だけ深度から復元する。既定の「深度から復元」（`Depth`）は全画素を深度から復元する（計画 3 からの方式）。既定を `Depth` にしたのは、平らな面の傾きが環境遮蔽のむらとして出るより、面の段の方が自然に見えるため（2026-12-04 のユーザーの判断）
  - `Urp` のときは描画ホストが `ScriptableRenderPassInput.Normal` も頼む。頼んでもパスの並びは変わらない（CRC は DBuffer のために法線プリパスを毎フレーム走らせている）
  - 実機での `Urp` と `Depth` の比べ: 床・壁の平らな面は 4 つの向き（正面・90 度回した向き・斜めに見下ろす・斜めに見上げる）で一致（成分の差 0〜0.04）。向きが逆の画素は輪郭を除いて 0.007〜0.77%。モブの体と椅子の背は、`Depth` では三角形の面の段が出て、`Urp` では滑らか。環境遮蔽（CORTAO）の面の段と、輪郭検出（三角形・深度法線）の椅子の背の内側の破線が `Urp` で消えた
  - 実機の値: 床は法線が上（G 0.77）、天井は下（G 0.20）、左の壁は右向き（R 0.81）、空は `(0.5, 0.5)`・深度 1.0（最前面の 0 にならない）。床の深度 0.006 は far 1000 で約 6 m
  - 逆投影は `GL.GetGPUProjectionMatrix(projectionMatrix, false)` の逆行列で上下が合った（`renderIntoTexture = false`）
  - `Depth` の法線は面ごとの向き（三角形の面が見える）。近景のキャラと背景の境目は、どちらかの面の向きになり、斜めの面はできない
  - 解像度を変えると、次のフレームから深度法線も同じ大きさで作られる
  - 時計の UI（左上の `06:03` の枠）は深度にも入っている（メインカメラが描くため）。深度や法線で輪郭を取るエフェクトは、この UI の枠にも反応しうる
- `crcposteffects` のビルド: `powershell -ExecutionPolicy Bypass -File tools/build-shaders.ps1`（Unity 2022.3.62f2 のバッチモード、1 分ほど）。出力は `assets/PostEffects/Shaders/crcposteffects` で、配備（`-p:Deploy=true`）で一緒にコピーされる
- 参照元のサブカメラの深度（`SceneCapture/RenderDepthCutoutShader`、`cinematic` バンドル）は `EncodeFloatRGBA(Linear01Depth)` を色に書く。即時描画で板を 1・10・100 m に置いて読むと `(0, 0.255, 0.024, 0.35)` などで、`Linear01Depth = 距離 / far` を `EncodeFloatRGBA` したものと一致した（即時描画では `GL.invertCulling = true` にしないと板が描かれない）
- `filmicbokehshader` の visualize（パス 26）は、ピント内が赤、手前のボケが白、奥のボケが暗い灰色。全体が赤く見えても「ピントが合っていない」ではない
- 描画パスの中の値を読むには `LegacyEffectPass.debugProbe` に処理を入れ、エフェクトが無いときは `LegacyEffectHost.debugForcePostInput` を立ててパスを積ませる。マテリアルに一様なテクスチャを渡して 1 画素読むと、シェーダーの式を数値で確かめられる

## 被写界深度 DepthOfFieldScatter（計画 3 Task 6）

`imageeffects` の `dofhdrshader`（`Hidden/Dof/DepthOfFieldHdr`、23 パス）と `dx11bokehshader`（`Hidden/Dof/DX11Dof`、3 パス）。値の名前はバンドル内の文字列と `Shader.GetPropertyName` で確かめた。

| シェーダー | パス | 入力 | 出力・役割 | 値 |
|---|---|---|---|---|
| dofhdr | 0 | 深度 | CoC をアルファへ（入力の色は読まない） | `_CurveParams` = (1, focalSize, aperture/10, ピント距離/far) |
| dofhdr | 2 | 手前の CoC | 手前の CoC をぼかす | `_Offsets` |
| dofhdr | 3 | 手前の CoC | 背景の CoC と重ねる | |
| dofhdr | 4 | 深度 | 手前の CoC を取る | |
| dofhdr | 5 / 21 | 色 + CoC | 箱ぼかし（21 は高解像度用） | `_Offsets` |
| dofhdr | 6 | 色 + CoC | 半分の大きさへ縮小 | |
| dofhdr | 9 | 元 + `_LowRez` + `_FgOverlap` | DX11 低解像度の合成 | `_Offsets` |
| dofhdr | 11 / 17 | 縮小した色 | ぼかし（サンプル少 / 多） | `_Offsets` |
| dofhdr | 12 / 18 | 元 + `_LowRez` | 合成（サンプル少 / 多） | `_Offsets` |
| dofhdr | 13 | `_FgOverlap` + 深度 | 手前の CoC を広げてアルファへ | |
| dofhdr | 15 / 19 | 色 | 明るさの変化を見るための縮小 / ぼかし | `_Offsets` |
| dofhdr | 16 | 色 + CoC | CoC の可視化（白 = ぼける、黒 = ピント） | |
| dofhdr | 20 | 色 + CoC | 高解像度でアルファを敷く | |
| dx11 | 0 | 色、`_BlurredColor`、`_FgCocMask` | 明るい点を `pointBuffer`（Append、float3 + float4 = 28 バイト）へ集め、元の点を暗くする | `_SpawnHeuristic`、`_BokehParams` = (拡大率, 強さ, 閾値 0.005〜4, ぼけ幅) |
| dx11 | 1 / 2 | `pointBuffer`、`_MainTex`（ボケ画像） | 点を粒として描く（低 / 高解像度） | `_Screen` = (1/幅, 1/高さ, ぼけ幅) |

- `Graphics.SetRandomWriteTarget(1, バッファ)` で集める（Append のカウンタは毎回 0 から）。描く前に `ComputeBuffer.CopyCount` で頂点数を間接描画の引数へ写し、`Graphics.DrawProceduralIndirectNow(MeshTopology.Points, …)`。実機で 1 フレーム 4867 粒が集まった（閾値 0.2）

## 計画 4 以降への申し送り（計画 3 完了時点）【済。後の計画で反映した。経緯として残す】

- 深度を読むエフェクトは `IDepthInputConsumer.depthInput` で要る入力（`Depth` / `DepthNormals` / `None`）を返す。設定で変わるなら毎フレームの値を返せばよい（描画ホストが段ごとに集め、次のフレームから `ConfigureInput` に反映する）。カメラの `depthTextureMode`・`requiresDepthTexture` は触らない
- `_CameraDepthNormalsTexture` は `DepthNormalsSupplier` がパスの中で作る。法線は深度から復元した面の向きなので、ノーマルマップの細かい凹凸は入らず、三角形の面が見える。深度に入らない半透明（透けたプレイヤー、髪の半透明部分）は法線にも入らない
- CRC 用のシェーダーは `unity/Assets/Shaders/` に置き、`powershell -ExecutionPolicy Bypass -File tools/build-shaders.ps1` で `crcposteffects` を作り直して `assets/PostEffects/Shaders/` ごとコミットする（Unity 2022.3.62f2、1 分ほど）。アセット名はファイル名の小文字
- CRC のカメラの色（`RGB111110Float`）はアルファを持たない。参照元や旧 Standard Assets がアルファに値（CoC・マスク）を書く場合は、`ARGBHalf` の一時 RT に写してから処理する
- 旧 Standard Assets の同梱シェーダーは Unity 5 以降の形のものがある（`GlobalFog`・`SunShafts`）。COM3D2 版の公開フィールドから新しい形の値へ当てる必要があるか、バンドル内の文字列と実機の数値確認（`debugProbe` + 一様なテクスチャ）で確かめる
- 組み込みのグローバル（`unity_FogColor` など）しか読まないシェーダーは、描画の間だけ `Shader.SetGlobal*` で差し替え、finally で戻す
- 描画ホストは同じ 2 枚の RT を交互に次のエフェクトの入力に使う。入力 RT の `filterMode` などを変えたら finally で戻す
- 実機確認では、メイドが画面に映る場面を今のセーブ（スロット 0）で作れていない。キャラマスク（計画 5）の前に、メイドの居る場面への移り方を決めておく

## 計画 5 への申し送り（計画 4 完了時点）【済。後の計画で反映した。経緯として残す】

- Hub 系 3 種（パラフィン・距離フォグ・リムライト）は、`CharacterMask.isAvailable` が false の間、GPU へ渡す `maskMode`・`excludeFace` を 0 にしている（各モデルの `ConvertToBuffer`）。保存値はそのまま。`isAvailable` が true になれば保存値が渡る。リムライトの既定は「キャラのみ・顔にかけない」なので、計画 5 までは画面全体に掛かる
- 頭部マスクは `PostEffectHub.Render` で PostEffect マテリアルの `_HeadMaskTex` に `Texture2D.blackTexture` を渡している。参照元の `BuildHeadMask`・`DrawMaskRenderers`（CommandBuffer で頭部 Renderer を R=顔 / G=髪に塗る）は持ち込んでいない。戻すなら `Render` の `Graphics.Blit` の前で RT を作り、`material.SetTexture` で渡す（CommandBuffer ではなく即時描画か、`Graphics.ExecuteCommandBuffer`）
- `RimlightEffectModel.needsHeadMask` はモデルの公開プロパティとして残してある（基底からは外した）。頭部マスクを作るときに基底の仮想プロパティへ戻す
- `needsCharacterMask` の経路: 描画ホストが段コンポーネントの `OnPreCull` を呼ぶ → `PostEffectHub.OnPreCullFromStage` → `CharacterMask.Render(camera)`。今は `CharacterMask.isAvailable` が false なので何も描かない
- 段コンポーネントは `INormalsOptionalConsumer`。法線を作れなかったフレームも描画ホストに飛ばされず、Hub が法線の要るモデルだけを外す

## 計画 6 への申し送り（計画 5 完了時点）【済。後の計画で反映した。経緯として残す】

- キャラマスクは `CharacterMask.Render(camera)` で要求し、同じフレームの `OnRenderImage` から `CharacterMask.texture` を読む（メインカメラだけ。要求が途絶えて 2 フレームで RT と材質が返る）。R がキャラ。内蔵エフェクトでキャラを除外するときも同じ経路を使う
- 頭部マスクは `PostEffectHub.BuildHeadMask` が R=顔・G=髪で作る。Hub 以外で使うなら同じ CommandBuffer の描き方を使い、投影は `camera.projectionMatrix` をそのまま渡す（`GL.GetGPUProjectionMatrix` を通さない）
- 深度を持つ一時 RT が要るときは `DepthCopy.Blit(rt)`（`_CameraDepthTexture` を `SV_Depth` へ写す）。`IDepthInputConsumer` で深度を申告していること
- 書き換えたゲームの値を戻すときは `OverrideTracker`（`Apply`・`Prune`・`RestoreAll`）を使う
- スポットの光の筋は、カメラが錐台の near の面の高さに近いと出ない（`range` ではなく配置で決まる。シャドウマップと C# の入力は参照元と同じ）。`docs/progress.md` の「ユーザーの判断待ち」。実機で光の筋を確かめるときは、光源を目の高さより 1.6 m 以上上に置くか、`spotNear` を小さくする
- 残っている確認はメイドが映るセーブ待ち（頭部マスクの顔・髪、前髪・顔の半透明、maidHide の見た目、半透明のキューの輪郭）

## 計画 6 の調査（計画 6 Task 1、2026-11-29）

### 内蔵レンダラー機能
- メインカメラ（`CameraMain`）の `UniversalAdditionalCameraData.scriptableRenderer` は `UniversalRenderer`。機能の一覧は `ScriptableRenderer` の非公開プロパティ `rendererFeatures`（`List<ScriptableRendererFeature>`）をリフレクションで読む（ゲームの `ApplicationConfigManager` も同じ読み方をしている）
- 並びと既定の `isActive`（スロット 0 をロードした状態）: `DrawOpaqueOutline`・`DrawTransparentOutline`（`OutlineRenderObjectsFeature`）1、`FrameBufferCopyRenderFeature` 1、`DrawOverlayEffects`（`RenderObjects`）1、**`BloomEffect`（`URPBloomEffect`）1**、`EmissiveBloomEffect`（`URPBloomEffect`）0、`DecalRendererFeature` 1、**`URPSepiaEffect`・`URPMonochromeEffect`・`URPNoiseEffect`・`URPKawaseBlurEffect`・`URPHueSaturationEffect` 0**、`LightCustomParameterRendererFeature`・`DirectionalLightCustomShadowRendererFeature`・`HairOwnerMask` 1
- 6 種とも `Assembly-CSharp` の `ScriptableRendererFeature` の派生で、止める・戻すは基底の `SetActive(bool)` と `isActive` だけで足りる（設定は `settings` / `setting` フィールド。触らない）
- 普段のプレイで効いているのは `BloomEffect` だけ。`SetActive(false)` で天井やダウンライトの光のにじみが弱まる（`bloomIntensity` 0.4275 は、オプションのブルームの強さ 0〜0.3 を 0〜1.425 へ写した値）。`URPSepiaEffect` を `SetActive(true)` にすると画面全体がセピアになる。`EmissiveBloomEffect` を ON にするコードはゲームに見当たらない
- 実行時のインスタンスは `ScriptableRendererData` のアセットのもの。`SetActive` はメモリ上のフラグで、ファイルには書かれない。セーブの読み直しでカメラ・レンダラー・機能・プロファイルのインスタンスは入れ替わらなかった（`GetInstanceID` が同じ）

### ゲームが有効フラグを書く場面
- 毎フレームの書き戻しは無い（`BloomEffect` を `SetActive(false)` にして 1200 フレーム `watch` し、その間にセーブを読み直しても false のまま）
- オプション（`ApplicationConfigManager`）は `BloomEffect` の `settings.bloomIntensity` を書くだけで、有効フラグは書かない
- フォトモード（`CrcMove.PhotoMode.Effect`）がフィルター・エフェクトを足す・外す・リセットするときに `SetActive(true/false)` を書く。セピア・モノクロ・ノイズ・ぼかし（Kawase）・ブルームはフィルター、色相彩度はエフェクト。ブルームのフィルターは**一覧の最初の `URPBloomEffect`（普段から ON の `BloomEffect`）**を使う
- そのため、プラグインが止めている間にフォトモードで同じ機能を外す（false を書く）と区別できず、プラグインを OFF にしたとき止める前の値へ戻る（計画 6 の Review Focus 2 の制約。`docs/progress.md` の判断待ち）

### Volume の Bloom
- `__GameMain__`（DontDestroyOnLoad）の `Global Volume`（グローバル、優先度 0）の `Global Volume Profile`（共有アセット。実行時の複製ではない）に URP の `Bloom` が 1 つある。`active` は false（`intensity` 1 に上書き指定はあるが効いていない）。`VolumeManager` のスタックのブルームも無効
- ゲームのコードにこの `Bloom` を触るところは見当たらない（`Scourt.CustomPostProcessing.Bloom` は別物）。止めても今の絵は変わらないが、設計書 5.3(6) どおり `bloom.gameEffectDisabled` の対象に含める（`active` を書くのは共有アセットのメモリ上の値なので、OFF で必ず戻す）

### x-p の式
```csharp
string.Join(",", ((System.Collections.Generic.List<UnityEngine.Rendering.Universal.ScriptableRendererFeature>)typeof(UnityEngine.Rendering.Universal.ScriptableRenderer).GetProperty("rendererFeatures", System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(UnityEngine.Camera.main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().scriptableRenderer)).ConvertAll(x => x.isActive ? "1" : "0").ToArray()) + "|vb=" + ((UnityEngine.Rendering.Universal.Bloom)UnityEngine.Object.FindObjectOfType<UnityEngine.Rendering.Volume>().sharedProfile.components.Find(c => c is UnityEngine.Rendering.Universal.Bloom)).active
```
既定は `1,1,1,1,1,0,1,0,0,0,0,0,1,1,1|vb=False`

## 計画 5 の調査（計画 5 Task 1、2026-11-29）

### キャラを画面に映す
- スロット 0 をロードした直後、メイド（`allCharaList` の `boMAN` が false の 4 人）はカメラに映っていない。メイドの GameObject の位置は原点のままで、実際の位置は `body0.trsHead` にある（例: 内海苺は 1 つ下の階 y≈29、プレイヤーは y≈41）
- ゲームは、プレイヤーの居る場所に居ないメイドの Renderer に `forceRenderingOff = true` を立てて隠している（毎フレームではなく、出来事のたびに書く。eval で false にしても次のフレームに戻されなかった）
- カメラは `UltimateOrbitCamera` が無効で、別のコンポーネント（`CameraMain`）がプレイヤーに追従させる。`SetTransformDirect` や `transform` の書き換えは次のフレームに戻される
- `forceRenderingOff` を外し、`beginContextRendering` でカメラを置き直してもメイドは映らなかった（`isVisible` が 0 のまま）。eval だけでメイドを映す方法は見つからず、「ユーザーの判断待ち」に、メイドが映る場面のセーブを用意してもらう案を書いた
- 受付・コンシェルジュなどの NPC はレイヤー 0（Default）に居て、キャラのマスクには入らない。プレイヤー（`MyURP/MyURPPlayerSilhouette` の透けたシルエット）はレイヤー 6 で、三人称の視点なら画面に映る。メイドが映らない間のマスクの確認はプレイヤーで行う
- メニューの「フィールド撮影モード」は `CrcMove.PhotoMode.PhotoModeManager.StartPhotoMode` で、今いる場所での撮影の UI を開く（メイドを呼ぶかは未確認。状態が多いので eval からは開かない）

### キャラの描画
- レイヤー: Charactor=6、Face=10。メイドの本体・顔・髪・アクセサリとプレイヤーはすべて 6。メインカメラの `cullingMask` は 6 を含む
- シェーダーとパスの LightMode: `MyURP/MyURPShader` は `UniversalForward`・`HairOwnerMask`・`SHADOWCASTER`・`DepthOnly`・`DepthNormals`。`MyURPOutlineShader` は同じ + `Outline`。`MyURPPlayerSilhouette`・`MyURPMosaicShader` は `UniversalForward` だけ。キャラの本体を 1 回ずつ描くには `ShaderTagId` に `UniversalForward` だけを並べればよい（輪郭の殻は入らない。参照元の置換シェーダーも本体だけを塗っていた）。モザイク（`moza`）もレイヤー 6 の `UniversalForward` なのでマスクに入る
- `renderQueue` は 2000〜3173。顔の Renderer `Face002` は 17 サブメッシュで、その一部と前髪が 3000 前後
- メインカメラの `useOcclusionCulling` は true。シーンに Terrain は無い
- 輪郭の太さは `_OutlineWidth`、色は `_OutlineColor`・`_OutlineTex`

### 頭部スロット
- `TBody.SlotID` と `TBody.GetSlot(int)` は COM3D2.5 とほぼ同じ。スロットの `obj`・`boVisible` も同じ名前
- 調べたメイドでは、`head` → `Face002`（17 サブメッシュ。目・眉なども含む）、`hairF` → `crc2_HairF322`、`hairR` → `crc2_HairR222`、`accHead` → `accHead_1_006`。他の頭部スロットは空

### 輪郭
- `OutlineRenderObjectsFeature` が 2 つ: `DrawOpaqueOutline`（`AfterRenderingOpaques`、不透明のキュー）と `DrawTransparentOutline`（`BeforeRenderingTransparents`、半透明のキュー）。どちらも全レイヤーが対象。半透明のキュー（3000 前後）の材質の輪郭も描かれる
- `HairOwnerMaskRenderFeature`（`renderPassEvent` 449、全レイヤー）が髪と顔の芯のマスク（`m_OwnerTexture`・`m_FaceCoreOwnerTexture` ほか）を作っている。中身の形は調べていない。頭部マスクには使わず、自前で描く

### 参照元バンドルのシェーダー
- `posteffects` の `CharMaskComposite`・`CharMaskChannel`・`CharMaskWhite`・`CharMaskOccluder`・`OutlineColor` と、`lightshafts` の 7 本は、どれも読めて `isSupported` が true
- `CharMaskComposite` のパス 0: マスクが白の画素は `_SrcTex`（元画像）、黒の画素は入力（効果後）を出す。期待どおり
- `CharMaskWhite`: `CommandBuffer.DrawMesh` + `Graphics.ExecuteCommandBuffer` で 1.0 を書く
- `lightshafts/depth`: 線形の深度を書くが、正規化に `_ProjectionParams`（メインカメラの遠い面 1000）を使う。描く間だけ `_ProjectionParams` をライトの値 `(1, near, far, 1/far)` にすると、距離 / far になる（2.5 → 0.25、5 → 0.5）。新しいシェーダーは要らない
- `lightshafts/colorfilter`: 元のマテリアルの `_Color` を読む（`MaterialPropertyBlock` で `_Color` を緑にすると 0.5 の緑が出た。`_MainTex` だけでは何も出ない）
- `lightshafts/coord` の MRT: パラメーター無しで GL の全画面の四角を描いても、2 枚とも何も書かれなかった。参照元が渡す値（エピポーラの寸法・ライトの位置など）が要るので、使えるかは計画 5 Task 9 の最初に参照元と同じ値で確かめる。`finalinterpolation` の錐台も同じ
- スロット 0 は一人称（`CrcMove.FPSCamera`、`m_Maid` がプレイヤー）で、プレイヤーの体の Renderer も `forceRenderingOff = true`。三人称へ切り替える手段は見つけていない。マスクの経路の確認は、カメラの前にレイヤー 6 の箱（`GameObject.CreatePrimitive`、コライダーは消す。マテリアルはプレイヤーの `mbody` か、メイドの `MyURP/MyURPShader` のもの）を一時的に置き、終わったら消す。既定の `Standard` マテリアルは URP が描かないので使わない
- キャラマスク（計画 5 Task 2）は `CharacterMaskPass`（`AfterRenderingSkybox`）でメインカメラのカリング結果から描く。マスク RT の上下は画面と一致する（`ReadPixels` の y=0 が画面の下）
- `maidHide`（計画 5 Task 7）は女性キャラの Renderer の `forceRenderingOff` で隠す。ゲームも同じ値を、その場に居ないメイドを隠すのに使う（スロット 0 では読み込み直後 41 個、少し後に 63 個）。キャラの Renderer の `renderingLayerMask` は読み込み時に 13（本体）・9（`RootRenderer`）が入っていて、0 にすると URP の描画から外れる
- 即時に描く `CommandBuffer`（頭部マスク・輪郭マスク）の `SetViewProjectionMatrices` には `camera.projectionMatrix` をそのまま渡す。Unity が GPU 向け（逆向きの Z）に変換するので、`GL.GetGPUProjectionMatrix` を通すと二重になって深度の比較が逆になる。描いた RT は `ReadPixels` で画面と同じ上下で読める
- 輪郭（`outlineColor`、計画 5 Task 8）: `MyURPOutlineShader` のパス名は `Outline`（`FindPass("Outline")` で 3）。`OutlineRenderObjectsFeature` は描画状態を上書きしない（`RenderStateBlock.mask = Nothing`）。カメラの深度を写した RT へ輪郭パスを描くと、本体の内側と手前の物の後ろの線が消え、縁の線だけが残る
- 光の筋（`lightShafts`、計画 5 Task 9）: 参照元の `lightshafts/depth` は深度でクリップしない（`ZClip` 相当が無い）。正射影で光源の後ろの面が手前に貼り付くので、ライト視点の深度は `LightShaftsDepthUrp` で描く。部屋は数個の大きな Renderer（`crc_House_6FAnother_001` など、床と天井を含む）でできていて、境界箱での間引きでは後ろの面を外せない

## アンビエントオクルージョンの中間 RT（計画外の修正、2026-11-30）

- `Hidden/Kino/Obscurance` の遮蔽を作るパス（0〜2）は、R に遮蔽量・GBA に法線を詰めて返す。実機で ARGB32 の RT に描いて読むと、壁は `(遮蔽, 197, 116, 21)`、床は `(遮蔽, 127, 254, 116)` だった
- 横ぼかし（パス 3）は、中心の法線を `_CameraDepthNormalsTexture` から、隣の画素の法線をこの GBA から読んで重みを決める。中間 RT が R8 だと GBA が失われ、隣の画素の重みがすべて 0 になる。実機では横ぼかしの出力が入力と 1 画素も違わなかった
- 縦ぼかし（パス 5）は中心も隣も GBA から読むので、R8 でも重みは付くが、面の境目を越えてぼかす
- 見え方: R8 では遮蔽のノイズ（画面の横方向に細かく変わる）が残り、壁や階段の蹴込みに細かい縦縞が出る。ARGB32 にすると縞の強さ（隣の画素との差の平均）が壁で 1.17 → 0.29、階段で 1.99 → 1.01 に下がり、面の境目も保たれた
- 参照元も同じ R8（`CharacterMask.preferredR8Format`）を使っている。参照元で同じ縞が出るかは確かめていない
- キャラマスクで消し込んだ後の RT は R しか読まれないので R8 のままでよい

## フィールドのモブ（計画外の修正、2026-11-30）

- モブは `NpcController` を持つ `MNpc_*`（男性）・`Npc_*`（女性）で、フィールドの背景プレハブの中（`mobman`・`mobwoman`・`mobroute`）に置かれる。レイヤーは BackGround (7) で、Charactor (6) ではない。`GameMain.CharacterManager.allCharaList` にも入らない
- ゲームは `CharacterOcclusionCutExcluder` を Maid と NpcController に付け、配下の全レンダラーの renderingLayerMask に 8（URP のレンダリングレイヤー名 "Occlusion Cut Exclude"）を立てる。ほかの bit は 1 = Default、2 = Inside Volume、4 = Outline
- BackGround レイヤーで bit 8 を持つのは、モブと、renderingLayerMask が全ビット (0xFFFFFFFF) の ParticleSystemRenderer だけだった。水族館の魚・釣りの魚影などの背景の SkinnedMeshRenderer は 1 なので、「SkinnedMeshRenderer ならキャラ」とはみなせない
- モブを画面に映すには、メインカメラの `CameraMain` と `FPSCamera` を一時的に止めてから transform を書く。スロット 0 では最寄りのモブが約 240 m 先にいる

## ゲームのキー入力（計画外の修正、2026-11-30）

- ゲームのキー操作は `CRC.InputManager` の static な `GetKey` / `GetKeyDown` / `GetKeyUp(VirtualKeyCode)` を通る。仮想キーと KeyCode の対応は `InputManager.KeyCodeTable`（P = `OpenStatusUI`、M = `OpenMapUI`、Q・R・T なども）。中身は `Input.GetKeyDown(KeyCode)` だけで修飾キーを見ないので、Alt+P でもステータス画面が開く
- フィールドでは `GameInputLayer.ProcessInput` が毎フレーム 7 種の仮想キーを問い合わせる。Harmony の prefix はインライン展開されずに効く（計測用の postfix で 196 フレームに 1372 回を確認）
- `InputManager.SuppressInputForCurrentFrame()` は、プラグインの Update が `InputManager.Update` より後に走ると効かない（実行順は決まっていない）。全入力を 1 フレーム捨てることにもなる
- 同じ仕組みを CRC3D3.FieldTweaks（Alt+M と地図）にも入れていて、2 つの prefix が同じメソッドに並ぶ。どちらも止めるときしか結果を書かないので干渉しない

## 時刻とフォグの色（計画外の追加、2026-11-30）

- 時刻は `GameMain.GameManager`（static）の `dayNightCycle`（`CRC.DayNightCycle`）から読む。重みは `blendWeightDay`・`blendWeightSunrise`・`blendWeightSunset`・`blendWeightNight`・`blendWeightMidnight`。タイトル画面でも `GameManager` と `dayNightCycle` は存在し、夜の重みが 1 になっていた
- 重みは切り替わりの途中で和が 1 にならない（17.5 時で朝夕 0.55・夜 0.45 のように 2 つが混ざる）。和で割って加重平均する
- ゲームのフォグ色は `RenderSettings.fogColor` に毎フレーム書かれる（昼 `(0.66, 0.99, 1.0)`、17.5 時 `(0.54, 0.27, 0.09)`、夜 `(0.02, 0.02, 0.07)`、アルファは 0.4 固定）。曇りの混ざり込みがここに入るかは確かめていない
- 実機で時刻を動かすときは `isSynchroWithGameTime = false`・`timeSpeed = 0` にしてから `nowTime` を書く。同期を外しただけでは速さに従って進む。戻すときに同期を戻すと、時刻はゲームの時計へ合わせ直される

## URP の SMAA・TAA（URP の機能を使った画質向上の計画 Unit 2、2026-12-04）

- カメラの `antialiasing = TemporalAntiAliasing` だけでは TAA は走らない。URP は色バッファに MSAA があると TAA を止める（CRC は MSAA 8x）。`camera.allowMSAA = false` にすると `MotionVectorRenderPass@401` が積まれ、色バッファの `antiAliasing` が 1 になり、TAA が走る
- TAA の設定は `UniversalAdditionalCameraData.taaSettings`（`ref TemporalAA.Settings`）。`baseBlendFactor` は setter の中で `1 - frameInfluence` として持つので、書いた値と読み直した値がずれうる。書いた値の所有は、読み直した値で比べる（`ValueOverride<T>`）
- **ゲームの影のパスが TAA のジッターを外す**。`DirectionalLightCustomShadowRendererFeature` の `CustomRenderPass`（`BeforeRenderingOpaques`、`DrawObjectsPass` の直前）が影を描いた後で `cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix)` を呼び、ジッターの無い行列に戻す。そのままでは TAA は MSAA を外すだけで輪郭を滑らかにしない。`TaaJitterRestorer` が Harmony の postfix でジッター付きの行列（`cameraData.GetProjectionMatrix()`）を設定し直す
- キャラのシェーダー `MyURP/MyURPShader` に `MotionVectors` パスが無い（`FindPass` が −1）。カメラの動きは `_MotionVectorTexture` に入るが、キャラ自身の動きは入らない。モブを横へ 0.02 m/フレーム動かしても残像は見えなかった。歩く・踊るキャラの手足は確かめていない
- URP は TAA が止まったフレームで蓄積 RT を手放し、次に確保したときに履歴を捨てる。OFF → ON・手法の切り替え・解像度の変更の後に前の絵は残らない
- URP の `MotionVectorRenderPass` は、走るたびに `camera.depthTextureMode |= Depth | MotionVectors` を書き、戻さない。TAA を一度でも使うと、OFF の後もカメラの `depthTextureMode` に `Depth, MotionVectors` が残る。URP もプラグインもこの値を読まない（URP の中で `depthTextureMode` に触るのはこの書き込みだけ）ので、描画には影響しない
- SMAA・TAA は `PostProcessPass@550` の中で走る。プラグインのポスト処理後の段（600）はその後に掛かる

## レンダースケール（URP の機能を使った画質向上の計画 Unit 3、2026-12-04）

- ゲームは URP アセットの `renderScale` を書かない（`ApplicationConfigManager` はオプション変更時に MSAA の段数だけを書く）。プラグインが `UniversalRenderPipeline.asset` の `renderScale`・`upscalingFilter` を書き、OFF で元へ戻す。アセットはメモリ上の値で、ファイルには残らない
- 1920×1080 で、色バッファと `_CameraDepthTexture` の大きさは 0.5 倍 960×540、0.7 倍 1343×755、0.9 倍 1727×971、1.5 倍 2880×1620、2.0 倍 3840×2160（端数は切り捨て）。解像度を 1280×720 に変えると 1.5 倍で 1920×1080 になり、戻すと 2880×1620 に戻る
- URP は 1.0 との差が 0.05 未満の倍率を 1.0 として扱う。等倍でも `upscalingFilter` が FSR なら拡大の処理を通すので、プラグインは倍率が 1.0 未満のときだけ拡大の方法を書く
- 1.5 倍で、環境遮蔽（CORTAO）・ブルーム・被写界深度・キャラ除外マスク（ディフュージョンの「キャラに適用しない」）・TAA のどれもずれない。描画ホストの一時 RT・深度法線・キャラマスク・水マスクは `cameraTargetDescriptor`（倍率を掛けた大きさ）で作るので、倍率に追従する
- ゲームの UI（時計・吹き出し・操作の案内）は倍率の影響を受けない
- スロット 1 のラウンジ（サンプルCRC）のフレーム時間は、1.0・1.5・2.0 倍のどれも 13.4〜15.0 ms で変わらない。ProfilerRecorder の `GPU Frame Time` は 1.0 倍 3.15 ms、1.5 倍 3.87 ms、2.0 倍 6.46 ms で、メインスレッドが 14 ms 前後かかっている。この場面ではフレーム時間を決めているのは CPU 側で、2.0 倍でも GPU に余裕がある（GPU の遅いマシンでは重くなる）

## TAA のシャープは使えない（2026-12-04）

- URP の `taaSettings.contrastAdaptiveSharpening` を 0 より大きくすると、URP は最終パス（FinalPost）を `_RCAS` で走らせる。このパスは入力をリニアとみなし、シャープの後で sRGB へ変換する。CRC はガンマ色空間なので、すでにガンマの色へもう一度変換が掛かり、画面全体が白っぽくなる（実機: 0.39 でキャラも背景も明るく色が薄くなり、0 で元に戻った）
- プラグインは TAA の間この値を常に 0 にする。シャープは「シャープネス」（`casSharpen`）を使う。ポスト処理後の段なので TAA の後に掛かる
- 同じ最終パスは、レンダースケールの FSR（1.0 未満）でも走る。こちらは URP が前段でリニアへ直してから処理するので、色は変わらない（実機: TAA + 0.7 倍 + FSR で、シャープ 0 の等倍と同じ色だった）

## 間接光（画面空間 GI）（間接光の計画、2026-12-04〜05）

計画は `docs/superpowers/plans/2026-12-04-screen-space-gi.md`、実機確認の数字は `docs/progress.md` の「間接光 Unit 3 の実機確認」「間接光 Unit 4 の実機確認」にある。ここには、次に同じ所を触る人が知っておくべき事実だけを書く。

### シェーダーと描画の落とし穴

- **色バッファへの書き戻しは暗くなる**。カメラの色（`RGB111110Float`）へ書くと、値は 0 の方向へ丸められる。試作で、ガンマからリニア（2.2 乗）へ直して戻す（1/2.2 乗）だけで、画面全体が 2〜5% 暗くなった。色を計算し直して書くエフェクトは、何も足さない画素でも暗くする。GI は合成の最後に `max(出力, 入力)` を取る。これで強度 0 の画面が OFF と画素単位で一致する（Unit 3 の 3-d、Unit 4 でも同じ）
- **`Graphics.Blit` が source を結び付けるには、シェーダーの `Properties` に `_MainTex` が要る**。無いと Blit は入力を結び付けず、シェーダーは既定の灰色を読む（試作で起きた）
- **射影の向き**: `GL.GetGPUProjectionMatrix(camera.projectionMatrix, false)` の `(m00, m11, m02, m12)` で uv と距離からビュー空間の位置を戻すと、uv の y が上で、ビュー空間の y と同じ向きになる（即時の `Graphics.Blit` の中）。即時に描く `CommandBuffer` の `SetViewProjectionMatrices` に渡すときは `GL.GetGPUProjectionMatrix` を通さない（「計画 5 の調査」の節）ので、取り違えない
- 時間方向の蓄積は使わない。キャラのシェーダー `MyURP/MyURPShader` に `MotionVectors` パスが無く（「URP の SMAA・TAA」の節）、キャラが動くと尾を引く。ノイズの種は画素の座標だけで決め、フレームで変えない（変えるとちらつく）

### アルベドが無い

CRC はフォワード描画で、キャラのシェーダーに GBuffer のパスも無い。面の素の色（アルベド）のバッファが無いので、GI は照明の掛かった後の画面の色を、送り側の色にも受け側の色にも使う。そのための近似が 2 つある。

- **受け側の色味**（「合成」の既定）: `出力 = 入力 + 間接光 * min(受け側の色 / max(輝度, 0.001), 2)`。単純な加算と明るさの変化はほぼ同じで、照り返しを受け側の色相へ寄せる
  - 採らなかった式: 受け側の色をそのまま掛ける → 日陰でほぼ効かない
- **暗い面を抑える**: `間接光 *= lerp(1, saturate(max(r, g, b) / 0.2), 強さ)`（r・g・b はリニアの受け側の色）。明るい壁の照り返しで黒いソファが灰色に浮くのを抑える
  - 効果: Unit 3 の 3-c で、ソファの OFF との差が、強さ 0 で +4.97、1 で +0.33（255 段階）
  - 採らなかった式: 輝度で弱める → 彩度の高い面を削りすぎる
  - 採らなかった式: 広くぼかした色で弱める → 明るい背景の手前の暗い物（髪・ソファの縁）を弱めない
  - 代償: 本当に照り返しを受ける暗い面も弱まる。Unit 3 の 3-c で、奥の壁と床の角が +11.65 → +4.93、キャラの顔が +4.04 → +1.65（強さ 0 → 1）
  - 基準の 0.2 は明るさの絶対値なので、場面全体が暗いと一律に効きが落ちる。Unit 3 の 3-l で、夜の遊園地の日陰の床が +2.32 → +1.39（強さ 0 → 1、4 割ほど減る）。昼は +2.71 → +2.49

### ゲームの照明のベイクの状態（2026-12-05、スロット 3 のラウンジ、シーン `SceneWorld` で実測）

- `LightmapSettings.lightmaps` は 0 枚、`LightmapSettings.lightProbes` は null。`MeshRenderer` 15,280 個のうち、ライトマップの添字を持つものは 0 個
- Bakery の部品がある: `BakeryVolume` 739 個（焼いた `Texture3D` を持つ。例: 解像度 4×3×4、`encoding=Half4`）、`BakeryVolumeTrigger` 739 個、`CharacterBakeryVolumeReceiver` 198 個、`BakeryPointLight` 2,621 個、`BakerySkyLight` 77 個
- 背景の陰影がどこに焼かれているか（頂点色・テクスチャ・ボリューム）は未確認。GI はこれらを読まず、画面の色だけを使う

### 実機確認で気になったこと（直していない）

- **不透明の段を積むだけで一部の画素が変わる**。他のエフェクトを全部 OFF にし、GI を使わずに描画ホストの不透明の段だけを積む（`LegacyEffectHost.debugForceOpaqueInput`）と、ガラスのテーブルの縁など 1,154 画素（最大 14/255）が全 OFF の画面と違う。描画ホストの元からの性質で、GI の差ではない。GI 単体の画素の比べは、全 OFF ではなく強度 0 を基準にする
- **GI ON で止めた画面の、右端寄りの数画素が揺れる**。`timeScale` 0・カメラを止めた状態でも、右端のごく一部（1920×1080 で x 1823〜1884、y 532〜595）の 4〜12 画素（最大 3/255）がフレームによって違う。同じシェーダーどうしの 2 枚でも起きる。原因は未特定
- **GI の「キャラに適用しない」は、環境遮蔽のマスクも遮蔽物込みにする**。キャラマスクの要求は OR されるので、GI のトグルを ON にすると、環境遮蔽の「キャラに適用しない」のマスクも遮蔽物込みになる。プラグインのブルームが OFF の場面で、キャラを隠している家具の 2,875 画素に環境遮蔽が乗るようになった（画面全体で 3,214 画素、最大 12/255）。サンプルCRC はブルームが前から遮蔽物込みを頼むので、差は 495 画素（最大 4/255）
- GI の「キャラに適用しない」が遮蔽物込みのマスクを使うのは、遮蔽物なしのマスクだと、家具の後ろにいるキャラの形で手前の家具の間接光まで消えるため（Unit 4 の 4-b で 3,400 画素、最大 4/255）
- ゲーム自身のブルーム（レンダラー機能 `BloomEffect`、`URPBloomEffect`）は GI の後で画面をにじませ、キャラマスクの境目をまたいで数階調の差を作る。GI の段を画素単位で比べるときは、このレンダラー機能を一時的に `SetActive(false)` にする
- 深度から復元した法線（「法線の作り方」の既定）では、平らな壁と天井に薄い斑（差 1/255 程度）が出る。復元した法線の三角形の段による
- 再起動とロードをまたぐと、GI を描かない GI OFF でも `GPU Frame Time` が動いた（レンダースケール 1.0 で −0.99 ms）。GI の増分は、同じ起動の中の GI OFF と比べる

### 実機確認のやり方

- 確認用のスイッチが `GlobalIlluminationEffect` に `internal static` で 2 つある（XML にも UI にも出さない）。`debugUniformSender` は送り側の色を一様な 1 にする。`debugShowIndirect` は合成の代わりに、強度と暗い面の式を掛ける前の間接光をそのまま出す。他のエフェクトを全部 OFF にして撮ると、画面の値 ÷ 255 が間接光の値になる。8 bit で丸めずに読むときは、合成の `OnRenderImage` の後ろに Harmony の postfix を当て、出力先を `ARGBFloat` の RT へ写して読む
- 鏡は `timeScale` 0 では映らない（`m_IsShowingMirror` が false）。鏡が映った画面の確認は `timeScale` 1 で行う
- ラウンジの木の台は、床・壁と同じ 1 つの Renderer（`crc_House_1FCorridor_001`、10 材質）に入っていて、`forceRenderingOff` で消せない。消すときは木の台の材質（添字 4）だけを URP が描かない `Standard` の材質へ一時的に差し替える
- ラウンジには空が映らない。空の画素を作るときは、カメラの `farClipPlane` を一時的に縮める（12 m で背景になった）


## スタイリッシュフォグの段（計画外の修正、2026-12-05）

- 参照元の `StylisticFogEffect.OnRenderImage` には `[ImageEffectOpaque]` が無く、移植でもポスト処理後の段（半透明の後）に入っていた。深度に入らないプレイヤーの透けた影（`MyURPPlayerSilhouette`、描画順 3990）の画素に奥の物の距離でフォグが掛かり、影の手前にフォグがあるように見えた。展望台（スロット 3 の外）で赤いフォグ（到達 60 m）を掛けると、奥にビル・海がある所の影が赤で塗りつぶされた。空の所は「空にも掛ける」が OFF なので影が残った
- `[ImageEffectOpaque]` を付けて不透明直後の段へ移した（`GlobalFog` と同じ）。ラウンジ（スロット 3）で赤いフォグ（到達 20 m）を掛け、影がフォグの上に描かれることを確かめた。半透明物そのもの（影・ガラスの机）にはフォグが掛からず、フォグの色には後から URP のカラーグレーディングが掛かる
- テストプロジェクトはエフェクト本体のファイルを取り込んでいないので、`StylisticFogEffect` の段を単体テストでは確かめられない（属性から段への振り分けは `LegacyEffectInvokerTests` が確かめている）

## 色バッファの形式と階調の段差（階調の段差を抑える計画、2026-12-05）

計画は `docs/superpowers/plans/2026-12-05-banding-dither.md`、実機の数字は `docs/progress.md` の「階調 Unit 1」〜「階調 Unit 5 の実機確認」にある。

- CRC の色空間は Gamma。URP アセットは `supportsHDR` が true で、`hdrColorBufferPrecision` は `_32Bits`。カメラの色バッファは R11G11B10（`RGB111110Float`）になる。ゲームはこの 2 つの値を書かない
- シェーダーの出した値がそのまま画面の 8bit の値になる（Gamma のため）。ディザの振幅は 1/255 で決めればよい
- 空はシェーダー `Skybox/MyURP/MyURPSkyboxCustom` が `_TopColor`→`_EquatorColor` を計算で塗る。テクスチャの圧縮は関係しない
- 段差の原因は 3 つある
  1. R11G11B10 の丸め
     - 青の仮数は 5bit で、0.25〜0.5 では 1/128（8bit で 2 段）刻み
     - 空を描いた時点で丸められるので、後ろのディザでは戻らない
     - 書き込みは切り捨て向き。64bit にすると、どの画素も明るくなる。平均の差（64bit − 32bit）はエフェクトなしで R +0.8・G +2.4・B +4.9、サンプルCRC で R +2.2・G +6.6・B +12.0
  2. 画面への 8bit の書き出し
     - 64bit でも最後に 1/255 刻みになる。ポスト処理後の段の最後のディザ（`DitherEffect`）で散らしていたが、2026-12-05 にユーザーの判断で機能ごと外した
  3. 8bit の中間の RT
     - ゲームのブルーム（レンダラー機能 `URPBloomEffect`「BloomEffect」）は、合成の前に色バッファを既定の形式（ARGB32）の一時 RT へ写し、それを読んで色バッファへ書き戻す
     - そのため 64bit にしても、ポスト処理後の段の入力の G は 1/255 刻みの階段になる。このレンダラー機能を止めると 0.125 刻みのなだらかな値になる
     - **`GameBloomPrecisionPatch` が直す**。`URPBloomEffect` の入れ子の `CustomRenderPass.Draw` にある `CommandBuffer.GetTemporaryRT(int, int, int)`（既定の形式・Point・深度なしで確保する 3 引数の版）は 1 か所だけで、それがこの写し。Harmony の transpiler でこの呼び出しを自前の静的メソッドへ差し替え、prefix で読んだ `cameraTargetDescriptor.graphicsFormat` が `R16G16B16A16_SFloat` のときだけ同じ形式で確保する。32bit のときは元の 3 引数の呼び出しのまま
     - 写しの RT は `Shader.GetGlobalTexture("_ColorBuffer")` で読める（フレームの後も同じ一時 RT が返る）。パッチなしは `R8G8B8A8_UNorm`、パッチありの 64bit は `R16G16B16A16_SFloat`
     - ゲームの更新で、型・メソッドが消えたときや 3 引数の `GetTemporaryRT` が 1 か所でなくなったときは、警告を出してパッチを当てない（縞が残る元の動き）。起動ログに「ゲームのブルーム: 色バッファの写しの確保 1 か所を差し替えました」が出ていれば当たっている
     - プラグインのブルーム（`BloomEffect`）の LDR の作業バッファも同じ原因で縞を足していた。入力が ARGBHalf のときは `ARGB64`（`R16G16B16A16_UNorm`）で確保する（`BloomEffect.LdrWorkFormat`）。UNorm なので 8bit と同じく [0, 1] に切り詰められ、Screen 合成の前提は変わらない。ARGBHalf は 1 を超える値が残って Screen 合成の式が破綻するので使わない。32bit の入力（R11G11B10）と ARGB64 が使えない環境では既定の形式（8bit）のまま
- 64bit（ARGBHalf）の色バッファにはアルファがある。不透明の後の段の入力のアルファは 0.42〜1.71 になる（R11G11B10 では常に 1）。不透明の後の段のエフェクトのシェーダーは入力のアルファを素通しするだけで、RGB に使わない
- ブルームの HDR の Auto は、参照元では入力の形式（ARGBHalf なら HDR）で決めていた。64bit にすると加算合成に切り替わり、空の青が頭打ちになった（空の矩形の B が全行同じ値）。CRC 版の Auto は常に LDR（合成は `screenBlendMode` のとおり）にした
- ゲームの UI（uGUI）は最後の Blit の後に描かれるので、ポスト処理のエフェクトは掛からない
- レンダースケールが 1.0 でないとき、ポスト処理後の段は描画の解像度の RT に掛かり、その後 URP の最後のパス（FSR なら EASU・RCAS）で画面の解像度へ広げる
  - 最後のパスの後でディザを掛けられるのは、URP のカメラの `dithering` だけ
  - 採らなかった: URP の `dithering` で代える案。0.75 倍 FSR で、`DitherEffect` より段が目立った
