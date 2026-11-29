# CRC3D3.PostEffects.Plugin 設計書（COM3D2 版からの全移植）

- 作成日: 2026-11-29
- 参照元: `W:\COM3D2_5\work\COM3D2.PostEffects.Plugin`（コミット `9edfbe3`、以下「参照元」）
- 作成先: `D:\CRC 3D 3\work\CRC3D3.PostEffects.Plugin`（新規 git リポジトリ）

## 1. 目的

CRC 3D 3 のメインカメラへ、参照元と同じポストエフェクト一式（40 種以上）を掛け、
IMGUI のウィンドウから操作・保存できるようにする。ユーザーの指示は「すべて移植」。

## 2. ゴール・非ゴール

### ゴール

- 参照元の全エフェクトが CRC 上で動き、参照元と同じ項目を GUI で調整できる
- 設定の自動保存、プリセットの保存・読込、同梱サンプルプリセットが使える
- 参照元（COM3D2 版）のプリセット XML をそのまま読める（同じ項目名・同じ値の意味）
- SceneCapture のプリセット取り込み（ファイルを読むだけの機能）が使える
- CRC 独自の内蔵エフェクト（ブルーム・セピア・モノクロ・ノイズ・ぼかし・色相彩度）を操作できる
- エフェクトを OFF にすると、プラグインが触る前の状態へ戻る

### 非ゴール（今回は入れない。接続口だけ残す）

- タイムライン連携（`TimelineBridge` / `TimelineLayerGateDrawer` / `ScenePresetProvider`）。相手の EditorWindow が CRC に無い
- EditorWindow へのタブ統合、SceneEditor との UI 倍率共有・一時停止連携
- SceneCapture との併用対策（`SceneCaptureCompat`）。CRC に SceneCapture は無い
- ギアメニュー（CRC に相当する仕組みがあるか計画時に確認し、無ければホットキーのみ）
- VR 対応
- COM3D2 側の参照元を変更すること

### アンチゴール

- エフェクトを全部 OFF にしてもゲームの絵や負荷が変わってしまうこと
- ゲーム本体の URP アセット（レンダラーの機能一覧など）を恒久的に書き換えること

## 3. 実機で確認した前提（2026-11-29、SceneWorld）

| 項目 | 値 |
|---|---|
| Unity | 2022.3.62f2、Direct3D11 |
| 描画パイプライン | URP（`UniversalRenderPipelineAsset`、`UniversalRenderer`） |
| 色空間 / HDR / MSAA | ガンマ / 有効 / 8x |
| 深度テクスチャ / 不透明テクスチャ | どちらも無効 |
| カメラ | 有効なのは `CameraMain` 1 台（Base、スタック無し、URP のポスト処理 ON） |
| カメラ色バッファ | `B10G11R11_UFloatPack32`（アルファ無し） |
| レイヤー | `Charactor`=6、`BackGround`=7、`Face`=10 |
| 内蔵レンダラー機能 | `URPBloomEffect`×2、`URPSepiaEffect`、`URPMonochromeEffect`、`URPNoiseEffect`、`URPKawaseBlurEffect`、`URPHueSaturationEffect`、`OutlineRenderObjectsFeature`×2 ほか |
| 旧 Standard Assets の C# クラス | 無い（`UnityStandardAssets.ImageEffects` は 0 件） |
| 参照元のシェーダーバンドル 6 本（90 シェーダー） | すべて読込でき `isSupported == true` |

### 実証済みのこと（スパイク）

`RenderPipelineManager.beginCameraRendering` で `ScriptableRenderPass` を
`scriptableRenderer.EnqueuePass` し、パス内で次の順に処理すると、参照元 `imageeffects`
バンドルのセピアが画面に正しく掛かり、UI には掛からなかった。

1. `cmd.Blit(カメラ色, 一時RT A)` → `context.ExecuteCommandBuffer` → `context.Submit()`
2. 即時の `Graphics.Blit(A, B, material)`（＝既存エフェクトの `OnRenderImage` 相当）
3. `cmd.Blit(B, カメラ色)`

確認したのは `RenderPassEvent.AfterRenderingPostProcessing` の 1 エフェクトだけ。
複数エフェクトの連結、深度を使うエフェクト、キャラマスクは未実証。

## 4. 検討した作り方

| 案 | 内容 | 判断 |
|---|---|---|
| A | URP のパスの中で既存の `OnRenderImage(src, dst)` を順に呼ぶ互換層を作り、エフェクト本体・設定・GUI・シェーダーバンドルを流用する | **採用**（ユーザー決定） |
| B | 全エフェクトを URP 流儀（CommandBuffer のみ）で書き直す | 不採用。約 1.6 万行の書き直しとシェーダー再作成、全エフェクトの絵合わせが要る |
| C | URP 標準の Volume エフェクトで代替 | 不採用。移植にならず、見た目もプリセットも互換が無い |

## 5. 構成

### 5.1 プロジェクト

- 既存の `CRC3D3.FirstPerson` に合わせる: BepInEx 5 プラグイン、`netstandard2.1`、SDK 形式 csproj、
  `GameDir`（`GAME_DIR` 環境変数）で参照解決、`-p:Deploy=true` のときだけ `BepInEx\plugins\CRC3D3.PostEffects.Plugin\` へ配備
- 名前空間・アセンブリ名は `CRC3D3.PostEffects.Plugin`
- データの置き場所（参照元の `Sybaris\UnityInjector\Config\PostEffects\` に相当）:
  - 同梱物（シェーダーバンドル・サンプルプリセット・画像フォルダ・License）: `BepInEx\plugins\CRC3D3.PostEffects.Plugin\PostEffects\`
  - 設定ファイル `PostEffects.xml`: `BepInEx\config\`
- シェーダーバンドルは参照元のビルド済み 6 本をそのまま同梱する。シェーダーの変更が必要になったものだけ
  `UnityProject`（参照元から複製）で作り直す
- ビルド・配備は csproj に寄せる。参照元の `.bat` / `.ps1`（deploy・release・bump-version）は、
  GitHub Releases へ公開するものを除き、必要になった時点で移す

### 5.2 そのまま流用する部分（名前空間と参照先の置換だけ）

- `Effects/*Effect.cs`（描画本体）、`Effects/*Controller.cs`（設定の適用と GUI）、`EffectSettings`、
  `PostEffectsPreset`、`Manager/ConfigManager`・`PresetManager`・`SceneCaptureImporter`、`MainWindow`、
  `EffectShaders`、`TextureFileCache`、`PluginResources`
- 設定・プリセットの XML 形式（項目名を変えない）

### 5.3 新しく作る部分

#### (1) 描画ホスト（互換層の中心）

- プラグイン有効中、`beginCameraRendering` でメインカメラのレンダラーへパスを積む。
  有効なエフェクトが 1 つも無いフレームは積まない（アンチゴール対策）
- パスは、カメラの GameObject 上にある「有効なエフェクトコンポーネント」を
  **コンポーネントの並び順**で集め、一時 RT をピンポンさせながら各 `OnRenderImage(src, dst)` を呼ぶ。
  これで参照元の `PostEffectManager.ComponentOrder`（適用順の指定）がそのまま効く
- `OnRenderImage` は Unity が呼ばなくなるので、ホストが呼ぶための共通の入口を用意する
  （エフェクトの基底クラスか共通インターフェース。`[ImageEffectOpaque]` 相当の「不透明の直後に掛ける」指定も持たせる）
- 掛ける位置は 2 段: 不透明描画の後（参照元で `[ImageEffectOpaque]` のもの、フォグ・AO など）と、
  URP のポスト処理の後（その他すべて）
- 一時 RT はカメラ色と同じ形式・MSAA 無し。参照元エフェクトが `source.format` や `RenderTexture.GetTemporary`
  に頼る箇所はそのまま動かす
- 参照元の `OnPreCull` / `OnPreRender`（8〜10 箇所。マスク要求やパラメーター準備）も Unity が呼ばないため、
  ホストがパスを積む時点で呼ぶ

- 対象カメラは参照元と同じくメインカメラ 1 台だけ【設計者の判断】。シーンを問わず動かし、シーン遷移でカメラが
  差し替わったら組み直す（参照元の `_preparedCamera` と同じ扱い）。サムネイル用・鏡用などの別カメラには掛けない

#### (2) 深度・法線の供給

- 深度を使うエフェクトが有効な間だけ、カメラの `requiresDepthTexture` を立てる（無効化時に元へ戻す）。
  参照元が `camera.depthTextureMode |= ...` と書いている箇所を、この仕組みへ置き換える
- `_CameraDepthNormalsTexture`（参照元で 2 箇所。輪郭抽出など）は URP に無い。
  URP の法線テクスチャから互換の形へ変換するか、当該シェーダーを作り直すかは、計画時に対象エフェクトを見て決める

#### (3) Hub 系 3 エフェクト（パラフィン・距離フォグ・リムライト）

- 参照元は `PostEffectHub` が `CameraEvent` ごとの `CommandBuffer` をカメラへ付ける。URP では
  `Camera.AddCommandBuffer` が効かないので、同じ `CommandBuffer` を対応する `RenderPassEvent` のパスから実行する形へ直す
- モデル（`*EffectModel`）・設定（`*EffectSettings`）・シェーダー（`PostEffect.shader`）は流用する

#### (4) キャラマスク・頭部マスク・キャラ別ブルーム・輪郭の色にじみ

- 参照元はサブカメラの `RenderWithShader`（置換シェーダー）でマスクを描く。URP では置換シェーダー描画が無いので、
  レイヤー（`Charactor` と `Face`）で絞った描画を、マスク用マテリアルで上書きして RT へ描くパスへ直す
- 髪・顔の塗り分け（頭部マスク）は、CRC のキャラ構造（`Maid` / `TBody` の構成、スロット名）を実機で確認して合わせる
- 「輪郭の色にじみ」は COM3D2 の `CM3D2/Toony_Lighted` 系の輪郭パスが前提。CRC の輪郭は
  `OutlineRenderObjectsFeature` で描かれているので、それを対象に取り直す。同じ見た目にならない場合は、その旨を README に書く
- 自前のサブカメラを使うエフェクトがほかに 2 つある: `FilmicBokehEffect`（深度カメラ）と `LightShaftsEffect`
  （シャドウマップ用カメラ）。URP ではサブカメラの置換シェーダー描画が使えないので、前者は (2) の深度テクスチャへ、
  後者はマスクと同じ「上書きマテリアルで RT へ描くパス」へ直す
- `MaidHide`（キャラを一時的に隠す）は CRC のキャラ API（`CharacterManager.allCharaList`、`maid.boMAN`）へ合わせる

#### (5) 旧 Standard Assets のエフェクトクラス

- COM3D2 ではゲーム本体が持っていたクラス（`Bloom`、`DepthOfField` 系、`AntialiasingAsPostEffect`、`BlurFx`、
  `ContrastEnhance`、`Crease`、`Fisheye`、`MotionBlur`、`NoiseAndGrain`、`SunShafts`、`TiltShiftHdr`、
  `PostEffectsBase` など）を、プラグイン内へソースで持つ。シェーダーは既に `imageeffects` バンドルにある
- 出典とライセンスを計画時に確認し、`THIRD-PARTY-NOTICES` に記載する。再配布できないものがあれば、
  同じパラメーターを受ける実装を自前で書く
- GitHub で公開する（ユーザー決定、2026-11-29）。COM3D2.5 の逆コンパイル結果は使わず、Unity 配布の原本を出典にする。
  再配布できると確認できないクラスは自前で実装する
- 必要なクラスの正確な一覧は、コントローラーが参照している型から計画時に洗い出す

#### (6) ゲーム内蔵エフェクトの操作

- 参照元の `GameEffectController`（ゲーム標準エフェクトの上書き・強制無効化）を、CRC のレンダラー機能
  （`URPBloomEffect` など 6 種）と Volume の `Bloom` に向け直す
- 触るのは実行時のインスタンスだけにし、取得時の値を覚えて OFF 時に戻す。ゲームが毎フレーム書き戻す項目があるかは実機で確認する
- 操作の範囲は参照元と同じ「強制無効化のトグル」だけにする（パラメーターの上書きはしない）【設計者の判断】
  - 既存の `bloom.gameEffectDisabled` は、`URPBloomEffect`×2 と Volume の `Bloom` をまとめて止める
  - 既存の `vignetting.gameEffectDisabled` は CRC に相手が無い。XML の項目は互換のため残し、何もしない。GUI には出さない
  - セピア・モノクロ・ノイズ・ぼかし・色相彩度の無効化トグルは XML へ新しい項目として足す。既定は「触らない」。
    その項目を持たないプリセット（COM3D2 版のもの）を読んだときも「触らない」

#### (7) MTEUtils の取り込み

- 参照元は GUI・ウィンドウ・設定保存・キーバインド・ログを `MTEUtils`（サブモジュール、約 2 万行）に頼っている
- CRC 向けには、使っている部分（`GUIView` と部品、ウィンドウ基盤、`KeyBind`、色ピッカー、ログ、XML 保存の補助）だけを
  プラグイン内へ複製して CRC に合わせる。COM3D2 のゲーム API に触る部分（メイド選択、ボーン、ギアメニュー、
  各種 `*Client` 連携）は持ち込まない
- 連携クライアント（`EditorStateClient`、`AutoEditModeClient`、`HistoryClient`、`DockingClient` など）の呼び出しは、
  何もしない差し替え口 1 箇所にまとめる。将来 CRC 版の相手ができたら、そこだけ差し替える

### 5.4 ゲーム API の読み替え

| 参照元 | CRC |
|---|---|
| `GameMain.Instance.MainCamera` | CRC のメインカメラ取得（`CameraMain` コンポーネントのあるカメラ。計画時に実機で API を確定） |
| UnityInjector の `PluginBase` | BepInEx の `BaseUnityPlugin` |
| `Sybaris\UnityInjector\Config` | 5.1 の置き場所 |
| `GameMain.Instance.CharacterMgr` 系 | `GameMain.CharacterManager.allCharaList`（static） |
| シーン判定（`GameMain.Instance.GetNowSceneName` 等） | `SceneManager` |

CRC は起動中に BepInEx の管理 GameObject を破棄する（`HideManagerGameObject = true` 設定済み）。
プラグインの常駐オブジェクトはこの前提で作る。

## 6. 進め方（段階）

全部を一度に載せず、動く状態を保ちながら広げる。各段階の終わりに実機で確認する。

1. **土台**: プロジェクト、MTEUtils の取り込み、ウィンドウが開く、設定が保存される
2. **描画ホスト**: 単純なエフェクト数個（セピア・グレースケール・ビネット等）を連結して掛け、適用順と ON/OFF の復元を確認
3. **残りの単純なエフェクト**（深度もマスクも使わないもの）と旧 Standard Assets クラス
4. **深度・法線を使うエフェクト**（被写界深度・フォグ・AO・輪郭抽出など）
5. **Hub 系 3 エフェクト**
6. **キャラマスク系**（キャラ除外、頭部マスク、キャラ別ブルーム、輪郭の色にじみ、MaidHide）
7. **ゲーム内蔵エフェクトの操作**
8. **プリセット・SceneCapture 取り込み・サンプルプリセットの見た目確認、README**

## 7. 確認方法

- 各段階で `crc3d3-devbridge` を使い、エフェクトごとに ON/OFF のスクリーンショットを撮って確認する
- 参照元と同じプリセットを COM3D2.5 と CRC の両方で掛け、明らかな破綻（真っ黒・上下反転・色化け・UI への漏れ）が無いことを見る。
  シーンもパイプラインも違うので、画素単位の一致は求めない
- ゲームに触らないロジック（設定・プリセットの読み書き、SceneCapture 取り込みの変換）は単体テストを付ける
- 全エフェクト OFF のとき、パスが積まれていないこと・カメラ設定が元の値であることを確認する

### 完了条件【設計者の判断】

- 指示は「すべて移植」なので、URP に無い仕組みへ頼るエフェクトも、動く形へ作り直すのを基本とする
- 作り直しても CRC の描画の作りのせいで再現できないと分かったものだけ、GUI で選べない状態にして README に理由を書く。
  その判断は実装者が勝手に下さず、該当エフェクトと理由を `docs/progress.md` の「ユーザーの判断待ち」に書いてユーザーが決める。
  決まるまでそのエフェクトは飛ばし、他の作業を続ける
- 負荷の上限は決めない。エフェクトが OFF のときに負荷が増えないことだけを必須とする

## 8. 分かっているリスク

- **パス内の `context.Submit()`**: 1 エフェクトでは動いたが、URP が想定する使い方ではない。
  不透明直後の位置や、深度を使う場合、カメラ色バッファが途中で入れ替わる場合に破綻する可能性がある。
  段階 2 で最初に確かめ、駄目な位置があれば、その位置のエフェクトだけ CommandBuffer 方式へ書き直す
- **ガンマ色空間 + HDR バッファ（アルファ無し）**: アルファをマスクや合成に使うエフェクトは別 RT が要る
- **MSAA 8x**: 深度テクスチャの解決や、不透明直後に色を読む位置で追加コストが出る
- **旧 Standard Assets のライセンス**: 再配布できない場合、(5) の該当クラスは自前実装になり工数が増える
- **輪郭の色にじみ・頭部マスク**: CRC のキャラ描画に依存し、同じ結果にならない可能性がある

## 9. 実装者に任せること

- ファイル・クラスの細かい分け方、互換層の入口の具体的な形（基底クラスか、インターフェースか）
- MTEUtils から複製するファイルの最終的な範囲
- 各エフェクトを 2 段のどちらに掛けるかの個別判断（参照元の属性と見た目に従う）
- 一時 RT の確保・解放の詳細
