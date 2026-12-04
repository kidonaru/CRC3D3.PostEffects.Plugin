# 進捗の台帳

作業の前に読み、作業の後に更新する。会話の記憶は当てにせず、ここに書いてあることを事実として扱う。
ここと実際（git log、ファイルの有無、ビルド結果）が食い違っていたら、実際を確かめてここを直してから進む。

## 現在地

- 進行中の計画: 間接光（画面空間 GI）（`docs/superpowers/plans/2026-12-04-screen-space-gi.md`）。Unit 1〜5 完了（Unit 5 の `docs-review` は依頼元が通す）。URP の機能を使った画質向上（`docs/superpowers/plans/2026-12-03-urp-native-quality.md`）は Unit 1〜4 完了で、判断待ちの項目が残る
- 次にやること: 間接光の Unit 5 の `docs-review`（依頼元）。リリース（バージョン上げ・変更履歴・公開）はユーザーの指示を待つ。ドキュメントサイト（`CRC3D3.Docs`）の間接光の説明はコミット済みで push していないので、リリースに合わせて push する。URP の画質向上の判断待ちの項目もユーザーに決めてもらう
- テスト件数: 293
- 最後に実機確認が通った時点: 2026-12-05 スタイリッシュフォグの段の修正（スロット 3 のラウンジ）

## 計画の状態

| 計画 | 計画ファイル | 計画レビュー | 実装 |
|---|---|---|---|
| 1 土台と描画ホスト | `docs/superpowers/plans/2026-11-29-plan1-foundation-and-render-host.md` | 済 | 完了 |
| 2 単純なエフェクトと旧 Standard Assets | `docs/superpowers/plans/2026-11-29-plan2-simple-effects.md` | 済 | 完了 |
| 3 深度・法線系 | `docs/superpowers/plans/2026-11-29-plan3-depth-effects.md` | 済 | 完了 |
| 4 Hub 系 3 種 | `docs/superpowers/plans/2026-11-29-plan4-hub-effects.md` | 済 | 完了 |
| 5 キャラマスク系 | `docs/superpowers/plans/2026-11-29-plan5-character-mask.md` | 済 | 完了（メイドでの確認と、光の筋が出ない配置の件は判断待ち） |
| 6 内蔵エフェクト・取り込み・仕上げ | `docs/superpowers/plans/2026-11-29-plan6-game-effects-and-finish.md` | 済 | 完了（Alt+P・GUI と Config の自動保存の手での確認、フォトモードとの併用、サンプルの見比べは判断待ち） |
| URP の機能を使った画質向上 | `docs/superpowers/plans/2026-12-03-urp-native-quality.md` | 済 | 完了（判断待ちの項目が残る） |
| 間接光（画面空間 GI） | `docs/superpowers/plans/2026-12-04-screen-space-gi.md` | 済 | 完了（Unit 5 の `docs-review` は依頼元が通す。リリースは指示待ち。試作は捨て前提でスクラッチにあり、リポジトリには無い） |

## 進行中の計画の Task

完了した Task は「完了」とコミットのハッシュを書く。途中で止めた Task は、どの Step まで終えたかを書く。

### 間接光（画面空間 GI）

| Unit | 状態 | コミット | メモ |
|---|---|---|---|
| 1 設定・パラメーター計算・プリセット | 完了 | ba4136f | `GlobalIlluminationSetting`・`GlobalIlluminationEffect.Quality` / `CompositeMode`・`GlobalIlluminationParameters`（`SampleCountOf`・`Sanitize*`・`GatherSize`）。ビルド警告 0、テスト 293 件（+33） |
| 2 シェーダーとバンドル | 完了 | Unit 2 のコミット | `ScreenSpaceGiUrp.shader` と `crcposteffects`。シェーダーのキャッシュを消して作り直し、`build.log` に GI の警告・エラーなし（d3d11 のみ）。下の「Unit 2 で作ったシェーダーの契約」を参照。実機には未投入 |
| 3 エフェクト・コントローラー・登録・UI | 完了 | Unit 3 のコミット | `GlobalIlluminationEffect`・`GlobalIlluminationController`、`PostEffectManager` に登録。ビルド警告 0、テスト 293 件。下の「間接光 Unit 3 の実機確認」を参照 |
| 4 キャラに適用しない | 完了 | Unit 4 のコミット | `OnPreCull` で遮蔽物込みのマスクを頼み、合成でマスクの立つ画素の間接光を 0 にする。UI に「キャラに適用しない」。ビルド警告 0、テスト 293 件。下の「間接光 Unit 4 の実機確認」を参照 |
| 5 文書 | 完了 | 文書のコミット | ユーザーが 2026-12-05 に既定値と未確認の扱いを決めた（「裁定」）。README の「COM3D2 版に無い画質の設定」に「間接光 (GI)」の節、`THIRD-PARTY-NOTICES.md` の `crcposteffects` の行に論文の出典、移植メモに「間接光（画面空間 GI）」の節を足した。ドキュメントサイトは `CRC3D3.Docs` の 9f1c594（push していない）。`docs-review` は依頼元が通す |

#### Unit 2 で作ったシェーダーの契約（Unit 3 で使う）

シェーダー名 `Hidden/CRC3D3/ScreenSpaceGi`、バンドル内のアセット名 `screenspacegiurp`。各パスは `Graphics.Blit(source, dest, material, pass)` で呼ぶ。サンプラーはシェーダーの中で固定（色の RT はトリリニア、他はポイント、どちらもクランプ）なので、RT のフィルタ設定に依らない。

| パス | 名前 | `_MainTex`（Blit の source） | ほかに読むもの | 出力先 |
|---|---|---|---|---|
| 0 | Prefilter | カメラの入力（ガンマ） | なし | 色の RT: 全解像度・`ARGBHalf`・ミップ 6 段。Blit の後にミップを作る（`GenerateMips` か `autoGenerateMips`）。シェーダーは LOD 5 までしか読まない |
| 1 | NormalDepth | 使わない | グローバルの `_CameraDepthNormalsTexture`・`_CameraDepthTexture` | 法線と距離の RT: 収集の解像度・`ARGBFloat`。xyz = カメラ側を向くビュー空間の法線、w = 距離（ビュー空間の −Z、m。空は 10000） |
| 2 | Gather | 使わない | `_GiNormalDepthTex`（パス 1 の RT）・`_GiColorTex`（パス 0 の RT） | 収集の RT A: 収集の解像度・`ARGBHalf`。rgb = 間接光（0〜1、リニア）、a = 距離 |
| 3 | BlurHorizontal | 収集の RT A | `_GiNormalDepthTex` | 収集の RT B（A と同じ形） |
| 4 | BlurVertical | 収集の RT B | `_GiNormalDepthTex` | 収集の RT A |
| 5 | Composite | カメラの入力（ガンマ） | `_GiResultTex`（ぼかした収集の RT）・`_GiCharacterMaskTex`（Unit 4。キャラマスク、R が 1 の画素の間接光を 0 にする。使わないときは黒）・グローバルの `_CameraDepthTexture` | カメラの出力 |

| プロパティ | 型 | 意味・単位 | 渡す値 |
|---|---|---|---|
| `_ProjParams` | Vector | 射影の定数 | `GL.GetGPUProjectionMatrix(camera.projectionMatrix, false)` の `(m00, m11, m02, m12)` |
| `_Radius` | Float | 照り返しを拾う距離（m） | `SanitizeRadius(radius)` |
| `_SliceCount` | Float | スライスの本数 | `SampleCountOf(quality).slices` |
| `_StepCount` | Float | 1 本の片側の歩数 | `SampleCountOf(quality).steps` |
| `_Intensity` | Float | 強度 | `SanitizeIntensity(intensity)` |
| `_DarkSuppression` | Float | 暗い面を抑える強さ（0〜1） | `SanitizeDarkSuppression(darkSuppression)` |
| `_ReceiverTint` | Float | 1 で受け側の色味、0 で加算 | `compositeMode == ReceiverTint ? 1 : 0` |
| `_DebugUniformSender` | Float | 1 で送り側の色を一様な 1 にする（パス 0） | `debugUniformSender ? 1 : 0` |
| `_DebugShowIndirect` | Float | 1 で合成の代わりに、強度と暗い面の式を掛ける前の間接光を出す（空は 0。パス 5） | `debugShowIndirect ? 1 : 0` |

- `_GiNormalDepthTex`・`_GiResultTex` の `_TexelSize` から収集の 1 画素を求める。`_GiNormalDepthTex` と収集の RT は同じ大きさ（`GatherSize`）にする
- 距離は `_CameraDepthTexture` を `LinearEyeDepth`（`_ZBufferParams`）で戻す。`DepthNormalsFromDepth` が `Linear01Depth` で同じ定数を使っているのに合わせた
- 固定の値（厚み 0.5 m、画面上の最大半径 uv 0.4、ぼかしの半径 4、色味の上限 2、暗い面の基準 0.2、ガンマ 2.2、空 10000 と判定 5000）はシェーダーの名前付き定数で、C# から渡さない

#### 間接光 Unit 3 の実機確認（2026-12-05、DLL 77e53fea…、バンドル `crcposteffects` 84bd1012…、スロット 3 のラウンジ、1920×1080、ウィンドウ）

スロット 3 は `SaveData\` で更新日時が最も新しい（2026-12-02 08:29）。視点はロード直後のカメラ: 位置 (56.976, 1.673, −37.153)、回転 (0, 0, 0)、FOV 35（初めは 40 と書いていた。40 は再起動とロードの前に読んだ値で、ロード直後の FOV はこの確認の中では読んでいない。Unit 4 と code-review の反映で、同じ視点のロード直後に 35 を読んだ）。`CameraMain`・`FPSCamera` を止め、`Time.timeScale = 0`、プリセット「サンプルCRC」（GT トーンマップ・ブルーム・スタイリッシュフォグ・環境遮蔽 CORTAO が ON、アンチエイリアス OFF）、プラグインのウィンドウは閉じる。画面は `ScreenCapture.CaptureScreenshot` の PNG。同じ条件の OFF を 2 回撮ると画素単位で一致した。画像はスクラッチ（`C:\Users\kidon\AppData\Local\Temp\claude\8d63b0ec0a35520b\7122c434-0387-4a2c-adb5-8a66dda40319\scratchpad\gi-verify\`）に置いた。

矩形（x, y, 幅, 高さ。左上原点の px）: 黒いソファの正面 `sofa` (320, 860, 160, 120)、開けた床の中央 `floor` (780, 920, 160, 120)、奥の壁と床の角 `corner` (1100, 600, 160, 30)、ソファの足元の床 `sofafoot` (1200, 770, 200, 8)（奥のソファの手前）、木の台 `wood` (200, 665, 200, 40)、天井 `ceiling` (160, 100, 200, 60)（左の窓の上）、キャラの顔 `face` (684, 596, 20, 22)（座っている男性）。3-e の受け側は木の台の後ろの壁の腰 `wallbehind` (200, 630, 200, 20)。差は 3 チャンネルの平均（/255）。間接光の値は、合成の `OnRenderImage` の後ろに Harmony の postfix を当てて出力先を `ARGBFloat` の RT へ写して読んだ（スクリーンショットの値 ÷ 255 と一致: 角 0.0527 と 0.0543）。確認の後で postfix は外した。

- 3-a 合格。既定値（半解像度・Medium）で、深度から復元: 角 +4.93、木の台 +7.73、開けた床 +0.00。URP の法線: 角 +5.03、木の台 +9.17、開けた床 +0.00。差の画像で照り返しは天井と壁の角・木の台の上面とその前の床・奥のソファの手前の床に乗り、家具の輪郭に沿う。反転・ずれなし（`3a-off.png`・`3a-on.png`・`3a-off-urp.png`・`3a-on-urp.png`、並べた画像 `3a-sheet.png`）。深度から復元の法線では、平らな壁と天井に薄い斑（差 1/255 程度。復元した法線の三角形の段による）が出る
- 3-b 合格。`debugUniformSender`・`debugShowIndirect`、他のエフェクトは全部 OFF。全解像度・Medium: 開けた床 0.0135、角 0.0543、ソファの足元の床 0.0888、画面の最大 0.383、1 超え・負・NaN 0 画素。Low: 開けた床 0.0119（角 0.0374）、High: 0.0135（角 0.0544、最大 0.277）。ラウンジには空が映らないので、カメラの `farClipPlane` を 12 m にして背景の画素を作った: 背景 1,321,141 画素がすべて 0（戻した）。画像 `3b-uniform-medium-full.png`・`3b-uniform-high-full.png`・`3b-sky-farclip12.png`
- 3-c 合格。OFF との差（暗い面を抑える 1 / 0）: ソファ +0.33 / +4.97、天井 +8.22 / +8.22、角 +4.93 / +11.65、顔 +1.65 / +4.04（`3c-sheet.png`）
- 3-d 合格。強度 0 と OFF の差の最大 0（`3d-intensity0.png` と `3c-off.png`）
- 3-e 合格。`debugShowIndirect`（送り側は実際の色）で、木の台の後ろの壁 (0.0139, 0.0122, 0.0106)、木の台の前の床 (0.0316, 0.0305, 0.0280)。どちらも R > G > B。木の台はラウンジの床・壁と 1 つの Renderer（`crc_House_1FCorridor_001`、10 材質）に入っていて `forceRenderingOff` で消せないので、木の台の材質（添字 4 の `crc_House_1FCorridor_008`。添字ごとにエラーシェーダーへ差し替えて画素の色で見分けた）を URP が描かない `Standard` の材質へ一時的に差し替えて消した（`3e-scene-wood-hidden.png`。座っている男性の腰掛けも同じ材質で消える）。壁は (0.0114, 0.0112, 0.0103) に下がり、R − B は 0.0033 → 0.0011 に縮んだ。床は変わらない（0.0316 → 0.0316。木の台の前面が小さいため）。材質は元へ戻した。合成の切り替え: 木の台で受け側の色味 (105.98, 73.09, 42.61)、加算 (101.91, 74.48, 50.42)（`3e-sheet.png`）。白飛び（3 チャンネルとも 254 以上）の画素は OFF 10,626・色味 10,683・加算 10,683（照明の画素）、黒つぶれは 3 枚とも 493 で、増えていない
- 3-f 合格。品質 3 通り × 半解像度 ON / OFF の 6 通り（`3f-*.png`）で、BepInEx のログにも Player.log にも例外・エラーなし。半解像度の段: Medium の全解像度と半解像度の間接光の差が 0.02 を超える画素は 5,091 で、その帯の太さ（縦横の連続の短い方）は 99.1% が 2 px 以下（3 px を超えるのは 7 画素）。奥のソファの上端 58 列と左のソファ 18 列で、間接光の段の位置のずれは 0〜1 px
- 3-g 合格。全項目を既定と違う値（有効・High・全解像度・強度 2.25・半径 7.5・加算・暗い面 0.4・キャラに適用しない true）にして保存し、既定値に戻してから読み直すと全項目が残った。XML に `<globalIllumination>` の 8 要素が書かれる。確認用のプリセットは消した
- 3-h 合格。1280×720（`3h-720-*.png`）、レンダースケール 0.5（`3h-rs05-*`）・1.5（`3h-rs15-*`）で、ON − OFF の差の画像を 320×180 に縮めて 3-a の差と比べた相関は 0.994・0.993・0.997、ずらして最も合う位置は 3 つとも (0, 0)。差の平均は 1.51・1.50・1.50（3-a は 1.50）。1920×1080 へ戻した画面は 3-a の ON と 4 画素（最大 4/255）だけ違った。例外なし
- 3-i 合格。不透明の段の並びは `GlobalIlluminationEffect → ObscuranceEffect`。GI ON のままで環境遮蔽 OFF → ON にすると、ソファの足元の床 −5.45、角 −1.42 で暗いまま。カメラと時間を止めた別のフレームの 2 枚は画素単位で一致。`timeScale` 1 でカメラを 0.03 m/フレーム横へ動かした 5 枚（`3i-motion-sheet.png`。行は手法 ポストエフェクト・SMAA・TAA）に粒のちらつき・キャラの輪郭の明るい縁は見えない。動いているキャラは座っている男性の待機の動き（歩くキャラは居ない）。カメラを止めた連続 5 フレームの隣同士の差（キャラの範囲を除く）は、ポストエフェクト ON 0.0004〜0.0038 / OFF 0.0004〜0.0011、SMAA ON 0.0008〜0.0018 / OFF 0.0004〜0.0013、TAA ON 0.195〜0.327 / OFF 0.239〜0.388（TAA はジッターの分）
- 3-j 合格（ARGBHalf・ARGBFloat 非対応の経路は未確認。起こせないため）
  - 他のエフェクトを全部 OFF にした状態で、GI ON のときパスの並び（`ScriptableRenderer.Execute` の前に `m_ActiveRenderPassQueue` を読んだ）に `LegacyEffectPass@401` が積まれ、OFF に戻すと 21 個のゲームのパスだけ（ON の前と同じ）。OFF に戻した画面は最初の OFF と画素単位で一致
  - GI の ON / OFF を 4 フレームおきに 20 回くり返した: `RenderTexture` は前 383、1 回目の後 389（一時 RT のプール）、20 回目の後 389、しばらく後 383
  - `EffectShaders` のキャッシュを null にしてコンポーネントの `shader` を null にすると、警告が 1 回出て（「間接光 (GI) のシェーダーが無いか…」）、サンプルCRC の上では OFF と画素単位で一致、例外なし。キャッシュを戻すと GI が戻った（角 +4.93）。他のエフェクトを全部 OFF にした上では OFF と 1,154 画素（最大 14/255、ガラスのテーブルの縁など）違ったが、GI を使わずに描画ホストの不透明の段だけを積んだ画面（`debugForceOpaqueInput`）も同じだけ違うので、描画ホストの元からの性質で GI の差ではない
  - カメラの `orthographic` を true にすると、警告が 1 回だけ出て（「平行投影のカメラでは間接光 (GI) を…」）、ON と OFF の差は 1 画素（4/255）。戻すと GI が戻った
  - スロット 3 をロードし直した後も、カメラは同じインスタンス（計画 1 の裁定のとおり差し替わらない）で、GI は不透明の段に入り、角 +4.92・木の台 +7.72 で効いた。`FPSCamera` はロードで作り直された
- 3-k 合格。スロット 3 のエレベーターの鏡（`crc_Elevator_Mirror_001`、カメラ (47.9, 1.55, −40.6)、回転 (5, 110, 0)）。鏡は `timeScale` 0 では映さない（`m_IsShowingMirror` false）ので、`timeScale` 1 で鏡が映っている（`m_DebugLastReflectFrame` が毎フレーム進む）状態で撮った。GI のコンポーネントはメインカメラの描画で毎フレーム呼ばれ、ON − OFF は平均 +0.44、壁の角 +0.10、例外なし（`3k-mirror-sheet.png`）
- 3-l 記録（合否なし）。遊園地の回転木馬（カメラ (146, 2.2, −158) から回転木馬の中心 (120.5, 0.5, −170) を見る）。`dayNightCycle` の同期を外して 12 時と 22 時にした（後で同期を戻した）。ON − OFF（既定値）/ 暗い面を抑える 0: 昼 屋根の下の日陰の床 +2.49 / +2.71、日なたの地面 +0.37 / +0.58、屋根の裏 +0.77 / +0.78。夜 日陰の床 +1.39 / +2.32、地面 +0.07 / +0.25、屋根の裏 +0.36 / +0.48。夜は暗い面の式で照り返しが 4 割ほど減る（`3l-day-sheet.png`・`3l-night-sheet.png`）
- UI: 「フォグ・遮蔽」でフォグ・スタイリッシュフォグ・環境遮蔽・間接光 (GI)・距離フォグの順に出る。品質「Medium (4×8)」・半解像度で計算・強度・半径・合成「受け側の色味」・暗い面を抑える（`3-ui-fog-category.png`）。合成入力が届かないので、操作は eval で設定を書いて代えた

性能（`GPU Frame Time`、60 フレーム捨てた後の 400 フレーム平均、ms、`targetFrameRate` −1、ウィンドウを閉じ、カメラを止め、`timeScale` 1）。基準は配備前の DLL（ゲームの時刻 21:59）、変更後は再起動とロードの後（21:0x）で、同じ視点:

| 条件 | 1.0 の 5 回 | 中央値・幅 | 基準との差 | 変更後 OFF との差 | 線 |
|---|---|---|---|---|---|
| 基準（配備前） | 3.497・3.589・3.690・4.056・3.992 | 3.690・0.559 | | | |
| GI OFF | 2.740・2.697・2.661・2.670・3.012 | 2.697・0.351 | −0.993 | | 幅 0.559 |
| 半解像度・Medium | 3.309・3.262・3.000・2.904・2.897 | 3.000・0.412 | −0.690 | +0.303 | +1.2 |
| 全解像度・Medium | 4.338・4.277・4.329・4.260・4.276 | 4.277・0.078 | +0.587 | +1.580 | +3.0 |

| 条件 | 1.5 の 5 回 | 中央値・幅 | 基準との差 | 変更後 OFF との差 | 線 |
|---|---|---|---|---|---|
| 基準（配備前） | 4.068・4.080・4.064・4.032・4.053 | 4.064・0.048 | | | |
| GI OFF | 3.623・3.661・3.608・3.628・3.607 | 3.623・0.054 | −0.441 | | 幅 0.048 |
| 半解像度・Medium | 4.921・4.919・4.926・4.895・4.928 | 4.921・0.033 | +0.857 | +1.298 | +2.7 |
| 全解像度・Medium | 8.132・8.114・8.139・8.127・8.176 | 8.132・0.062 | +4.068 | +4.509 | +6.8 |

GI ON の 4 条件は、どちらの比べ方でも線の内側。GI OFF は基準の幅を速い側へ超えた（1.0 で −0.99、1.5 で −0.44）。GI OFF のフレームはコンポーネントが無効でパスも積まれない（3-j で並びが全 OFF と同じ）ので、変更の差ではなく、再起動とロードで変わった場面の差（ゲームの時刻など）と推測する（内訳は確かめていない。URP の画質向上 Unit 1〜3 でも再起動の前後で同じ向きの差が出た）

#### 間接光 Unit 4 の実機確認（2026-12-05、DLL bcbcfe23…、バンドル `crcposteffects` 887fafa3…、スロット 3 のラウンジ、1920×1080、ウィンドウ）

条件は Unit 3 と同じ（ロード直後のカメラ (56.975, 1.673, −37.153)・回転 (0, 0, 0)、`CameraMain`・`FPSCamera` を止め、`Time.timeScale = 0`、プリセット「サンプルCRC」、アンチエイリアス OFF、ウィンドウは閉じる）。ロード直後の FOV は 35（Unit 3 の節は初め「FOV 40」と書いていたが、40 は再起動とロードの前に読んだ値だった。同じ視点・同じゲームの時刻 21:59 で、3-a の代表点の差が Unit 3 と一致した）。画像は Unit 3 と同じスクラッチの `gi-verify\` に置いた。キャラマスクは `PostEffectsCharMask` を `ReadPixels` で PNG に書き出して比べた（`4a-mask.png` など。上下は画面と同じ向き）。

マスクの中身: `CharacterMaskPass` は R8 の RT に、キャラ（`Charactor`・`Face` レイヤーと `renderingLayerMask` の bit 8 のモブ）を白 1、それ以外を黒 0 で描く。遮蔽物込みのときは、先にキャラ以外の不透明物を深度だけ（`ColorMask 0`）描くので、隠れたキャラの画素は 0 のまま。合成は R を読み、間接光に `1 − R` を掛ける。

視点: 4-a はキャラが大きく映る視点（カメラ (57.4, 1.2, −27.9) から座っている男性のモブ (55.2, 0.75, −26.25) を見る）、4-b・4-d はソファの背の側から同じ男性を見る視点（カメラ (54.1, 1.05, −32.0)。男性の腰から下がソファの背に隠れる）。

ゲーム自身のブルーム（URP のレンダラー機能 `URPBloomEffect`「BloomEffect」。Volume の Bloom とは別）が GI の後で画面をにじませるので、既定の画面ではマスクの境目をまたいで数階調の差が出る。GI の段そのものの一致は、そのレンダラー機能を一時的に止めて（`SetActive(false)`、後で戻した）確かめた。

- 4-a 合格。代表点（OFF / ON / ON + キャラに適用しない、/255）: 顔 221.067 / 221.122 / 221.094、服（シャツ）203.229 / 203.717 / 203.229、脚（ズボン）91.788 / 92.189 / 91.788、足元の床 56.443 / 56.449 / 56.449。顔の +0.027 はゲームのブルームのにじみで、ゲームのブルームを止めると 3 点とも OFF と同じ値（顔 218.659 / 218.725 / 218.659）、床は ON と同じ値。画素単位: GI だけを ON（他のエフェクトは全部 OFF。比べる基準は強度 0。Unit 3 の 3-j のとおり全 OFF の画面は描画ホストの有無で 1 万画素ほど違うため）・ゲームのブルーム停止で、マスクの中 176,283 画素がすべて強度 0 と一致、マスクの外はすべて ON と一致。サンプルCRC・ゲームのブルーム停止では、マスクの中は OFF と全画素一致、外は 1,220 画素（最大 5/255）が ON と違う（プラグインのブルームがキャラの光を輪郭の外へ広げる分）。既定の画面（ゲームのブルームあり）では、マスクの中で OFF と違うのが 2,156 画素（最大 8）、外で ON と違うのが 4,569 画素（最大 6）。違う画素は髪の後ろの明るい壁の近くと、キャラの周りの等高線状の帯に集まる（`4a-gionly-diffmap.png`。赤がマスクの中、緑が外）。画像 `4a-off.png`・`4a-on.png`・`4a-toggle-on.png`、一覧 `4-sheet.png`（上段が 3 枚、下段が差の 40 倍）
- 4-b 合格。ソファの背が男性の腰から下を隠す視点で、マスクは遮蔽物込み 17,288 画素・遮蔽物なし 39,682 画素（`CharacterMaskPass.Execute` に Harmony の prefix を当てて `includeOccluders` を false にして書き出した。確認の後で外した）。差の 22,394 画素が「キャラを隠している家具」。サンプルCRC で、その画素のトグル ON と OFF の差は 1 画素（最大 1/255）。GI だけ・ゲームのブルーム停止では 0 画素。遮蔽物なしのマスクで GI を消すと、その家具の 3,400 画素（最大 4/255）が強度 0 と同じ値になり、計画の言う「手前の家具の間接光まで消える」が起きる（`4b-sheet.png`）
- 4-c 合格。サンプルCRC の 4 つ（GT トーンマップ・ブルーム・スタイリッシュフォグ・環境遮蔽）を OFF にし、GI だけを ON にした。`CharacterMaskPass.lastExecutedFrame` は、トグル OFF の 20 フレームの間 49709 のまま、トグル ON で毎フレーム進み（49738・49748）、OFF に戻すと 49749 で止まった。パスの並び（`ScriptableRenderer.Execute` の prefix で `m_ActiveRenderPassQueue` を読んだ）も、トグル OFF は `LegacyEffectPass@401` だけ、ON は `CharacterMaskPass@400` が加わる
- 4-d 合格（環境遮蔽の見た目は変わる。下の数字）。環境遮蔽の「キャラに適用しない」ON のまま、GI のトグルを OFF / ON にして、環境遮蔽を OFF と ON で撮った。見えているキャラの画素（遮蔽物込みのマスク 17,288 画素）で環境遮蔽の ON と OFF が違うのは、ブルーム OFF でトグル OFF 388 画素・ON 403 画素、ブルーム ON でトグル OFF 424・ON 443 画素（どれも最大 16/255）。どれも輪郭から 1〜2 px の画素が約半分で、残りはゲームのブルームのにじみと推測する。GI のトグルで増えていないので、環境遮蔽がキャラに乗らないまま
  - 見た目の変化: プラグインのブルームを OFF にした場面では、GI のトグル OFF のとき環境遮蔽のマスクは遮蔽物なし（39,682 画素）、ON で遮蔽物込み（17,288 画素）になる（要求が OR される）。そのため、キャラを隠している家具の 22,394 画素のうち 2,875 画素に環境遮蔽が乗るようになり（その範囲の平均 −0.004 → −0.104/255）、画面全体で環境遮蔽の効きが違う画素は 3,214（最大 12/255）。ブルーム ON（サンプルCRC）では、ブルームが前から遮蔽物込みを頼むので、トグルで違う画素は 495（最大 4/255。家具の範囲では 5 画素）。直していない（`4d-sheet.png`。下段は環境遮蔽の効きの 20 倍）
- UI: 「間接光 (GI)」の末尾に「キャラに適用しない」が出る（`4-ui.png`）。合成入力が届かないので、操作は eval で設定を書いて代えた

Unit 3 の確認のうち合成に関わるものを、トグル OFF でやり直した（Unit 3 と同じ視点・矩形）。

- 3-a 合格。ON − OFF（既定値、深度から復元の法線）: 角 +4.92、木の台 +7.74、開けた床 +0.00、ソファ +0.33、天井 +8.22、顔 +1.65。Unit 3 の値（角 +4.93、木の台 +7.73）と同じ。URP の法線では撮り直していない（マスクは収集より後の合成でだけ使い、法線の作り方に関わらないため）
- 3-d 合格。強度 0 と OFF の差の最大 0（`r-int0.png` と `r-off.png`）
- 3-j 合格。他のエフェクトを全部 OFF にした状態で、GI OFF のパスの並びはゲームの 21 個だけ、GI ON で `LegacyEffectPass@401`、トグル ON で `CharacterMaskPass@400` も加わり、GI OFF に戻すとゲームの 21 個だけ（設定の `excludeCharacters` が true のままでも同じ）。OFF に戻した画面は最初の OFF と画素単位で一致（`3j-alloff-*.png`）
- 参考: 同じ視点でトグル ON にすると、顔の矩形だけが OFF の値（109.70。OFF は 109.69）へ戻り、他の 6 矩形は ON と同じ（`r-exon.png`）

性能（`GPU Frame Time`、60 フレーム捨てた後の 400 フレーム平均、ms、`targetFrameRate` −1、ウィンドウを閉じ、カメラを止め、`timeScale` 1、ロード直後の視点）。基準は配備前の DLL（77e53fea…。Unit 3 の DLL）で、配備の前に同じ視点で測った。変更後は再起動とロードの後。GI は既定値（半解像度・Medium）。「他にマスクを頼むエフェクトあり」はサンプルCRC（環境遮蔽のキャラ除外とブルームがマスクを頼む）、「なし」は GI だけ ON:

| 条件 | 1.0 の 5 回 | 中央値・幅 | 1.5 の 5 回 | 中央値・幅 |
|---|---|---|---|---|
| 基準 GI OFF | 3.918・2.814・2.941・2.834・2.840 | 2.840・1.104 | 3.586・3.605・3.596・3.579・3.578 | 3.586・0.027 |
| 基準 GI ON | 3.398・3.127・3.170・2.978・3.044 | 3.127・0.420 | 4.814・4.856・4.813・4.804・4.783 | 4.813・0.073 |
| 変更後 GI OFF | 3.029・2.664・2.724・2.766・2.919 | 2.766・0.365 | 3.621・3.679・3.663・3.668・3.694 | 3.668・0.073 |
| 変更後 トグル OFF（あり） | 2.882・2.900・2.877・2.842・2.901 | 2.882・0.059 | 4.891・5.102・4.897・4.910・4.895 | 4.897・0.211 |
| 変更後 トグル ON（あり） | 2.975・2.965・2.864・3.015・2.849 | 2.965・0.166 | 4.903・4.850・4.902・4.891・4.952 | 4.902・0.102 |
| 変更後 トグル OFF（なし） | 2.437・2.462・2.526・2.562・2.469 | 2.469・0.125 | 3.726・3.736・3.692・3.700・3.672 | 3.700・0.064 |
| 変更後 トグル ON（なし） | 2.489・2.502・2.710・2.611・2.530 | 2.530・0.221 | 3.866・3.850・3.845・3.802・3.800 | 3.845・0.066 |

- トグル OFF の合否: 合格（1.5 は場面の差を差し引いた判定）。基準 GI ON との差は 1.0 で −0.245（幅 0.420 の内）、1.5 で +0.084（幅 0.073 を 0.011 超える）。ただし GI を描かない GI OFF も再起動の前後で 1.5 は +0.082 動いていて、同じ回の GI OFF との差は基準 +1.227・変更後 +1.229 で、差は 0.002。Unit 3 の節の値（半解像度・Medium の中央値 3.000・4.921）と比べると 1.0 で −0.118、1.5 で −0.024 で、どちらも Unit 3 の基準の幅（0.559・0.048）の内
- トグル ON の増分（記録のみ。トグル OFF との中央値の差）: マスクを頼む他のエフェクトあり 1.0 で +0.083・1.5 で +0.005（マスクの描画は前から走っている。増えるのは合成のマスクの読み取りと、要求の OR で遮蔽物込みになる分だけ）、なし 1.0 で +0.061・1.5 で +0.145（マスクの描画が増える）。1.0 の値は幅（0.1〜0.2）と同じ程度で、揺れと見分けられない

#### 間接光 code-review の可読性 5 件の反映（2026-12-05、DLL af0f2bbc…、バンドル `crcposteffects` f3714434…）

- 合格。シェーダーの名前と形だけを変えた。スロット 3 のラウンジ・ロード直後の視点・`timeScale` 0・サンプルCRC で、同じ起動の中で GI のコンポーネントの `shader` を旧バンドル（887fafa3…）と新バンドルのものに交互に差し替えて撮った。既定値・全解像度 High 加算 暗い面 0・既定値 + キャラに適用しないの 3 枚とも差の最大 0、違う画素 0（`gi-verify\cr-before-*.png`・`cr-after-*.png`）
- 再起動をまたいだ比べは、キャラの姿勢と時計の表示が変わるので一致しない（GI OFF どうしで 13,642 画素）。また GI ON で止めた画面は、旧・新どちらのシェーダーでも、右端のごく一部（x 1823〜1884、y 532〜595）の 4〜12 画素（最大 3/255）がフレームによって揺れる。High とキャラに適用しないは 4 回撮った組のうち 3 回が差 0 で、残りの 1 回は揺れの画素だけが違った（同じシェーダーどうしの 2 枚でも同じ画素が違う）

### URP の機能を使った画質向上

| Unit | 状態 | コミット | メモ |
|---|---|---|---|
| 1 法線を URP の法線から作る | 完了 | dd1b410 | 下の「Unit 1 の実機確認」を参照 |
| 2 SMAA / TAA | 完了 | f1e5164・fdd603b・daaf5e2・97532cc（記録はこのコミット） | 下の「Unit 2 の実機確認」を参照。Unit 3 が使う形は「Unit 2 で作ったゲームの値を戻す仕組み」 |
| 3 レンダースケール | 完了 | fb11142（記録は Unit 4 の文書のコミット） | 下の「Unit 3 の実機確認」を参照 |
| 4 文書と最終確認 | 完了 | 文書のコミット | README・移植メモ・この台帳を更新した。ビルド警告 0、テスト 257 件成功。全エフェクト OFF でカメラと URP アセットの値が起動直後と一致（下の「Unit 4 の最終確認」）。code-review は依頼元が通す |

計画 6 の Task 表（Task 1〜6）は計画 6 の計画書と git log（d3d8115〜c29b55b の台帳）に残っているので、ここは今の計画の Unit 表に置き換えた。

### Unit 1 の実機確認（2026-12-04、DLL fde16267…、バンドル `crcposteffects` 230bd4c2…、1920×1080）

スクリーンショット・法線の画像はスクラッチ（`C:\Users\kidon\AppData\Local\Temp\claude\s\540457450126\scratchpad\unit1\`）と devbridge の保存先（`C:\Users\kidon\.claude\plugins\data\crc3d3-devbridge-crc3d3-devbridge\screenshots\`）に置いた。法線の比べ方: `LegacyEffectPass.debugProbe` で後段のパスの中から `_CameraDepthNormalsTexture` を `ARGB32` のまま、`_CameraNormalsTexture` を `ARGBFloat` の RT へ Blit して読み、`DecodeViewNormalStereo` 相当で戻した。`Urp` と `Depth` は続く別のフレームで撮った（カメラは止めてある）。

- 1-a 一部不合格（斜めに見上げた向きの天井 3 点が差 0.05 を超えた。回転の誤りではなく URP の法線そのものの傾き。他の 33 点は合格）。スロット 1 のラウンジで、床・壁・天井の平らな面を各 3 点。正面（回転 0）: 床・壁・天井の 9 点とも差 0〜0.042。90 度回した向き: 床・横の壁・正面の壁・天井の 12 点とも差 0。斜めに見下ろす向き（ピッチ 12°、ヨー 115°）: 床・2 つの壁の 9 点とも差 0（床は (−0.008, 0.980, 0.201) で、ピッチ 12° の回転と合う）。斜めに見上げる向き（ピッチ −15°、ヨー 115°）: 壁 3 点は差 0、天井 3 点は差 0.148〜0.187。天井の `_CameraNormalsTexture` をワールド空間のまま読むと (0, −0.953〜−0.992, 0.118〜0.299) で、URP の法線そのものが傾いている（壁際の天井のメッシュの頂点法線が均されている。回転の誤りなら壁と床も崩れる）。向きが逆の点は無い
- 1-a2 合格。`Urp` と `Depth` の内積が負の画素は、輪郭（2 px 以内に深度の 2% を超える段か背景がある画素）を除いて、正面 0.769%・90 度 0.046%・見下ろし 0.030%・見上げ 0.007%・モブの前 0.074%。輪郭を含めると 1.24%（正面。植物の葉が多い）
- 1-b 合格。モブの体（`1b-mob-urp.png` / `1b-mob-depth.png`）と椅子の背（`1b-chair-urp.png` / `1b-chair-depth.png`）。`Depth` は三角形の面の段が見え、`Urp` は滑らか
- 1-c 合格。CORTAO（強さ 4・キャラ除外を一時的に外した）・Kino・輪郭検出（`TriangleDepthNormals`、輪郭のみ）・折り目（強さ 3）・リムライト（モブの前）を 1 つずつ ON にして、真っ黒・上下反転・プラグイン由来の例外なし。CORTAO はモブの腕と袖の三角形の暗い面（capture-1796310523264 が `Depth`、capture-1796310519511 が `Urp`）と、椅子の背の縦の段（capture-1796310528149 が `Depth`、capture-1796310532286 が `Urp`）が `Urp` で消えた。輪郭検出は椅子の背の内側の破線が `Urp` で消えた（capture-1796310567918 が `Depth`、capture-1796310563451 が `Urp`）。一方、斜めに見上げた天井では `Urp` の CORTAO が壁際に薄いむらを作る（強さ 4 で capture-1796310867590 が `Urp`、capture-1796310872847 が `Depth`。既定の強さ 1 では capture-1796310878215 で弱く見える）。判断待ちに書いた
- 1-d 合格。スロット 0 の部屋（窓の外に空と街）: (i) 深度に物があるのに法線の長さ 0.5 以下 0 / 1,787,790 画素、(ii) 背景なのに 0.5 超 0 / 285,810。窓の外へカメラを出した屋外（空・海・建物・高架）: (i) 0 / 593,061、(ii) 0 / 1,480,539。(i) の画素が無いので、復元に落ちる経路は、パスの中で `_CameraNormalsTexture` を黒に差し替えたフレームで確かめた（物の 593,061 画素のうち `Depth` と違うのは 127 画素で、動く物の分。`Urp` とは 125,972 画素違う）。パスの並びは `DepthNormalOnlyPass@150` → `CopyDepthPass@201` → `DrawObjectsPass@250` で、深度は法線と同じプリパス由来。画像は `1d-slot0-room-cameranormals.png`・`1d-slot0-outdoor-cameranormals.png`。確認の後でスロット 1 をロードし直した
- 設定タブ: 「UI 倍率 %」の下に「法線の作り方」のコンボ（URP の法線 / 深度から復元）が出る。合成入力が届かないので、コンボで選ぶ操作は確かめていない（切り替えは eval で `config.normalSource` を書いて確かめた）
- 1-e 合格。`effectsEnabled = false` で `lastEnqueuedFrame` と深度法線の `lastSuppliedFrame` が 34682 で止まり（680 フレーム後に確認）、カメラは `depthTextureMode` None・`requiresDepthTexture` false
- 性能: 差なし（同じ場面の `Urp` と `Depth` の交互測定で −0.04 ms）。基準（変更前の DLL、親の作業でロード済みのスロット 1、20:56 の画面、ウィンドウを閉じて）は 16.949・16.690・17.000 ms（中央値 16.949、幅 0.31）、同じ画面で全エフェクト OFF は 16.926（1 回）。変更後は再起動とロードで画面の時刻と向きが変わったので、ロード直後のカメラ位置に止め、`Urp`・`Depth`・`Urp`・`Depth`・`Urp`・`Depth`・全 OFF の順で測った: `Urp` 15.706・15.972・15.492（中央値 15.706、幅 0.48）、`Depth` 15.768・15.747・15.710（中央値 15.747）、全 OFF 15.016。計画の式（変更後の中央値 − 基準の中央値）は −1.24 ms だが、全 OFF も 16.9 → 15.0 と同じだけ下がっているので場面の差で、変更の差ではない。深度法線のパス単体は 1920×1080 で 1 回 0.018〜0.024 ms（`Urp` と `Depth` で差なし。50 回流して 1 画素の読み戻しで待った計測）。フレーム時間を決めているのはゲーム自身の描画（全 OFF で 15.0 ms）で、内訳は確かめていない。`ScriptableRenderPassInput.Normal` を頼む前（変更前の DLL）と後でパスの並びは同じ 26 個で、プリパスは増えていない

### Unit 2 で作ったゲームの値を戻す仕組み（Unit 3 で使う）

- `ValueOverride<T>`（`src/Effects/ValueOverride.cs`）: 値 1 つの所有。`Apply(Func<T> read, Action<T> write, T value)`・`Release(read, write)`・`Forget()`・`isOwned`・`original`。書いた後に読み直した値を「最後に書いた値」にする（下の裁定）
- `OverrideTarget<TTarget>`（`src/Effects/OverrideTarget.cs`）: 対象 1 つと項目の束。`new OverrideTarget<T>(isAlive)`、`Add<TValue>(read, write)` が `OverrideTarget<T>.Item<TValue>`（`Apply(value)`・`Release()`・`isOwned`・`original`）を返す。毎フレーム `Use(target)` を呼び、true のときだけ項目を `Apply` し、所有しない項目は `Release` する。`ReleaseAll()` で全部戻す。`Use` に別のインスタンスや null を渡すと前の対象を戻す（破棄済みなら書かずに忘れる）
- 使い方の例は `src/Effects/CameraAntialiasingOverride.cs`（対象は `UniversalAdditionalCameraData`）。URP アセットなら `new OverrideTarget<UniversalRenderPipelineAsset>(a => a != null)` で同じ形になる
- 無効化: `Plugin.LateUpdate` が `pluginEnabled` の true → false を検知して `PostEffectManager.RestoreAll()` を 1 回呼ぶ。コントローラーの `Restore` を通るので、Unit 3 は `Restore` で `ReleaseAll` を呼べばよい

### Unit 2 の実機確認（2026-12-04、スロット 1 のラウンジ、1920×1080、ウィンドウ）

DLL は 2 つ。2-0〜2-c と UI・性能の 1 回目は `TaaJitterRestorer` を入れる前の DLL（sha256 3f2cf102…）、2-d〜2-g と性能の 2 回目は最終の DLL（sha256 fc7e69e5…。97532cc と同じソースから作った。このプロジェクトのビルドは毎回ハッシュが変わる）で確かめた。`TaaJitterRestorer` はゲームの影のパスの後に行列を設定し直すだけで、カメラの設定の書き戻しには関わらない（最終の DLL でもプリセットの読み込みで起動直後の値へ戻ることを見た）。起動直後のカメラの値は `antialiasing` None、`antialiasingQuality` High、`allowMSAA` true、`taaSettings` (High, 0.9, 1, 0, 0.9, 0)。MSAA は `QualitySettings.antiAliasing` 8、URP アセット 8。画像はスクラッチ（`C:\Users\kidon\AppData\Local\Temp\claude\s\540457450126\scratchpad\unit2\`）と devbridge の保存先（`C:\Users\kidon\.claude\plugins\data\crc3d3-devbridge-crc3d3-devbridge\screenshots\`）に置いた。読み方: カメラの値は eval で直接、パスの並びと色バッファの `antiAliasing` は `LegacyEffectPass.debugProbe`、TAA が走っているかは URP の `taaPersistentData` の蓄積 RT の大きさと最後に更新したフレーム、画面は `WaitForEndOfFrame` の `ReadPixels`。

- 2-0 済み。eval で `antialiasing` FXAA、`antialiasingQuality` Low、`taaSettings` (Low, 0.8, 0.7, −0.3, 1.7, 0.4) にした（以下「S0」）。確認の後、起動直後の値へ戻した
- 2-a 合格。`method = Smaa` で `antialiasing` SMAA、`allowMSAA` true のまま、自前の `AntialiasingAsPostEffect` は無効。OFF で S0 と一致
- 2-b 合格。`method = Taa` で `allowMSAA` false、パスの並びに `MotionVectorRenderPass@401`、色バッファの `antiAliasing` 1（ON の前は 8）。OFF で方式・`allowMSAA`・TAA の 6 値が S0 と一致
- 2-b2 合格。ON のまま PostEffect（カメラは S0 のまま、自前の描画が有効）→ Taa → スライダーを 2 回動かす（混合率 0.3・0.05、ジッター 0.5、品質 VeryHigh、ミップ −0.8、ばらつき 3、シャープ 0.6。カメラの値がそのとおりに変わる）→ Smaa（`allowMSAA` と TAA の 6 値が S0 へ戻り、品質 Medium を書く）→ PostEffect（方式と SMAA の品質が S0 へ戻る）。最後の値は S0 と一致
- 2-b3 合格。TAA の間に eval で `antialiasingQuality` を Medium に書き、OFF にすると方式 FXAA・`allowMSAA` true（S0）へ戻り、品質は外が書いた Medium のまま残った。追加で、TAA の間に TAA が所有する `mipBias` を −0.1 に書くと、ON の間は −0.8 に書き直し、OFF で −0.1（外が書いた値）へ戻った
- 2-c 合格。SMAA・TAA のそれぞれで `pluginEnabled = false`（25 フレーム後と 445 フレーム後の両方で S0 のまま。true へ戻すと再び書く）、`effectsEnabled = false`、プリセット「デフォルト」の読み込み、のどれでも S0 と一致。ウィンドウを開いて閉じた（`isEnable` true → false）後も TAA は掛かったまま（`MotionVectorRenderPass` あり、色バッファ 1）
- UI: 「アンチエイリアス」を ON にすると先頭に「手法」が出る。TAA（capture-1796312028396-d07a0f）は「MSAA は無効になります」と品質・5 つのスライダー、SMAA（capture-1796312028785-7306a9）は品質だけ、ポストエフェクト（capture-1796312029156-dd6770）は今までの「方式」以下。合成入力が届かないので、コンボで選ぶ操作は eval で `method` を書いて代えた。「フレームの混ぜ具合」はラベル幅 100 で切れたので「フレーム混合率」にした（裁定）
- 2-d 合格（TAA は `TaaJitterRestorer` を入れた後）。カメラと時間（`Time.timeScale = 0`）を止め、OFF・SMAA・TAA で画面全体を撮った（`2d-off-0.png`・`2d-smaa-0.png`・`2d-taa2-0.png`）。400×225 の切り抜きは `2d-window-400x225.png`（窓枠）・`2d-leaves-400x225.png`（植物の葉）、4 倍は `2d-window-zoom.png`・`2d-leaves-zoom.png`（左から OFF・SMAA・TAA）。隣の画素との輝度差の平均（小さいほど段が少ない）は、葉 OFF 20.8・SMAA 19.6・TAA 15.2、窓枠 OFF 4.64・SMAA 4.60・TAA 3.49。OFF でも MSAA 8x が掛かっているので、幾何の輪郭（窓枠）は OFF から滑らかで、SMAA の差は小さい。アルファで抜いた葉の段は SMAA で少し、TAA ではっきり減った（葉の網目状のディザも TAA で消える）。真っ黒・上下反転・プラグイン由来の例外なし
  - 最初の DLL では TAA が輪郭を滑らかにしなかった（`noaa-taa-taastrong.png`: MSAA を切った AA 無しと TAA が同じ段。混合率 0.01 でも同じ）。ジッターを確かめるため混合率 1 で 16 フレーム撮って平均しても段が残った（`jit-cmp.png`）ので、不透明物にジッターが掛かっていない。原因はゲームの `DirectionalLightCustomShadowRendererFeature` の `CustomRenderPass`（`BeforeRenderingOpaques`、`DrawObjectsPass` の直前）で、影を描いた後に `cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix)` でジッターの無い行列に戻す。eval の Harmony でその直後にジッター付きの行列を設定し直すと滑らかになった（`taafix-cmp.png`: 左から AA 無し・直す前の TAA・直した TAA）ので、`TaaJitterRestorer` として入れた
- 2-e 合格（揺れるエフェクトなし）。カメラと時間を止め、TAA を ON にしたまま連続 8 フレームの隣り合うフレームの画素差の平均（0〜255）を出した。植物の向き（右半分 960×1000）: TAA だけ 0.257・0.235、CORTAO 0.314・0.307（1.3 倍）、ブルーム 0.268（1.1 倍）、被写界深度 0.307（1.3 倍）。モブの向き（1500×900）: TAA だけ 0.200・0.193。輪郭の色にじみはキャラマスクの対象（メイド・主人公）が要るが、スロット 1 ではメイドはゲームが隠し、主人公は一人称で隠れている。主人公の Renderer の `forceRenderingOff` を一時的に外して正面から映し（ゲームの透過シルエットで描かれる。マスクに入ることは `showMask` で確かめた）、強さ 1 で測った: TAA だけ 0.203・0.196、色にじみ 0.173（0.9 倍）。終わった後で `forceRenderingOff` を元へ戻した。例外・真っ黒なし。2-e の画像は `2e-sheet.png`（CORTAO・ブルーム・被写界深度の 1 枚目）・`2e3-oc-small.png`
- 2-e2 合格。モブの向きで、TAA が落ち着いた画面と比べた差（同じ操作なしで 30 フレーム後に撮った対照: 0.343・0.409・0.384）。OFF → 10 フレーム → ON の 30 フレーム後 0.294。OFF にしてカメラを別の向きへ動かし、ON にして 30 フレーム後と、その 120 フレーム後の差 0.296（前の向きの絵は残らない）。TAA → SMAA の 30 フレーム後と SMAA が落ち着いた画面の差 0.000、SMAA → TAA の 30 フレーム後と TAA が落ち着いた画面の差 0.432。解像度を 1280×720 へ変えると TAA の蓄積 RT も 1280×720 で更新され続け、1920×1080 へ戻した 30 フレーム後と変える前の差 0.380
- 2-f 記録（尾引きは見えない。動くキャラは eval でモブを動かして代えた）。TAA でカメラを横へ 0.015 m/フレーム動かした 20 フレーム目（`2f-cam-zoom.png`: 左 SMAA・右 TAA）は、モブの周りに尾引きなし。歩くキャラが居ないので、モブ（`MNpc_body005…`）を eval で 0.02 m/フレーム横へ動かした（`2f-fast-zoom.png`・`2f-fast-edge.png`）。残像は見えず、髪の輪郭がわずかにぼける程度。`_MotionVectorTexture` を `ARGBFloat` へ写して読むと、カメラが動くときはモブの画素で −2.2〜−6.5 px、モブだけが動くときは 0。キャラのシェーダー `MyURP/MyURPShader` に `MotionVectors` パスが無い（`FindPass` が −1）ので、キャラ自身の動きは動きのベクトルに入らない。実際に歩く・踊るキャラの手足は未確認
- 2-g 合格。TAA のまま `QualitySettings.antiAliasing` と URP アセットの `msaaSampleCount` を 2、次に 0 と 1 にしても、`MotionVectorRenderPass` があり、色バッファ 1、TAA の蓄積 RT は毎フレーム更新された。8・8 へ戻した
- 性能: 差なし。基準（変更前の DLL、ロード直後のカメラ、全エフェクトはサンプルCRC、AA OFF）15.747・15.774・17.501 ms（中央値 15.774、幅 1.754）。同じ条件の追加 2 回 14.511・15.616。変更後の `method = PostEffect` かつ OFF: 1 回目の DLL 15.374・13.850・15.961（中央値 15.374、差 −0.40）、最終の DLL 14.922・16.045・14.219（中央値 14.922、差 −0.85）。どちらも基準の幅より小さい。記録: SMAA ON 15.686・15.833・15.549、TAA ON（1 回目の DLL）14.682・15.803・15.560、TAA ON（最終）14.346・14.486・13.974。TAA は MSAA 8x を外すので ON の方が短いこともある。どの状態も 14〜16 ms で、エフェクトの有無で動かないので、フレーム時間を決めているのはゲーム自身の処理（推測。内訳は測っていない）。測る間はウィンドウを閉じ、`targetFrameRate` を −1 にした（後で 60 へ戻した）

### Unit 3 の実機確認（2026-12-04、DLL b345a3c9…、スロット 1 のラウンジ、1920×1080、ウィンドウ）

起動直後の値は URP アセットの `renderScale` 1.0・`upscalingFilter` Auto（カメラの AA の値は Unit 2 と同じ）。読み方: アセットの値は eval で直接、色バッファの大きさは `LegacyEffectPass.debugProbe` で描画ホストの一時 RT（`cameraTargetDescriptor` から作る）、`_CameraDepthTexture` はグローバルテクスチャの大きさ、画面は `WaitForEndOfFrame` の `ReadPixels`。画像はスクラッチ（`C:\Users\kidon\AppData\Local\Temp\claude\s\540457450126\scratchpad\unit3\`）と devbridge の保存先（`C:\Users\kidon\.claude\plugins\data\crc3d3-devbridge-crc3d3-devbridge\screenshots\`）に置いた。

- 3-0 済み。eval でアセットを `renderScale` 0.9・`upscalingFilter` Linear にした（以下「R0」）。3-c の後、3-d の前に 1.0・Auto へ戻した
- 3-a 合格。ON・1.5 倍で色バッファと `_CameraDepthTexture` が 2880×1620、フィルタは Linear のまま（所有しない）。OFF で R0 と一致（色・深度 1727×971）
- 3-a2 合格。ON のまま 0.5 + FSR（0.5・FSR、960×540）→ 1.0（1.0・Linear、1920×1080）→ 1.5（1.5・Linear）→ 0.7（0.7・FSR、1343×755）→ 2.0（2.0・Linear、3840×2160）→ 0.96（1.0・Linear）→ OFF で R0 と一致
- 3-b 合格。0.5 + FSR の ON から、`pluginEnabled = false`（次の確認で R0、744 フレーム後も R0。true へ戻すと再び 0.5・FSR）、`effectsEnabled = false`（R0。true で再び書く）、プリセット「デフォルト」の読み込み（R0、`renderScale` は無効・1.5 倍へ戻る）のどれでも元へ戻る
- 3-c 合格。サンプルCRC の上で 0.5 倍 + FSR（capture-1796314027214-2097d1）、0.5 倍 + Point（capture-1796314039515-34e15e）、2.0 倍（capture-1796314042930-5b4e02）。真っ黒・上下反転・UI（時計・アイコン・吹き出し・操作の案内）の欠けなし。植物の葉の 400×225 の切り抜きは FSR（capture-1796314032157-8229d6）が輪郭を鋭くした滑らかな絵、Point（capture-1796314037214-6f66b6）は 2×2 画素のブロックで、見た目が違う。Player.log にも BepInEx のログにも例外なし
- 3-d 合格。カメラをモブ（`MNpc_body005_z2_hair002_darkbrown`）の正面に置き、時間を止め、プリセット「デフォルト」の上で 1 つずつ ON にして、1.0 倍と 1.5 倍の画面の画素差の平均（0〜255）を出した。エフェクトなし 0.42、CORTAO 0.82、ブルーム 0.45、被写界深度 0.61、ディフュージョン（キャラに適用しない）0.61、TAA 0.48。各エフェクトは 1.0 倍のエフェクトなしとの差が 1.35〜5.14 で効いており、1.0 倍と 1.5 倍の差はエフェクトなしと同じ程度なので、ずれは無い。ディフュージョンはモブの範囲の差 0.80（1.0 倍）・0.83（1.5 倍）、壁の範囲 7.41・7.21 で、1.5 倍でもマスクがモブに合っている。並べた画像は `3d-sheet.png`（行: なし・CORTAO・ブルーム・被写界深度・ディフュージョン・TAA、左 1.0 倍・右 1.5 倍）、原寸は `<名前>-1.0.png`・`<名前>-1.5.png`。例外なし
- 3-e 合格。サンプルCRC・1.5 倍で解像度を 1280×720 にすると色・深度 1920×1080（capture-1796314174419-fe4684）、1920×1080 へ戻すと 2880×1620（capture-1796314180393-bbc051）。崩れなし
- UI: 「その他」に「レンダースケール」が出る。0.5 倍では「倍率」と「拡大の方法」（capture-1796314203365-ca9dd3）、1.5 倍では「倍率」だけ（capture-1796314206642-1e2df1）。合成入力が届かないので、スライダーとコンボの操作は eval で設定を書いて代えた。リセット（`ResetSetting`）は ON のまま 1.5 倍・自動へ戻した
- 性能: 差なし。基準（変更前の DLL、親の作業でロード済みのスロット 1、サンプルCRC、ウィンドウを閉じて）14.811・14.196・15.685 ms（中央値 14.811、幅 1.489）。変更後（配備の再起動とロード後、ロード直後のカメラ）の OFF 15.022・13.784・14.202（中央値 14.202、差 −0.61、幅より小さい）。記録: 1.5 倍 14.843・13.570・13.440、2.0 倍 14.144・13.617・13.955。倍率を上げてもフレーム時間が変わらないので、ProfilerRecorder で 300 フレームの平均を 1 回ずつ取った: `GPU Frame Time` は OFF 3.15・1.5 倍 3.87・2.0 倍 6.46 ms、`Main Thread` は 14.05〜14.55 ms。この場面はメインスレッドで決まっていて、2.0 倍でも GPU に余裕がある。測る間は `targetFrameRate` を −1 にした（後で 60 へ戻した）

### Unit 4 の最終確認（2026-12-04、DLL b345a3c9…）

- ビルド警告 0、テスト 257 件成功
- 確認の後、全エフェクト OFF（プリセット「デフォルト」）で、カメラの `antialiasing` None・`antialiasingQuality` High・`allowMSAA` true・`taaSettings` (High, 0.9, 1, 0, 0.9, 0)、`QualitySettings.antiAliasing` 8、URP アセットの `msaaSampleCount` 8・`renderScale` 1・`upscalingFilter` Auto。起動直後の値と一致
- カメラの `depthTextureMode` は `Depth, MotionVectors` が残っていた。3-d で TAA を使ったとき、URP の `MotionVectorRenderPass` が `camera.depthTextureMode |= Depth | MotionVectors` を書き、戻さないため（URP の DLL で確かめた。URP の中で `depthTextureMode` に触るのはこの書き込みだけで、読むところは無い）。eval で None へ戻し、レンダースケールだけを ON・OFF しても None のままだった。下の裁定を参照
- 確認の後、カメラの位置と `CameraMain`・`FPSCamera`、`Time.timeScale`、解像度、`targetFrameRate`（60）を戻し、プリセット「サンプルCRC」を読み直した

計画 1 の Task は全 8 件完了（最終コミット b69c15b）。計画 2 の Task は全 7 件完了（最終コミット 1548d37）。計画 3 の Task は全 7 件完了（最終コミット 43b751f）。計画 4 の Task は全 3 件完了（最終コミット 4c910d2）。計画 5 の Task は全 10 件完了（最終コミット 0a7b43a。Task 9・10 の記録は bcda17d・0a7b43a、光の筋の調査は ce8fa38）。計画 6 の Task は全 6 件完了（最終コミットは Task 6 のコミット）。

## エフェクト一覧

参照元 `PostEffectManager.Init` の全登録 49 件と、CRC で足した `renderScale` の 50 件（登録順）。振り分けは `docs/roadmap.md` の規則と、計画 2 冒頭の「迷ったものの扱い」に従う。

| ID | 表示名 | カテゴリ | 担当計画 | 状態 |
|---|---|---|---|---|
| `sepia` | セピア | ColorTone | 1 | 完了 |
| `grayscale` | グレースケール | ColorTone | 2 | 完了 |
| `contrast` | コントラスト | ColorTone | 2 | 完了 |
| `colorCorrectionCurves` | 色補正 | ColorTone | 3 | 完了 |
| `ramp` | グラデーション | ColorTone | 2 | 完了 |
| `colorCorrectionLut` | LUT 色補正 | ColorTone | 2 | 完了 |
| `tonemappingColorGrading` | トーンマッピング | ColorTone | 2 | 完了 |
| `whiteBalance` | ホワイトバランス | ColorTone | 1 | 完了 |
| `paraffin` | パラフィン | ColorTone | 4 | 完了 |
| `gtToneMap` | GTトーンマップ | ColorTone | 1 | 完了 |
| `bloom` | ブルーム | Bloom | 2 | 完了 |
| `cinematicBloom` | シネマティックブルーム | Bloom | 2 | 完了 |
| `filmicBloom` | フィルミックブルーム | Bloom | 2 | 完了 |
| `streak` | 光条 | Bloom | 2 | 完了 |
| `sunShafts` | 光芒 | Bloom | 3 | 完了 |
| `lightShafts` | 光の筋 | Bloom | 5 | 完了 |
| `diffusion` | ディフュージョン | Bloom | 2 | 完了 |
| `depthOfField` | 被写界深度 | Dof | 3 | 完了 |
| `bokeh` | ボケ (物理) | Dof | 3 | 完了 |
| `filmicBokeh` | フィルミックボケ | Dof | 3 | 完了 |
| `cinematicDepthOfField` | シネマティック被写界深度 | Dof | 3 | 完了 |
| `blur` | ブラー | Dof | 2 | 完了 |
| `tiltShiftHdr` | チルトシフト | Dof | 2 | 完了 |
| `radialBlur` | ラジアルブラー | Dof | 2 | 完了 |
| `filmicMedianFilter` | メディアンフィルタ | Dof | 2 | 完了 |
| `edgeDetect` | 輪郭検出 | EdgeLine | 3 | 完了 |
| `outlineColor` | 輪郭の色にじみ | EdgeLine | 5 | 完了 |
| `crease` | 折り目 | EdgeLine | 3 | 完了 |
| `isoline` | 等高線 | EdgeLine | 3 | 完了 |
| `halftone` | ハーフトーン | EdgeLine | 2 | 完了 |
| `kuwahara` | 油絵風 | EdgeLine | 2 | 完了 |
| `noiseAndGrain` | ノイズ/グレイン | Noise | 2 | 完了 |
| `analogGlitch` | アナログノイズ | Noise | 2 | 完了 |
| `digitalGlitch` | デジタルノイズ | Noise | 2 | 完了 |
| `fisheye` | 魚眼レンズ | Lens | 2 | 完了 |
| `cinematicLensAberrations` | レンズ収差 | Lens | 2 | 完了 |
| `vignetting` | ビネット | Lens | 1 | 完了 |
| `globalFog` | フォグ | Fog | 3 | 完了 |
| `stylisticFog` | スタイリッシュフォグ | Fog | 3 | 完了 |
| `obscurance` | 環境遮蔽 | Fog | 3 | 完了 |
| `distanceFog` | 距離フォグ | Fog | 4 | 完了 |
| `gameEffect` | ゲーム標準エフェクト無効化 | Other | 6 | 完了 |
| `renderScale` | レンダースケール | Other | URP の機能を使った画質向上 | 完了 |
| `motionBlur` | モーションブラー | Other | 2 | 完了 |
| `antialiasing` | アンチエイリアス | Other | 2 | 完了 |
| `filmicLetterBox` | レターボックス | Other | 2 | 完了 |
| `screenOverlay` | オーバーレイ | Other | 2 | 完了 |
| `casSharpen` | シャープネス | Other | 1 | 完了 |
| `maidHide` | メイド非表示 | Other | 5 | 完了 |
| `rimlight` | リムライト | Other | 4 | 完了 |

## 裁定

計画や設計書が答えていなかったこと・計画が実際と合わなかったことを、自分で決めたときに 1 行ずつ書く（日付 / 計画と Task / 決めたことと理由）。
後の作業はこの裁定に従う。

- 2026-11-29 / 全体 / 公開前提で進める（ユーザー回答）。逆コンパイル結果をソースとして取り込まない
- 2026-11-29 / 全体 / 実機確認のためのゲームの終了・再起動は確認なしで行う（ユーザー回答）。計画 1 の「最初の終了前に 1 回確認する」は不要になった
- 2026-11-29 / 計画 1 Task 1 / `assets/PostEffects/Images/` は File Structure の Overlay・Ramp だけでなく参照元の Images 全体（Bokeh・LensDirt・LUTs を含む）を複製した。Step 3 の「Images を複製」に従い、後の計画のエフェクトが使う画像を先に揃えるため
- 2026-11-29 / 計画 1 Task 1 / BepInEx の GUID 定数は `PluginInfo.PluginGuid` として足し、`[BepInPlugin]` の名前には `PluginFullName` を渡した。ログ表記を DLL 名と揃えるため
- 2026-11-29 / 計画 1 Task 2 / ログの出力先は計画の `logSink / warnSink / errorSink` を新設せず、参照元 `MTEUtils` に既にある `logOutput`（`Action<LogLevel, string, Exception>`）を使い、既定を何もしないに変えた。同じ目的の口が既にあり、例外オブジェクトもそのまま渡せるため
- 2026-11-29 / 計画 1 Task 2 / `GUICache` という型は参照元に無い（`GUICache.cs` が `FloatFieldCache` などを定義している）。`GUICache.cs` を複製して Produces を満たしたものとする
- 2026-11-29 / 計画 1 Task 2 / `Extensions.cs` は複製した GUI 基盤のビルドに不要だったので持ち込んでいない。後の Task でプラグイン本体が使う拡張メソッドが足りなくなったら、その時点で必要なメンバーだけ複製する
- 2026-11-29 / 計画 1 Task 2 / `MTEUtils.GetReadyMaidList` は `GameMain.CharacterManager.allCharaList` から `boMAN` を除いて作る。参照元の GetMaid / GetStockMaid がメイドだけを返すのに合わせた
- 2026-11-29 / 計画 1 Task 3 / テストは NuGet の `UnityEngine.Modules` ではなく、ゲーム同梱の `UnityEngine.CoreModule.dll`・`UnityEngine.InputLegacyModule.dll` を参照する。NuGet 版はメソッド本体の無い参照用アセンブリで、`Color` のコンストラクターと XmlSerializer の `Color` 解析が実行時に NullReferenceException になった。このためテスト実行にも `-p:GameDir="D:\CRC 3D 3"`（または `GAME_DIR`）が要る。CLAUDE.md と計画 1 の Global Constraints のコマンドを書き換えた
- 2026-11-29 / 計画 1 Task 3 / `MTEUtils` を partial にし、ゲーム本体の型に触る `IsBodyReady`・`GetReadyMaidList` を `MTEUtils.Game.cs` へ分けた。`KeyBind.cs` が `MTEUtils.LogDebug` を使うため `MTEUtils.cs` をテストへリンクする必要があり、そのままでは Assembly-CSharp への依存を持ち込むため
- 2026-11-29 / 計画 1 Task 3 / テストのキー設定の読み書きは、参照元に `SetKeyBind` / `GetKeyBindString` が無いので `config.keyBinds[...] = new KeyBind(...)` と `GetKeyName` で行う（計画の注記どおり）
- 2026-11-29 / 計画 1 Task 3 / 設定ファイルが壊れていたときは、参照元と同じく起動時の保存で既定値の内容に上書きされる（読めなかった旨はエラーログに出る）
- 2026-11-29 / 計画 1 Task 4 / タイトルのシーン名は COM3D2 と同じ `SceneTitle`（実機のビルド設定で確認）。`Plugin.TitleSceneName` の定数にした
- 2026-11-29 / 計画 1 Task 4 / 入力遮断は、カメラを `CameraMain.inputEnabled`、ゲーム UI を uGUI の `EventSystem.enabled` で止める形へ直した。CRC に NGUI の `UICamera`・`GizmoRender` が無いため。ギズモのロックは削除した。詳細は `docs/crc-porting-notes.md`
- 2026-11-29 / 計画 1 Task 4 / 実機確認は、合成したキー・クリックがゲームの `Input` に届かないため、ウィンドウの開閉を eval（`Plugin.instance.isEnable = true`）、UI 倍率の変更を eval（`config.uiScale`）で代用した。カーソル位置は届くので、入力遮断はホバーで確認した
- 2026-11-29 / 計画 1 Task 4 / 参照元の `PostEffectsPlugin` は `Plugin` に名前を変えた（計画の Produces どおり）。初期化が終わる前の `Update` / `LateUpdate` は何もしない（`_initialized`）。BepInEx では `Start` より前に別の MonoBehaviour から呼ばれうるため
- 2026-11-29 / 計画 1 Task 4 / `PostEffectManager` から `CharacterMask.Tick` / `Release` の呼び出しも外した（`CharacterMask` は Task 5 で入るので、そこで戻す）
- 2026-11-29 / 計画 1 Task 5 / 描画ホストの型（`EffectStage`・`LegacyEffectInvoker` など）の名前空間は、Effects と同じルートの `CRC3D3.PostEffects.Plugin` にした。計画は名前空間を指定していない
- 2026-11-29 / 計画 1 Task 5 / 「キャラに適用しない」トグルは `EffectControllerBase.DrawExcludeCharactersToggle` にまとめ、`CharacterMask.isAvailable` が false の間は操作不可・「（未対応）」付きで描く。以後の controller もこれを使う
- 2026-11-29 / 計画 1 Task 5 / `CharacterMask.Render` は先頭で `isAvailable` を見て戻る形にし、本体のコードは計画 5 のために残した
- 2026-11-29 / 計画 1 Task 5 / 5-e の故障は、パス 0 が無いシェーダーを用意する手段が無いので `MarkFaulted` を直接呼んで作った（計画の代替手順どおり）
- 2026-11-29 / 計画 1 Task 6 / ビネットのシェーダーは `Shader.Find` とゲーム標準コンポーネントの代わりに `imageeffects` バンドルから取る。CRC にどちらも無いため。ゲーム標準ビネットへの参照（`GameVignetting`・`SuppressGame`）は削除し、`gameEffectDisabled` は XML の項目だけ残した
- 2026-11-29 / 計画 1 Task 6 / 6-c のシーン遷移は `CRC.GameSessionManager.ReturnToTitle("")` でタイトルへ戻し、セーブをロードし直して確かめた。CRC のメインカメラはシーンをまたいで同じインスタンスなので、カメラ差し替えの経路は実機では通らない
- 2026-11-29 / 計画 1 Task 6 / 6-a で効果の見えにくいもの（ビネットの既定値、GT トーンマップ、ホワイトバランスの既定値 0）は、設定値を一時的に強めて効くことを確かめ、確認後に既定値へ戻した
- 2026-11-29 / 計画 1 Task 7 / テストへリンクするため、5 種の `*Setting` クラスを `src/Effects/<名前>Setting.cs` へ分けた。`VignettingSetting` が `VignettingEffect.AberrationMode` を使うので、`VignettingEffect.cs` もテストへリンクする（ゲーム同梱の UnityEngine.CoreModule でコンパイルできる）
- 2026-11-29 / 計画 1 Task 7 / `PresetManager.ApplySceneCaptureXml` は持ち込まない（SceneCapture の取り込みは計画 6）。`ApplyPresetXml` は読めない XML のとき設定を変えず false を返す形にした（参照元は先に dirty を立ててから例外で抜けていた）
- 2026-11-29 / 計画 1 Task 7 / プリセットファイルは BOM 無しの UTF-8 で書く（参照元は FileStream に XmlSerializer で直接書いていた）。読込は StreamReader の BOM 判定に任せる
- 2026-11-29 / 計画 1 Task 8 / code-review の取り込み: keyBind の値が欠けた・読めないときは既定キーを残す（空文字は明示の解除）、設定・プリセットは一時ファイルへ書いてから置き換える（`SafeFile`）、設定の dirty は保存に成功してから下ろす、存在しないプリセットの読込は false で現在の設定を変えない（起動時だけ固定プリセットへ落とす）、ビネットとキャラ除外の一時 RT を finally で返す（キャラ除外が使えない間は一時 RT を取らない）、カメラが差し替わったら前のコンポーネントを戻して手放す、プラグイン破棄時にウィンドウを閉じて入力遮断を解きエフェクトを戻す、CaptureFrom / ApplyTo の往復テストを足す、コメントの整理（可読性側 8 件）
- 2026-11-29 / 計画 1 Task 8 / code-review の却下: GT トーンマップが作る Material を破棄しない点（LOW）。参照元由来で、CRC ではカメラが常駐しコンポーネントも 1 つのまま増えないため
- 2026-11-29 / 計画 1 Task 8 / テストの並列実行で `LegacyEffectInvoker` の静的キャッシュが競合し `Get_SameType_ReturnsCachedEntry` が不定に落ちた。本体はメインスレッド専用なので、テスト側を `[Collection("LegacyEffectInvoker")]` で直列にした
- 2026-11-29 / 計画 1 Task 8 / カメラ差し替え時の手放し（`ReleaseComponent`）とプラグイン破棄時の後始末は、CRC 実機ではその経路が起きないため実機で確かめていない
- 2026-11-29 / 計画 1 Task 8 / 実機確認の途中で、こちらが起動していないゲーム（14:10 起動・セーブ読込済み）が動いていた。ユーザーに確認して終了の許可を得てから再起動した
- 2026-11-29 / 計画 2 Task 1 / 参照元の登録は 49 件。計画 1: 5、計画 2: 25、計画 3: 12、計画 4: 3、計画 5: 3、計画 6: 1 に振り分けた（表は「エフェクト一覧」）。`filmicBokeh` は参照元がサブカメラと `RenderWithShader` を使うので規則上は計画 5 だが、設計書 5.3(4) が通常の深度テクスチャへ直す方針なので計画 3 に置く
- 2026-11-29 / 計画 2 Task 1 / 旧 Standard Assets の 10 クラスは、すべて「自前実装」にする。Unity が配布した原本（Asset Store「Standard Assets for Unity 2018.4」）は Asset Store EULA（https://unity.com/legal/as-terms ）の対象で、ソースを単体で公開・再配布してよいと書いたものは見つからなかった。Unity が GitHub などでライセンス文付きでソースを公開している事実も確かめられなかった。自前実装は、参照元 controller が読み書きする公開フィールド名・列挙型の名前と値を合わせ、シェーダーは同梱バンドルのものを使う。原本を持たないので、`PostEffectsBase` のような基底クラスは持ち込まず、シェーダーの用意は `OnRenderImage` の中で（`ApplySetting` の後でも前でもよいように）行う
  - 対象: GrayscaleEffect、ContrastEnhance、Fisheye、MotionBlur、NoiseAndGrain、TiltShiftHdr、BloomEffect（COM3D2 の Bloom）、ScreenOverlayEffect（同 ScreenOverlay）、AntialiasingAsPostEffect、BlurFx（同 Blur）
- 2026-11-29 / 計画 2 Task 1 / `THIRD-PARTY-NOTICES.md` を作った。`kino`・`cinematic`（MIT）、`lightshafts`（Public domain）、`posteffects`（参照元のオリジナル、MIT）は出典と条件が同梱 License に書かれている。`imageeffects` と `filmic` は確かめられなかったので「ユーザーの判断待ち」に書き、実装は止めずに進める
- 2026-11-29 / 計画 2 Task 2 / 6 クラスは `src/StandardAssets/` に自前で書いた。シェーダーのプロパティ名（`_RampOffset`・`offsets`・`intensity`・`threshold`・`_AccumOrig`・`_BlurSize`・`_BlurArea`・`_Noise*`・`_MidGrey`）は、実機の `Shader.GetPropertyName` とバンドル内の文字列で確かめた。マテリアルの用意と破棄は `ImageEffectMaterials` にまとめた
- 2026-11-29 / 計画 2 Task 2 / `GrayscaleEffect` はランプ画像が無いと灰色一色になる（シェーダー既定の `grayscaleRamp` が実行時に解決されない）ので、`textureRamp` が null のときは黒→白の直線ランプを作って渡す
- 2026-11-29 / 計画 2 Task 2 / `NoiseAndGrain` は DX11 版のグレイン（`dx11NoiseShader`）を持たない。参照元の controller が切り替えの GUI も XML の項目も持たないため。ノイズはタイル（64 px）ごとに乱数でずらした開始位置を texcoord0、タイル内の 0〜1 を texcoord1 に渡して GL で描く（逆に渡すとタイル状の大きな模様になった）
- 2026-11-29 / 計画 2 Task 2 / `MotionBlur` の蓄積 RT は `ARGBHalf` にした。カメラの色バッファと同じ `RGB111110Float` では精度が足りず、カメラを動かした後に前の絵が薄く焼き付いたまま消えなかった
- 2026-11-29 / 計画 2 Task 2 / `TiltShiftHdr.downsample` は 0〜4 に丸める（GUI の上限は 1。XML で大きな値を書かれても幅 0 の RT を取らないため）。`TiltShiftHdrSetting` が列挙型を使うので `TiltShiftHdr.cs` と `ImageEffectMaterials.cs` をテストへリンクした
- 2026-11-29 / 計画 2 Task 2 / x-d は 6 種を同時に、5 フレームごとに ON/OFF する描画コールバックで 20 回繰り返した。1 回目の後から 10・20 回目まで RT・Material・Texture2D・Texture3D の数は変わらなかった。x-i のダウンサンプル最大は GUI 上限の 1 で確かめ、解像度は 800×450 へ変えて戻した
- 2026-11-29 / 計画 2 Task 3 / `BloomEffect`（COM3D2 の内蔵 Bloom に当たるもの）は `src/StandardAssets/` に自前で書いた。公開フィールド・列挙型の名前と値は COM3D2.5 の `PostEffects_Dummy.Bloom` で確かめた。レンズフレアの縁を落とすマスク（`lensFlareVignetteMask`）はアセットが無いので null のまま（縁を落とさない）
- 2026-11-29 / 計画 2 Task 3 / `BloomEffect` の `hdr = Auto` は、入力が `ARGBHalf`・`ARGBFloat` のときだけ HDR として扱う。CRC のカメラの `RGB111110Float` まで HDR に数えると加算合成になり、COM3D2 版のサンプル1でキャラが白飛びした
- 2026-11-29 / 計画 2 Task 3 / `BloomController` の `canDisableGameEffect` と `gameEffectDisabled` の上書きは外した（XML の項目だけ残る。計画 6 で向け直す）。分離（`SeparatedBloomController`）は `CharacterMask.isAvailable` が true のときだけ行い、それまでは分離の設定が立っていても全体へ掛け、`SeparatedBloomEffect` も足さない。GUI のトグルは操作不可・「（未対応）」
- 2026-11-29 / 計画 2 Task 3 / `BloomSeparationSetting` は `BloomSeparationSetting.cs` へ分けた。`DiffusionSetting` が使う列挙型は `DiffusionEffect` を partial にして `DiffusionEffect.BlendMode.cs` へ分け、テストへはそのファイルだけをリンクした（本体はキャラマスクに依存するため）。`BloomEffect.cs`・`FilmicBloomEffect.cs`・`StreakEffect.cs`・`StreakBlur.cs` は丸ごとリンクした
- 2026-11-29 / 計画 2 Task 3 / `TextureFileCache` は読込とパスの処理を `LoadTexture` にまとめ、IO・権限・不正なパス文字の例外を捕まえて「読めなかった」扱いにした。エラーログは同じパスにつき 1 回（コントローラーごとにキャッシュを持つので、2 つのブルームが同じパスを指せば 2 回）
- 2026-11-29 / 計画 2 Task 3 / `CinematicBloomEffect`・`FilmicBloomEffect`・`DiffusionEffect` の一時 RT は finally で返す形に直した（参照元は例外で漏れる形だった）
- 2026-11-29 / 計画 2 Task 3 / 3-j の「不正なパス」は `bad|<>path?.png` で確かめた。x-d は 5 種を同時に 20 回 ON/OFF し、1 回目の後から数が変わらないことを確かめた
- 2026-11-29 / 計画 2 Task 4 / `ColorCorrectionLutEffect` の LUT の差し替え検知を `ReferenceEquals` に直した。参照元の `!=` では、画像が読めなくなって `lutTexture` が null に変わっても、破棄済みの前の画像が Unity の == で null と等しくなり、前の LUT が残り続けた（4-j で見つけた）
- 2026-11-29 / 計画 2 Task 4 / `RampSetting` が使う列挙型は `RampEffect` を partial にして `RampEffect.BlendMode.cs` へ分けた。`TonemappingColorGradingEffect.cs`・`FilmicMedianFilterEffect.cs`・`MTEUtils/CurveData.cs` はテストへ丸ごとリンクした
- 2026-11-29 / 計画 2 Task 4 / `CinematicLensAberrationsEffect`・`FilmicMedianFilterEffect`・`TonemappingColorGradingEffect` の一時 RT は finally で返す形に直した
- 2026-11-29 / 計画 2 Task 4 / サンプル「シネマティック」のレターボックスは帯の幅 0.12 で、天井の暗い部分に紛れて帯が見えにくい。既定の 0.25 では上下に帯が出ることを確かめた（値の意味は参照元と同じ）
- 2026-11-29 / 計画 2 Task 5 / `ScreenOverlayEffect`（COM3D2 の ScreenOverlay に当たるもの）は `src/StandardAssets/` に自前で書いた。`OverlayBlendMode` の名前と並び（Additive・ScreenBlend・Multiply・Overlay・AlphaBlend）は `overlayshader` のパス番号と合わせ、`_UV_Transform`・`_Intensity`・`_Overlay` はバンドル内の文字列で確かめた。画像が無いときは素通し。上下の向きは上半分赤・下半分青の画像を Multiply で重ねて確かめた
- 2026-11-29 / 計画 2 Task 5 / `ScreenOverlayController` から、COM3D2 のカメラのフェード（`CameraMain`）と連動させる処理とリフレクションを外した。CRC に同じフェードの口が無いため。単色を重ねる設定の列挙型は `ScreenOverlaySource.cs` へ分けてテストへリンクした
- 2026-11-29 / 計画 2 Task 5 / `HalftoneSetting` が使う列挙型は `HalftoneEffect` を partial にして `HalftoneEffect.Mode.cs` へ分けた。`RadialBlurEffect` のキャラ除外は `CharacterMask.isAvailable` が true のときだけマスクを渡す
- 2026-11-29 / 計画 2 Task 5 / 単色の AlphaBlend は、黒・強さ 0.5 では画面がほとんど暗くならず、0.9 で強く暗くなった（赤・0.7 は正しく色が付く）。シェーダー側のアルファの扱いによるもので、コンポーネントの状態（画素のアルファ 0.502、故障なし）は正しいので、そのままにした
- 2026-11-29 / 計画 2 Task 5 / 5-j はオーバーレイ画像のパスを「無いファイル」「1 KB の乱数」「`bad|<>path?.png`」にして確かめた。どれも素通し・例外なし・ログはパスごとに 1 回。x-d は 6 種を同時に 20 回 ON/OFF し、1 回目の後から数が変わらなかった
- 2026-11-29 / 計画 2 Task 6 / `AntialiasingAsPostEffect` と `BlurFx` は `src/StandardAssets/` に自前で書いた。列挙型 `AAMode`（7 方式）と `BlurFx.BlurType` の名前と並びは COM3D2.5 の型で確かめた。`AAMode` は参照元ではゲームのグローバル型なので、プラグインの名前空間に独立ファイル `AAMode.cs` として置き、テストへリンクした。参照元 controller の「ssaaShader が取れないと無効にする」処理は外した（自前の実装は選んだ方式のシェーダーが無ければ素通しにする）
- 2026-11-29 / 計画 2 Task 6 / `BlurFx` の `SgxGauss` は、縦横に斜め 2 方向を足した 4 方向で半分の間隔ずつぼかす形にした（`StandardGauss` は縦横 2 方向）。元のシェーダーが無く、同じカーネルは作れないため、XML の値を読み捨てずに見た目の違いを残す形を選んだ。詳細と実測は `docs/crc-porting-notes.md`
- 2026-11-29 / 計画 2 Task 6 / `BlurFx` のタップ間隔が 2 px を超えるときは複数回に分ける。最初の実装では `blurSize = 10`・`downsample = 0` で輪郭が何重にも写り、`blurSize` 3 より 10 の方が勾配が大きくなっていた（6-k で見つけた）
- 2026-11-29 / 計画 2 Task 6 / 6-k の「COM3D2.5 の同じ設定との比較」はしていない。COM3D2.5 を起動しての比較は計画に手順が無く、見た目の種類（ガウス状のぼけ）は同じなので、判断待ちには書かない
- 2026-11-29 / 計画 2 Task 7 / code-review の取り込み: `BlurFx.blurSize` を描画側で 0〜20 に丸める（NaN は 0。XML の極端な値で 1 フレームに数百万回 Blit しない）、`BloomEffect` のフレアのぼかし回数を 0〜10 に丸める、シネマティック／フィルミックブルームの縮小段数を短辺から決める上限で抑え開始サイズを 1 以上にする、`BlurFx`・`ContrastEnhance`・`DiffusionEffect` の一時 RT を try の中で取る、LUT の寸法を「幅 = 高さ²・高さ 2 以上」で厳密に確かめる（`ColorCorrectionLutEffect`・`TonemappingColorGradingEffect`）、`TextureFileCache` の失敗ログを報告済みのパス集合で 1 回にする（A→B→A で再び出さない）、往復テストで XML の属性（カーブのキー）も比べる（`AssertElementPreserved_DetectsChangedAttribute` を足してテストは 58 件）、コメントの整理 5 件
- 2026-11-29 / 計画 2 Task 7 / code-review の却下: `BloomEffect.Blur`・`CinematicLensAberrationsEffect.SetupVignette`・`TonemappingColorGradingEffect` の目の順応・`StreakBlur` の、補助関数の途中で例外が出たときの一時 RT の回収（MID・確信度 中）。`GetTemporary` と `Blit` が実際に例外を出す条件が無く、通常の経路は x-d の 20 回 ON/OFF で漏れが無いことを確かめている。所有権の作り直しは大きく、後の 3 つは参照元の写し（未確認のまま見送り）。`TonemappingColorGradingEffect` の最小辺 1 で mipCount が 0 になる点も、カメラの色バッファでは起きないので見送った
- 2026-11-29 / 計画 2 Task 7 / x-b の再確認で、シネマティックブルームとフィルミックブルームを同時に ON（半径 7）にすると天井が緑・照明が青のしみになった。単独ではどちらも正常で、Task 3 で記録した重ね掛けの現象と同じ（参照元と同じ式）
- 2026-11-29 / 計画 2 Task 7 / `AssertElementPreserved_DetectsChangedAttribute` は、修正前の比較関数（属性を比べない）で失敗することを実行して確かめていない（修正前の関数は属性を一切見ないので、属性だけ違う要素で例外を出さないことはコードから明らか）
- 2026-11-29 / 計画 3 の計画 / 設計書 5.3(2) の「深度を使うエフェクトが有効な間だけカメラの `requiresDepthTexture` を立てる」は、URP の `ScriptableRenderPass.ConfigureInput` でパス単位に頼む形へ読み替えた。カメラ設定を書き換えずに済み、全 OFF のフレームで戻し忘れが起きない。参照元の `depthTextureMode |=` も消す
- 2026-11-29 / 計画 3 の計画 / `_CameraDepthNormalsTexture` は、URP の DepthNormals プリパス（CRC のキャラ用シェーダーが DepthNormals パスを持つか分からない）ではなく、深度から法線を復元する自作シェーダーで作る。シェーダーは新しいバンドル `crcposteffects` に入れ、このリポジトリの `unity/` から Unity 2022.3.62f2（導入済み）のバッチモードでビルドする
- 2026-11-29 / 計画 3 の計画 / plan-review（Codex）の 11 件をすべて取り込んだ（遠平面の符号化、要求の解除経路、法線供給の失敗時の扱い、RT の所有期間、法線復元の不連続、投影行列の上下、シェーダー契約の確かめ方、SunShafts の遮蔽、パラメーターの意味の確認、保留時のテスト件数と再開条件）
- 2026-11-29 / 計画 3 Task 1 / 不透明直後の段は `AfterRenderingSkybox + 1` で深度が読めたので、それに決めた（計画 1 の `AfterRenderingSkybox` ちょうどは試していない。URP の深度コピーは 201 なので、どちらでも順序は保たれるが、同じ値で並ぶ順に頼らない）
- 2026-11-29 / 計画 3 Task 1 / 実機確認用に `LegacyEffectHost.debugForceOpaqueInput` / `debugForcePostInput` と `LegacyEffectPass.debugProbe`（すべて internal）を足した。計画 3 の Task 2 以降の確認でも使う。残すかは Task 7 で決める
- 2026-11-29 / 計画 3 Task 1 / 5-e の「深度コピーが増えていない」は、Profiler の Recorder がリリースビルドで 0 を返して使えなかったので、`ScriptableRenderer.m_ActiveRenderPassQueue` をリフレクションで読んでパスの並びを比べた。CRC は深度を頼まなくても `DepthNormalOnlyPass` と `CopyDepthPass` を毎フレーム走らせていて、頼んでも並びは変わらなかった
- 2026-11-29 / 計画 3 Task 1 / URP の `_CameraNormalsTexture`（ワールド空間法線）が毎フレームあると分かった。Task 2 では、計画どおり深度から復元する案と、この法線を旧来の形式へ変換する案を比べ、キャラが法線テクスチャに入っているかを見て選ぶ（入っていれば変換の方が法線が滑らかで、旧来の見た目に近い）
- 2026-11-29 / 計画 3 Task 2 / 深度法線は計画どおり深度から復元する案にした。URP の `_CameraNormalsTexture` は壁・床が入っておらず使えなかった
- 2026-11-29 / 計画 3 Task 2 / 背景（空・遠平面）の法線は、計画の `(0, 0, -1)` ではなく `(0, 0, 1)` にした。Unity のビュー空間はカメラが -Z を向くので、カメラの方を向く法線は +Z になる（計画の「カメラ向き」という意図のほう）。旧来の深度法線テクスチャの消去色 `(0.5, 0.5, 1, 1)` とも同じ
- 2026-11-29 / 計画 3 Task 2 / 逆投影の `renderIntoTexture` は false に決めた。床・天井・左右の壁の法線と、画面上部・下部の深度が合っていた
- 2026-11-29 / 計画 3 Task 2 / `DepthNormalsSupplier.Release` は `LegacyEffectHost.Prepare` の先頭（前のフレームの分を返す）と `Uninstall`（マテリアルも破棄する `ReleaseAll`）から呼ぶ。RT は `RenderTexture.GetTemporary` で取る（毎フレーム返して取り直すので、プールから同じものが返る）
- 2026-11-29 / 計画 3 Task 2 / 実機確認で、デバッグ用に深度入力だけを立てたとき（エフェクトが 0 個、`debugProbe` も無し）にパスが `Execute` の先頭で戻り、深度法線が作られない不具合を見つけて直した（`requestedInput` が `None` でないときも続ける）
- 2026-11-29 / 計画 3 Task 2 / 5-e は配備先の `crcposteffects` を一時的に別名にして確かめた。バンドルが無い旨と「法線を使うエフェクトを飛ばす」旨のログが 1 回ずつ出て、セピアは掛かり続け、プラグイン由来の例外は無かった。確認後に元の名前へ戻した（ハッシュ一致を確認）
- 2026-11-29 / 計画 3 Task 3 / 参照元で 2 つのコントローラーに複製されていた「メイドの頭」探しを `MaidFocus.GetHeadTransform` にまとめた。CRC でも `maid.body0.trsHead`（`Bip01 Head`）が取れた。メイドの名前の表示は CRC に `fullNameJpStyle` が無いので `MaidFocus.GetDisplayName`（`status.lastName` と `firstName`）にした。`BaseStatus` を読むために本体の csproj に `WfSystem.Serialization.dll` の参照を足した
- 2026-11-29 / 計画 3 Task 3 / 4 種の公開の列挙型は `<名前>Effect.Enums.cs`（partial）へ分け、テストの csproj は `*Effect.Enums.cs` をまとめてリンクする形にした（以後の Task もこの名前で置く）
- 2026-11-29 / 計画 3 Task 3 / 計画 Step 2 の「範囲外の整数値が XML から来たとき既定値として扱う」は不要と判断した。XML の列挙型は名前で書かれ、XmlSerializer は知らない名前で読込全体を失敗させる（プリセット全体が読めない扱いになり、設定は変わらない）ので、範囲外の整数値は入らない
- 2026-11-29 / 計画 3 Task 3 / `stylisticFog` のランプ画像が読めないとき、参照元はシェーダーへ null を渡し、既定の灰色で画面全体（空も）が一様に曇った。読めないときはグラデーションの色で掛けるように直した（3-l で見つけた）
- 2026-11-29 / 計画 3 Task 3 / `cinematicDepthOfField` の `supportsTextureBokeh`（DX11・コンピュートシェーダー）は CRC の実機で true
- 2026-11-29 / 計画 3 Task 3 / 3-k は、今のセーブの場面ではメイドが画面に映らなかった（同じ部屋に居ない）。カメラをメイドの頭へ向けても床越しになるので、`bokeh` の visualize で「ピント面が頭の距離（16.8 m）に移り、手前が全部ピント外になる」ことで確かめた。`maidIndex = 99` は最後のメイドに丸まり、タイトル画面（メイド 0 人）ではピントの対象が null に戻って例外が無かった
- 2026-11-29 / 計画 3 Task 3 / 半透明のプレイヤーの影（透けた男性）は深度に入らないので、ボケ・フォグでは背景と同じ距離として扱われる（ボケでは背景と一緒にぼける）
- 2026-11-29 / 計画 3 Task 4 / `filmicBokeh` の `_DepthTex` は (b) にした。参照元のサブカメラが使う `SceneCapture/RenderDepthCutoutShader` を実機で既知の距離（1・10・100 m）の板に掛けて読むと `EncodeFloatRGBA(Linear01Depth)` だったので、同じ符号化を `_CameraDepthTexture` から作る `Hidden/CRC3D3/DepthForFilmicBokeh` を `crcposteffects` に足した。`filmicbokehshader` に一様な `_DepthTex` を渡して visualize を読むと、ピント 5 m で 5 m の深度だけが CoC 0（赤）になり、符号化が合っていることを確かめた
- 2026-11-29 / 計画 3 Task 4 / `filmicBokeh` の背景（空・窓の外）の深度は、参照元のサブカメラの黒（深度 0 = 最前面）ではなく最遠（`1 - 1/65025`）にした。最前面だと空が手前のボケとして前景に滲む。`_DepthTex` は `ARGB32`（`EncodeFloatRGBA` は 8bit 4 チャンネル用）
- 2026-11-29 / 計画 3 Task 4 / `edgeDetect.depthInput` は参照元 `SetCameraFlag` と同じ分け方。実機でモードを 5 フレームごとに切り替え、次のフレームから `DepthNormals`（Triangle・RobertsCross）/ `Depth`（Sobel 2 種）/ `None`（輝度・色 3 種）に変わり、深度法線は前の 2 種のときだけ作られた
- 2026-11-29 / 計画 3 Task 4 / `obscurance.depthInput` は遮蔽の元によらず `DepthNormals`。CRC は Forward なので `GBuffer` も深度法線へ落ち、実機でも AO が掛かった。キャラ除外は `CharacterMask.isAvailable` が false の間は行わない（参照元のまま `CharacterMask.Render` を呼ぶが何も描かない）。一時 RT は finally で返す形に直した
- 2026-11-29 / 計画 3 Task 4 / `filmicBokeh` の六角形ボケは CRC では円形で描く（ログは 1 回、GUI は「六角形ボケ（未対応）」）。参照元のパス 27（縦）が実機で NaN を出し画面が黒くなった。参照元どおり縦と斜めを同じ RT に描く形が DX11 で入力と出力の重なりになることも直したが、縦のパス単体で NaN なので、足りないのは描き方ではなくシェーダー側の値と思われる。`_TexelSize`・`_DefValue`・`_PrefilterOffs`・`_SampleScale`・`_Stretch`・`_Middle` を足しても NaN のままだった
- 2026-11-29 / 計画 3 Task 5 / 4 クラスは `src/StandardAssets/` に自前で書いた。公開フィールド・列挙型の名前と並びは COM3D2.5 の `PostEffects_Dummy.GlobalFog`・`ColorCorrectionMode` と `Assembly-UnityScript-firstpass` の `SunShafts`・`Crease`・`SunShaftsResolution`・`ShaftsScreenBlendMode` で確かめた。`GlobalFog.FogMode` は partial の `GlobalFog.FogMode.cs` に、`SunShafts` の列挙型は `SunShaftsEnums.cs` に置いてテストへリンクした
- 2026-11-29 / 計画 3 Task 5 / `imageeffects` の `Hidden/GlobalFog` は、Unity 5 以降の形（`_HeightParams`・`_DistanceParams`・`_SceneFogMode`・`_SceneFogParams`、3 パス）だった。COM3D2 版の `FogMode` 4 種はこう当てた: `Distance` → 距離だけのパス、`AbsoluteY` → 高さだけ、`AbsoluteYAndDistance`・`RelativeYAndDistance` → 両方（`Relative` はフォグ面をカメラの高さ + `height` に置く）。密度は指数フォグで `globalDensity × 0.01`（1 m あたり）、高さの密度は `1 / heightScale`、`startDistance` は距離の始まり。空（遠端）にも掛ける。COM3D2 版と見た目がどこまで合うかは比べられていない
- 2026-11-29 / 計画 3 Task 5 / `Hidden/GlobalFog` はフォグの色を組み込みの `unity_FogColor` から読み、マテリアルの値は効かなかった（実機で `_FogColor`・`unity_FogColor` をマテリアルに入れても変わらず、グローバルだけが効いた）。描画の間だけグローバルを `globalFogColor` に差し替え、finally で戻す。全 OFF 後にグローバルが `RenderSettings.fogColor` と同じに戻っていることを確かめた。`[ImageEffectOpaque]` で不透明直後の段に置き、透けたプレイヤーには掛からない
- 2026-11-29 / 計画 3 Task 5 / `Hidden/SunShaftsComposite` も Unity 5 以降の形（`_SunThreshold` を持つ）で、COM3D2 版の `useSkyBoxAlpha` に当たる値が無い。`_SunThreshold = 1 - useSkyBoxAlpha`（灰色）として渡し、大きいほど暗い空も光芒の元になるようにした。`depthInput` は常に `Depth`。`useDepthTexture = true` は深度で遠端（空）だけを元にし、`false` は参照元どおり `GL.ClearWithSkybox` で描いた空の色と画面の色が近い画素を元にする（URP でも描け、光芒の出方が変わった）。4 通り（深度の ON/OFF × `useSkyBoxAlpha` 0.75 / 1）で光芒の出方が変わることを確かめた
- 2026-11-29 / 計画 3 Task 5 / `SunShaftsController` のメインライトは CRC の `GameMain.MainLight`（static、`LightMain`。`MainDirectionalLight`）にした。無効なら `RenderSettings.sun`、それも無ければ参照元どおり `sunPosX/Y/Z` の固定位置（計画の「カメラの前方上」ではなく、参照元の手動位置と同じ扱いにした）。今のセーブの朝の太陽はカメラの後ろにあり、ビューポートの z が負なので光芒を出さない（参照元と同じ）
- 2026-11-29 / 計画 3 Task 5 / `ColorCorrectionCurvesController` の「深度補正中は selective のシェーダー欄に curves のシェーダーを入れる」回避策は外し、各欄にバンドルの 3 シェーダーを入れた。深度補正と選択的色補正が両方 true のときは、エフェクト側でも深度補正を優先する（実機で、両方 ON にすると選択的色補正が消えることを確かめた）。`mode` は描画に使わない（旧 Standard Assets と同じ）
- 2026-11-29 / 計画 3 Task 5 / x-i で値を極端にした場合: `crease.intensity = 100` は画面が黒くなる（段差の差に 100 倍が掛かるため。`softness` は 0〜8、`radialBlurIterations` は 1〜4 に丸めている）。`colorCorrectionCurves.saturation = 100` と最大のフォグを重ねると画面中央に十字の境目が見えた。普通の値では出ない
- 2026-11-29 / 計画 3 Task 6 / `DepthOfFieldScatter` は `src/StandardAssets/` に自前で書いた。COM3D2 版の既定値 `aperture = 11.5` から、旧 Standard Assets の Unity 4 の形（`_CurveParams.z = aperture / 10`）として書いた。列挙型は `[XmlType("DofBlurType")]`・`[XmlType("DofBlurSampleCount")]`（`BlurFx.BlurType` と XML 型名が衝突するため）。使うパスと値は `docs/crc-porting-notes.md` の表のとおり
- 2026-11-29 / 計画 3 Task 6 / CoC は色のアルファに書くが、CRC のカメラの色（`RGB111110Float`）はアルファを持たない。入力を `ARGBHalf` の一時 RT へ写してから、その RT で CoC を書き、ぼかし・合成する
- 2026-11-29 / 計画 3 Task 6 / DX11 のボケは実機で作れた（`supportsComputeShaders = true`、`graphicsShaderLevel = 50`）。`ComputeBuffer`（Append、90000 粒 × 28 バイト）と間接描画の引数は DX11 で初めて描くときに作り、`OnDisable` で解放する。ON/OFF 21 回で毎回解放されていた（OFF 後に `IsValid()` が false）。ボケ画像が無いとシェーダー既定の白で四角い粒になる（参照元と同じ）
- 2026-11-29 / 計画 3 Task 6 / ボケ画像のパスは `UserDataPath`（プラグインのフォルダ）からの相対。同梱画像は `PostEffects/Images/Bokeh/HexShape.png` と書く
- 2026-11-29 / 計画 3 Task 7 / code-review の取り込み（機能面 6 件）: (1) 色補正カーブの適用済みキャッシュに適用先コンポーネントを含めた（カメラが替わると新しいコンポーネントが直線カーブのままだった。実機でコンポーネントを作り直し、カーブが入ることを確かめた）(2) `cinematicDepthOfField` のピント範囲に最小幅 0.1 m を設けた（GUI で近景と遠景の境界を同じにし減衰を 0 にすると 0 / 0 で NaN。参照元由来だが GUI で届く）(3) 深度法線の RT を `RenderTextureReadWrite.Linear` にした（CRC は Gamma なので今は差が出ないが、Linear 色空間で深度の精度が崩れる）(4) `cinematicDepthOfField` の一時 RT の返却と UAV の解除を finally にした (5)(6) `bokeh` の一時 RT を finally で返し、入力 RT の `filterMode` を戻す（描画ホストは同じ RT を次のエフェクトの入力に使い回す）
- 2026-11-29 / 計画 3 Task 7 / code-review の取り込み（可読性 6 件）: 実装と食い違うコメント（不透明直後のイベント値の理由、色補正のシェーダー欄の取り合い、フィルミックボケの六角形）を直し、手順を述べる関数内コメントを消した。色補正の復元時の「カーブが欠けていたら焼かない」ガードは、自前の `UpdateParameters` が null を直線として扱うので外した
- 2026-11-29 / 計画 3 Task 7 / `LegacyEffectHost.debugForceOpaqueInput`・`debugForcePostInput` と `LegacyEffectPass.debugProbe` は残す。internal で、既定（None・null）のときは描画にも入力要求にも影響しない。計画 3 の実機確認（深度の符号化・シェーダーの数値確認）で使い、計画 4 以降の確かめにも要る
- 2026-11-29 / 計画 4 計画作成 / 計画 3 の Task 表は計画 3 の計画書と git log（c67fff7〜43b751f）に残っているので、台帳の Task 表は計画 4 のものに置き換えた
- 2026-11-29 / 計画 4 計画作成 / 設計書 5.3(3) の「同じ CommandBuffer を対応する RenderPassEvent のパスから実行する」は、Hub の段コンポーネント（`[ImageEffectOpaque]` の有無で 2 種）から即時 `Graphics.Blit` する形に読み替えた。計画 1〜3 の描画ホストと同じ経路で、深度入力の申告・故障扱い・並び順をそのまま使える。CommandBuffer を残すと、描画ホストと別の経路で深度入力と有効判定を持つことになる
- 2026-11-29 / 計画 4 計画作成 / plan-review（codex-review）の 8 件はすべて取り込んだ（資源の解放経路、純粋部分の別ファイル化、段の故障の解除、カメラ差し替え、DEBUG_VIEW を active なモデルからだけ集める、未対応マスクを GPU へは 0 で渡す、上限超えを有効データ数で 1 回だけ警告、往復テストの全フィールド比較とコピー/ペースト・GUI の確かめ方）
- 2026-11-29 / 計画 4 Task 1 / Hub の頭部マスク（黒）は `Shader.SetGlobalTexture` ではなく PostEffect マテリアルの `SetTexture` で渡す。グローバルを書くと、ほかのシェーダーの `_HeadMaskTex` まで黒で上書きし続けることになる
- 2026-11-29 / 計画 4 Task 1 / Hub のマテリアルは段ごとに最初の `Render` で作り、読込に失敗した段は資源を返すまで読み直さない（null を控える）。毎フレームのバンドル検索とエラーログを避けるため
- 2026-11-29 / 計画 4 Task 1 / CRC はセーブの読み直しでメインカメラを差し替えない（`GetInstanceID` が同じで、Hub も同じものが残る）。カメラ差し替えの確かめは、Hub だけを `DestroyImmediate` → `PrepareAll()` で作り直す方法（x-m(2)）で代える
- 2026-11-29 / 計画 4 Task 1 / Hub 系コントローラーの `Restore` は Hub を新しく付けない（`PostEffectHub.Find`）。`Apply` と `Prepare` だけが `GetOrAdd` を使う
- 2026-11-29 / 計画 4 Task 2 / リムライトの既定は「キャラのみ（maskMode 2）・顔にかけない」だが、計画 5 でマスクを作るまでは画面全体に掛かる（計画 4 の Global Constraints の方針）。既定のまま有効にすると、部屋の壁や床の縁まで光る。計画 5 でキャラマスクが使えるようになれば、保存値のまま参照元と同じ見た目に戻る
- 2026-11-29 / 計画 4 Task 2 / `RimlightEffectModel.needsHeadMask` は基底の仮想プロパティではなく、モデル側の公開プロパティとして残した（Task 1 で基底から外した。計画 5 で Hub が頭部マスクを作るときに基底へ戻す）
- 2026-11-29 / 計画 4 Task 3 / code-review の取り込み（機能面）: (1) 法線を作れなかったフレームに、描画ホストが Hub の不透明直後の段を丸ごと飛ばし、法線の要らない距離フォグまで消えていた。段コンポーネントを `INormalsOptionalConsumer` にして描画ホストに飛ばさせず、Hub が `DepthNormalsSupplier.IsSupplied` を見て法線の要るモデル（リムライト）だけを外す (2) 故障の解除を「段が無効→有効」から「モデルが無効→有効」（`ActivationEdges`）に変えた。距離フォグが段を有効に保っている間は、リムライトの OFF→ON で故障が解けなかった (3) 判定（`HubStageInput.CanDraw`・`ActivationEdges`）を純粋なクラスに切り出してテストを 2 件足した
- 2026-11-29 / 計画 4 Task 3 / code-review の却下: 「Hub とモデルの資源解放・有効データ選別の分岐もテストする」の残り。ComputeBuffer と Material は Unity の実行環境が要り、テストプロジェクトでは作れない。Task 1・2 と Task 3 の実機確認（x-d の IsValid・資源数、x-k の件数）で代えた
- 2026-11-29 / 計画 4 Task 3 / code-review の取り込み（可読性）: Hub の処理を言い直していたコメント 2 行を消した
- 2026-11-29 / 計画 5 の計画 / plan-review は 2 回。1 回目は「再設計が必要」（キャラの範囲の食い違い、輪郭マスクと光の筋の錐台に深度が無い）で、M1〜M3・I1〜I13 をすべて取り込んで書き直した。2 回目は「軽微な修正後に承認」で、N-M1（ライト視点の深度の near/far の渡し方）・N-I1〜N-I8 をすべて取り込んだ。却下は無し
- 2026-11-29 / 計画 5 の計画 / 計画を書く前の実機調査: CRC のレイヤーは Charactor=6・Face=10。メイドの本体・顔・髪とプレイヤーの透けたシルエットはすべて 6。キャラのシェーダーは `MyURP/MyURPShader`・`MyURPOutlineShader`（後者は `Outline` パスを持つ）。`TBody.SlotID` と `GetSlot` は COM3D2.5 とほぼ同じ。今のスロット 0 ではメイドがカメラに映らない（メニューに「フィールド撮影モード」がある）。調査中にゲームのメニューが開いた（原因は未確認。保存には触れていない）
- 2026-11-29 / 計画 5 Task 1 / キャラマスクの `ShaderTagId` は `UniversalForward` だけにする（キャラの本体を 1 回ずつ描け、輪郭の殻は入らない。参照元の置換シェーダーも本体だけを塗っていた）
- 2026-11-29 / 計画 5 Task 1 / メイドが画面に映る場面を eval で作れなかった。Task 2〜6 のマスクの確認は、レイヤー 6 の透けたプレイヤーで行う（キャラの範囲は「レイヤー 6・10 の全員」なので、プレイヤーでマスクの経路は確かめられる）。メイドに固有の確認（頭部マスクの顔・髪、`maidHide` で消えること、前髪・顔の半透明のサブメッシュ）は、ユーザーにメイドが映るセーブを用意してもらうまで「途中」にする
- 2026-11-29 / 計画 5 Task 1 / ゲームはプレイヤーの近くに居ないメイドを `forceRenderingOff` で隠している。`maidHide` の `OverrideTracker` は、`Apply` のときに今の値が自分の書いた値（true）と違えば、ゲームが書き換えたとみなして「元の値」をその値で更新する（ゲームがメイドを表示に戻したことを取りこぼさない）。ゲームが ON の間に true を書いた場合は区別できず、OFF の後に表示へ戻ることがある（その場所に居ないメイドなので画面にはまず映らない）。Task 7 のテストに `Apply_ObservedChange_UpdatesOriginal` を足す
- 2026-11-29 / 計画 5 Task 1 / CRC の `DrawTransparentOutline` は半透明のキューの材質の輪郭も描くので、Task 8 の `SupportsOutline` から参照元の `renderQueue <= GeometryLast` の制限を外す
- 2026-11-29 / 計画 5 Task 1 / `lightshafts/depth` は描く間だけ `_ProjectionParams` をライトの値にすれば使える（新しい深度シェーダーは書かない）。`colorfilter` には元のマテリアルの `_Color` を `MaterialPropertyBlock` で渡す
- 2026-11-29 / 計画 5 Task 1 / 調査の操作は、メイド 1 人の `forceRenderingOff` を一時的に外す（戻した）、カメラを描画前のフックで置き直す（外した）まで行った。計画の「キャラの位置や SetActive は変えない」は守った。前回の回で開いたメニューは、ゲームの再起動で閉じた
- 2026-11-29 / 計画 5 Task 2 / スロット 0 は一人称（`CrcMove.FPSCamera`）で、プレイヤーの体も `forceRenderingOff` で隠れていて、レイヤー 6 に映る物が無かった。マスクの確認は、カメラの前に一時的に置いた箱（レイヤー 6 にプレイヤーの透けたマテリアル（キュー 3990）、レイヤー 6 にメイドの不透明のマテリアル（2450）、レイヤー 0 に遮蔽物）で行い、終わったら消した。マスクは箱の位置だけ白、上下は画面と一致、1280×720 にすると RT も作り直されて位置が合った
- 2026-11-29 / 計画 5 Task 2 / 遮蔽物の描画の `ShaderTagId` は `UniversalForward`・`UniversalForwardOnly`・`SRPDefaultUnlit`（背景はキャラ用シェーダー以外もありうるため）。キャラの白塗りは裁定どおり `UniversalForward` だけ。`Standard` シェーダーの物は URP が描かないので遮蔽物にも入らない
- 2026-11-29 / 計画 5 Task 2 / 2-q: `includeOccluders` が true だと遮蔽物の後ろのキャラはマスクから抜け、false だと遮蔽物越しでも白。どちらもメインカメラのカリング結果を使うので、オクルージョンカリングで落ちたキャラは false でも入らない
- 2026-11-29 / 計画 5 Task 5 / キャラマスクは上書きマテリアルで描くので、元のマテリアルの透明部分（アルファで抜いた髪の隙間や布の穴）もキャラとして白になる。参照元の置換シェーダー（`RenderWithShader(maskShader, "")`）も同じく抜きを見ないので、そのままにする
- 2026-11-29 / 計画 5 Task 6 / 頭部マスクの投影は `GL.GetGPUProjectionMatrix(…, false)`。true では読み戻した頭部マスクが画面と上下逆になり、false で一致した。実機の確認は配備済みの DLL の値を eval で false にして行い、既定値を false に変えた後の DLL は配備していない（次に配備する Task の実機確認で一緒に見る）
- 2026-11-29 / 計画 5 Task 7 / `maidHide` は参照元のカメラの `cullingMask` ではなく、女性キャラ（`!boMAN`）の Renderer の `forceRenderingOff` で隠す。CRC ではプレイヤーも Charactor レイヤーに居て、`cullingMask` では一緒に消えるため。影も消える（参照元の `cullingMask` も影を消していた）
- 2026-11-29 / 計画 5 Task 7 / テスト件数は計画の 92 ではなく 93。計画 5 Task 1 の裁定で `Apply_ObservedChange_UpdatesOriginal` を足したため
- 2026-11-29 / 計画 5 Task 8 / `CommandBuffer.SetViewProjectionMatrices` には `camera.projectionMatrix` をそのまま渡す。`GL.GetGPUProjectionMatrix` を通すと GPU 向けの変換が二重になり、深度の比較が逆になる（手前の物を奥の物が上書きした）。上下は渡し方によらず画面と一致した。Task 6 の頭部マスクも同じ誤りで、髪が手前の画素に顔の R が残っていたので直した（直した後、手前の髪の範囲は G だけになった）。Task 6 の裁定「投影は false」はこれで置き換える
- 2026-11-29 / 計画 5 Task 8 / CRC の輪郭パス（`MyURPOutlineShader` の `Outline`）は、深度を写した RT へ描くと本体の内側が消え、縁の線だけが残る。参照元の `renderQueue <= GeometryLast` の制限は Task 1 の裁定どおり外し、輪郭パスがあり `_OutlineWidth > 0` の材質を描く。シェーダー名では絞らない
- 2026-11-29 / 計画 5 Task 8 / `outlineColor` の登録位置は、計画の「`kuwahara` の後」ではなく参照元の配列どおり `edgeDetect` の後（計画に「位置は参照元の配列から写す」とあるため）。テスト件数は Task 7 で 1 件増えたため 94
- 2026-11-29 / 計画 5 Task 9 / ライト視点の深度は参照元の `lightshafts/depth` ではなく、新しく書いた `LightShaftsDepthUrp`（`crcposteffects`）で描く。参照元のシェーダーは深度でクリップしないので、正射影（平行光源）では光源の後ろにある部屋のメッシュ（天井を含む 1 つの大きな Renderer）が手前に貼り付き、シャドウマップ全体が -1 になって筋が消えた（実機で、光源の 1 m 後ろの箱が -0.335 で書かれた）。新しいシェーダーは光源からの距離 / far を書き、near より手前と far より奥を捨てる。`_ProjectionParams` の差し替えは要らなくなった。描く Renderer は光源の視錐台と境界箱で間引く（色フィルターの参照元シェーダーにも同じ問題があるため）
- 2026-11-29 / 計画 5 Task 9 / テスト件数は計画の 95 ではなく 96（Task 7 で 1 件増えたため）
- 2026-11-29 / 計画 5 Task 10 / code-review で取り込んだもの: 光源の GameObject を作り直したときに減衰カーブとシャドウマップの判定をやり直す、`OverrideTracker` の `Apply` を対象を引数に取る形にしてラムダを毎フレーム作らない、壊れた Renderer の記録を捨てる `Prune` を足して maidHide から 300 フレームごとに呼ぶ（テスト `Prune_DropsDeadKeys_KeepsAliveOriginals` で 97 件）、maidHide の行リセットで ON を保つ、`sharedMaterials` を `GetSharedMaterials` と使い回しの List に替える（光の筋・頭部マスク・輪郭）、光の筋のカメラの視錐台の平面と錐台の頂点を使い回す、元の材質が壊れた色フィルター用の複製を捨てる、`_ZTest` を `CompareFunction` で書く、手順の説明だけのコメントを消し `CharacterMask` の要約を縮める
- 2026-11-29 / 計画 6 Task 6 / テスト件数は計画の 110 ではなく 120（Task 2・3 の差分に加え、code-review で 6 件足したため）
- 2026-11-29 / 計画 6 Task 6 / code-review で取り込んだもの: SceneCapture の数値で NaN・Infinity を読めない値として扱う、`BloomDef/quality`・`DepthOfFieldDef/blurType` は 0・1 以外を読めない値として扱う（どちらも未対応の項目として警告し既定値を保つ。テスト 6 件）、`GameEffectSuppressor.Sync` の毎フレームのラムダの割り当てとインターフェイス越しの列挙をやめる、`custom` の戻り値の契約を宣言に書く、`SceneCaptureImporter` の要約から実装の説明を外す、`GameEffectController.ResetSetting` の関数内コメントを宣言の要約へ移す。見送ったもの: 対応表の内部の名前を `nameof` にする指摘（LOW）は、表全体を書き換えることになり計画 6 の範囲外で、参照元と同じ文字列のままの方が見比べやすいため
- 2026-11-29 / 計画 6 Task 3 / テスト件数は計画の 110 ではなく 114（Task 2 で 4 件多かったため。Task 3 の追加は計画どおり 7 件）。取り込みの行はプリセット画面の保存の行の下に置き、フォルダの XML をコンボボックスで選んで「取り込む」、「更新」で一覧を読み直す（一覧は毎フレームではなく、最初に開いたときと「更新」のときだけ読む）。参照元の `SceneCaptureImporter` は表の中身を変えず、関数内のコメントを規約の形に直した
- 2026-11-29 / 計画 6 Task 2 / テスト件数は計画の 103 ではなく 107。`ShouldSuppress_RequiresControllerAndItem` を 4 件の `[Theory]` で書いたため（計画は 1 件と数えていた）
- 2026-11-29 / 計画 6 Task 2 / 「ゲーム標準のブルームを無効化」のトグルは `gameEffect` の画面だけに出す。計画の Interfaces は「ブルームの画面と両方」としていたが、参照元もブルームの画面には出しておらず（`BloomController` に `DrawToggle` が無い）、参照元の GUI に合わせた。`canDisableGameEffect` の仕組みは使わず、`GameEffectController` が設定を直接読む（CRC ではプラグインのブルームとゲームのブルームが別物で、コントローラーを通す理由が無いため）
- 2026-11-29 / 計画 6 Task 2 / `gameEffect` の登録位置は参照元どおり Other の先頭（`motionBlur` の前）。`OverrideTracker` に、記録の一部を元へ戻して外す `Release` を足した
- 2026-11-29 / 計画 6 Task 1 / 内蔵エフェクトの止め方は計画どおり（実行時のインスタンスの `SetActive`・`Bloom.active`）で食い違いは無い。`bloom.gameEffectDisabled` の対象は `URPBloomEffect` 2 つ（`BloomEffect`・`EmissiveBloomEffect`）と Volume の `Bloom`。型名で探し、名前では探さない（2 つの `URPBloomEffect` をまとめて扱うため）。調べるときにゲームの `Assembly-CSharp` を逆コンパイルしてスクラッチに置いたが、読んだのは書き込む場面の型名・メソッド名だけで、ソースには取り込まない
- 2026-11-29 / 計画 6 の計画 / plan-review は 1 回（軽微な修正後に承認）。M1（止めている間のゲームの同じ値の書き込みは区別できない）は既知の制約として契約とテストに書き、I1〜I9 もすべて取り込んだ。却下は無し
- 2026-11-29 / 計画 5 Task 10 / code-review で見送ったもの: (1) maidHide を ON のまま読み直すとゲームが隠したメイドまで OFF で表示される件は、直し方を「ユーザーの判断待ち」で決めてもらう（記録済み）。(2) 半透明のキューのキャラ材質の輪郭は、本体の深度が無いので内側まで塗るおそれがある件は、メイドが映るまで確かめられない。8-m の前髪・顔の確認（判断待ち）で一緒に見る。内側が塗られたら、参照元どおり不透明のキューだけに戻す。(3) 色フィルター用の複製は、元の材質が生きていて使われなくなった分は残す（材質の数で頭打ちになり、OFF で全部消える）
- 2026-11-30 / 計画外の追加（フォグとホワイトバランスを時間帯に合わせる、`docs/superpowers/plans/2026-11-30-time-of-day-fog-whitebalance.md`）/ スタイリッシュフォグの色の指定に「空に合わせる」、ホワイトバランスに「時間帯で変える」を足した。実機（スロット 0、12・16.5・17.5・22・2 時）でフォグ色が `RenderSettings.fogColor` と、色温度が重みから計算した値と一致した。時刻を早送りした負荷はフレーム時間に差が無く（16.67 ms）、GC は 16 秒で 1 回（グラデーションは 20 秒で 0 回）だったので、焼き直しの配列は使い回さない。ユーザーの「製品版風」は昼 0・朝夕 12・夜 −8 にした（最初の朝夕 20・夜 −15 はユーザーが強すぎると判断）。夜はほぼ黒のフォグが遠くの街灯や窓の明かりを沈めたので、「空に合わせる」に夜の濃さの倍率を足し、製品版風は 0.3 にした（22 時の画面で、遠くの建物の明るさがフォグなし 51.7・倍率 1 で 28.2・0.3 で 45.3）
- 2026-11-30 / 計画外の追加（GitHub Release 用のスクリプト、`D:\CRC 3D 3\work\docs\superpowers\plans\2026-11-30-github-release-scripts.md`）/ `bump-version.bat`・`release.bat`・`deploy.bat` を足した。実体は `tools/release/` にあり、他の CRC プラグインと同じ内容で、違いは `config.ps1` だけ。バージョンは `src/PluginInfo.cs` と csproj の `<Version>` の両方を上げる（csproj を `0.1.0.0` に揃えた）。`release.bat` のテストは 156 件で、台帳の 143 件は計画 6 の後の追加（カーソル表示・時間帯のフォグとホワイトバランス）で増えた分が反映されていなかったので直した。2026-11-30 にユーザーの指示で v0.1.0.0 を GitHub Releases に公開した
- 2026-11-30 / ユーザーの判断（判断待ちから移した）/ 同梱シェーダーバンドル `imageeffects`・`filmic` は、参照元と同じく同梱して配布する。作者が同じで、参照元がすでに同じ形で GitHub Releases に出しているため。v0.1.0.0 はこの形で公開済み
- 2026-11-30 / ユーザーの判断（判断待ちから移した）/ README に「規約」の節を足し、参照元の KISS の MOD 規約を対象の製品名を CRC 3D 3 に替えて載せた。PR 先と問い合わせ先も参照元に合わせた
- 2026-11-30 / 計画外の修正（キャラ除外マスクにフィールドのモブを含める）/ ユーザーの指摘「環境遮蔽がモブにも反映される」への対応。モブは BackGround レイヤーにいて、レイヤーだけを見るマスクから漏れていた。`CharacterMaskPass` で、キャラ用レイヤー以外かつ renderingLayerMask に 8（ゲームが Maid と NpcController の全レンダラーに立てる bit）を持つ不透明のレンダラーも白で描くようにした。マスクは共有なので、環境遮蔽以外の「キャラに適用しない」にも効く。輪郭の色にじみ（`OutlineColorEffect.IsDrawable`）はレイヤーで判定したままで、モブには効かない。実機（DLL 2330ce3e…、スロット 0）: カメラを男性モブの前に置いてマスク RT を読むとモブの形が白く、背景は黒。強度 3 で「キャラに適用しない」をオフにするとモブの顔・髪の下・服のしわが暗くなり、オンで消えた。プラグイン由来の例外は無し。テスト 156 件。code-review は両側とも codex-review で APPROVE（指摘 0 件）
- 2026-11-30 / 計画外の修正（Alt+P でゲームの P も反応する）/ ユーザーの指摘「Alt+P 押したときに、ゲーム内の P が反応してしまう」への対応。ゲームは `CRC.InputManager.GetKeyDown(VirtualKeyCode.OpenStatusUI)` で修飾キーを見ずに P を読んでいた。`GameHotkeyGuard` が `InputManager` の `GetKey`・`GetKeyDown`・`GetKeyUp` に Harmony の prefix を当て、プラグインのキー設定と同じキー・同じ修飾キーが押されている間だけ false を返す（Alt 無しの P は届く）。パッチに失敗したら外して遮断なしで動く。同じ修正を CRC3D3.FieldTweaks（Alt+M と地図）にも入れた。テスト 162 件（6 件追加）。実機（DLL 4122d478…、スロット 0）: 3 メソッドに両プラグインの prefix が並ぶ。Alt を押していない状態の Alt+P 設定では止めず、設定を一時的に P にするとステータス画面だけ止まり地図は止まらない（戻した）。呼び出し元がパッチ済みメソッドを通ることを計測用の postfix で確認（後で外した）。プラグイン由来のログ無し。実際に Alt+P を押す確認は、合成入力が届かないのでユーザーの手で。code-review（両側とも codex-review）: 機能面 APPROVE WITH COMMENTS（MID 1: パッチ失敗で初期化が止まる → 取り込み）、可読性 APPROVE。FieldTweaks 側のレビューの LOW 2 件（修飾キーを読む前にキーを比べる・失敗フラグの名前）もこちらに合わせた
- 2026-11-30 / 計画外の追加（環境遮蔽の「水に適用しない」、`docs/superpowers/plans/2026-11-30-ao-exclude-water.md`）/ ユーザーの指摘「AO が噴水の水にも反映される」への対応。噴水の水しぶき（`ParticleWater_*`）はキュー 2450 で深度を書くため AO が掛かっていた。名前に water を含みキュー 2000〜2500 の材質を、要求のある間だけキュー 2499 に移して印にし、`WaterMaskPass` がカリング結果から `overrideShader`（元の材質のアルファで抜く）で描き、カメラの深度と一致した画素だけをマスクにして遮蔽 RT から消す。要求が 2 フレーム途絶えたら、カメラの描画開始時の `WaterMask.Tick` でキューを戻す。ユーザーが FieldTweaks で水の深度を切る案と比べ、今の実装で仕上げると決めた（深度を切るとスカイボックスに塗られ、半透明キューへ移すとフォグや被写界深度が水を素通りするため）。`pluginEnabled=false` でも AO の描画は続くので、キューは移したまま（AO のコンポーネントを止めると戻る）。テスト 180 件（18 件追加）。実機（スロット 0、広場の噴水前、06:09）: マスクは水しぶきの形どおりで奥の地面は入らない。強度 4 で「水に適用しない」OFF だと水しぶきが灰色の塊、ON で消える。OFF・AO の OFF・AO のコンポーネントの停止（LateUpdate を止めた状態）で `ParticleWater_Jet` 2450・`crc_ShootingRangeGarden_Water_UVScroll` 2000 に戻り、ON で即座に 2499。新しく作った水の材質も 2 秒以内に 2499、キュー 3000 の水は変わらない。プラグイン由来のログ無し。水しぶきの根元の地面に薄い AO の縁が残る（深度を消すわけではないため）。キャラと水の両方を消す確認は、画面にキャラがいなかったのでしていない。code-review（両側とも codex-review）: 機能面 APPROVE WITH COMMENTS（MID 1: 印の付いた材質の複製が 2499 を引き継ぐと戻せない → 取り込み。複製元の元の値を、末尾の (Instance)・(Clone)・連番を除いた名前で引き取る。テスト 185 件）、可読性 APPROVE WITH COMMENTS（MID 1: シェーダーの許容差に名前 → 取り込み、LOW 1: 設定の説明を summary に → 取り込み）。作り直したバンドルで実機のマスクを再確認（約 99m 先の噴水も拾う）
- 2026-11-30 / 計画外の修正（ブルームのキャラと背景の分離でキャラが白飛びする）/ ユーザーの指摘と要望「背景の光がキャラの上に重なるのをやめたい」への対応。分離描画は 2 つの結果を参照元の SeparatedBloom pass 1 で単純加算していて、キャラの画素に背景のブルームが加算で乗っていた（Screen 合成のブルームでも加算）。自前の `separatedbloomcompositeurp` で、キャラの画素はキャラ側の結果だけ、背景の画素は背景側の結果にキャラから外への光を本体と同じ合成（Screen なら background + characters * (1 - saturate(background))、それ以外は和）で重ねる。Screen かどうかは各 controller の `UsesScreenBlend`（Bloom は HDR でなく Screen 設定のとき、Filmic は blendMode が Screen のとき、Cinematic は false）。実機（スロット 0、受付のメイド、Bloom Screen 強度 2.14）: 分離 ON で背景のブルームを ON/OFF してもキャラの見た目が変わらず、分離 OFF ではキャラが白っぽい。プラグイン由来のエラー無し。テスト 185 件。code-review（両側とも codex-review）: 機能面 APPROVE WITH COMMENTS（MID 1: Filmic の Screen 以外のモードを加算で扱う → 見送り。従来の合成も加算で悪化ではなく、各モードの式は未確認）、可読性 APPROVE WITH COMMENTS（MID 1: シェーダーのコメントの理由 → 取り込み）
- 2026-12-02 / 計画外の修正（ロード中に「キャラ・背景ブルームのマスクまたはシェーダーが利用できません」が出る）/ 本体更新後のログ調査で見つかった。URP 14 の `RenderSingleCamera` はカリングに失敗すると早期 return し、レンダラーの `m_ActiveRenderPassQueue` を空にしない（同梱の URP DLL を逆コンパイルして確認）。`LegacyEffectHost` が積んだマスク・エフェクトのパスが、同じレンダラーで次に描かれる別カメラ（または翌フレームの同じカメラで 2 回目）で実行され、マスクが別カメラ向けに記録されて分離ブルームが誤ったエラーを出していた。`EnqueueTicket` で積んだときのカメラとフレームを記録し、3 つのパスの `Execute` はその描画で 1 回だけ動く。分離ブルームのエラー文言をシェーダー不可とマスク未描画で分けた。実機（DLL b5384a31…、スロット 3）: メインカメラの rect を 1 フレーム 0 にしてカリングを失敗させ一時カメラを描く実験で、修正前は一時カメラでマスクが記録され分離ブルームがマスク無しで呼ばれてエラーが出た。修正後は一時カメラでのマスク記録 0・マスク無しの呼び出し 0（正常 253）・プラグイン由来のエラー 0。テスト 189 件（5 件追加）。code-review（両側とも codex-review）: 機能面 APPROVE WITH COMMENTS（LOW 1: 番兵値 `int.MinValue` のフレームで繰り返し消費できる → bool で持つよう取り込み）、可読性 APPROVE

- 2026-12-03 / 計画外の追加（環境遮蔽の手法に CORTAO、`docs/superpowers/plans/2026-12-03-cortao.md`）/ ユーザーの依頼「PostEffects の AO に CORTAO を追加して」。https://github.com/theagentd/CORTAO （MIT、v1.0.3）の 3 パスを compute shader `CortaoAO`（`crcposteffects`）にし、出力の遮蔽量を既存のマスク消し込みと Kino の合成パスに渡す。D3D11 なので README の SM6.7 回避策（RFloat + asuint、R16_UNORM のテーブルを DLL に埋め込み、整数の Gather/SampleLevel は範囲外 0 の Load）。設定 `method`（既定 Kino）と `cortao*` を足した。Kino の合成パスは `out = src * lerp(1, 遮蔽色, R)` と実測（遮蔽色が黒なら CORTAO の可視率がそのまま掛かる）。実機（スロット 3、ロビー、1920x1080、RTX 5080）: 遮蔽が壁と天井の角・棚の周り・テーブルの下に出て反転なし、キャラ除外が効く。品質 7 段階すべて例外なし。3 パスの 1 回あたり 0.13ms（4）・0.19ms（12）・0.37ms（32）（30 回流して読み戻しで待った計測）。低品質ほど平面に粒が残る（時間方向のフィルタが無いため。Ultra でほぼ消える）。1600x900 へのリサイズで作り直し。カーネル ID を壊して例外を起こすと警告 1 回で Kino に落ち、AO の OFF→ON の後も CORTAO を試さない。Kino の見た目は変更前と画素比較で差 306 画素（動く人物の範囲）。テスト 208 件（19 件追加）。code-review（両側とも codex-review）: 機能面 REQUEST CHANGES（MID 2: 失敗ラッチがインスタンス単位・初期化が例外境界の外、LOW 2: 途中失敗時の後始末・毎フレームのカーネル検索 → すべて取り込み、実機で再確認）、可読性 APPROVE WITH COMMENTS（コメントの形式 7 件 → すべて取り込み）。利用者向けの説明は `CRC3D3.Docs` の `docs/plugins/post-effects.md` に足した

- 2026-12-03 / 計画外の修正（鏡が見えているとエフェクトが全部効かない）/ ユーザーの指摘「現在のゲーム画面で AO が効いていない」への対応。ゲームの鏡（`Mirror_2DandOculus`）は `OnEnable` で `beginCameraRendering` を購読し、メインカメラの描画開始時に同じ URP レンダラーで `RenderSingleCamera` を回す。プラグインの購読は起動時で先なので、積んだパスが鏡の描画で消費され（券のカメラ不一致で何もせず抜ける）、メインカメラの描画では空だった。Harmony で `ScriptableRenderer.Execute` を記録し、鏡のカメラ → CameraMain の順に同じレンダラーが回り、券が消費されないことを確認。毎フレームの `beginContextRendering` で `beginCameraRendering` の購読を付け直して最後尾に置く。実機（スロット 3）: 同じ割り込みを疑似的に毎フレーム起こして `ObscuranceEffect.OnRenderImage` が 30 フレームで 29 回、付け直しを止めると 0 回。ユーザーの見ていた場面（エレベーター前の鏡の方向）で付け直すと AO が出た。テスト 208 件。code-review（両側とも codex-review）: 機能面・可読性とも APPROVE（指摘 0 件）

- 2026-12-03 / ユーザーの指示（環境遮蔽の既定値）/ 「カラーモードの既定値 ON、手法の既定値 CORTAO」。`ObscuranceSetting` と `ObscuranceEffect` の既定値を変えた。`method` を持たないプリセット（同梱の「サンプルCRC」、今日より前に保存したもの、SceneCapture の取り込み）は CORTAO で読まれる。`colorMode` は従来のプリセットに明記されているので変わらない。合成パス 8 番を一様な遮蔽量で測ると、3 色とも灰色・混合 0（既定）ではオフ（6 番）と同じ値（0.500・0.375・0.250）。実機（スロット 3）: 環境遮蔽のリセットで CORTAO・カラーモード ON になり、プラグイン由来の警告なし。テスト 208 件

- 2026-12-04 / URP の機能を使った画質向上 Unit 1 / 「URP の法線が使えるか」は `Shader.GetGlobalTexture("_CameraNormalsTexture") != null` で見る。URP は毎フレーム設定し直すので、法線プリパスが走らないフレームに古い RT が残る場合は見分けられないが、`Urp` のときは `ScriptableRenderPassInput.Normal` を頼むのでプリパスは走る
- 2026-12-04 / URP の機能を使った画質向上 Unit 1 / 「法線の作り方」は描画ホストのパス（`LegacyEffectPass.SetRequestedInput`）が 1 回だけ `Config` を読み、`useUrpNormals` として `DepthNormalsSupplier.Supply` へ渡す。入力の要求とシェーダーの切り替えが別々に設定を読んで食い違わないようにするため
- 2026-12-04 / URP の機能を使った画質向上 Unit 1 / 1-a の「斜めに見下ろした向き」では天井が映らないので、斜めに見上げた向きを足して 4 つの向きで比べた
- 2026-12-04 / URP の機能を使った画質向上 Unit 1 / 1-d の「空が見える屋外」は、屋外のセーブが無いので、スロット 0 の部屋から窓の外へカメラを出して確かめた。(i) の画素が 0 で「復元に落ちている」画像を撮れなかったので、パスの中で `_CameraNormalsTexture` を黒に差し替えて、画素ごとに復元へ落ちることを数で確かめた
- 2026-12-04 / URP の機能を使った画質向上 Unit 1 / 性能の基準は親の作業でロード済みの画面（20:56）で測ったが、配備の再起動とロードで画面の時刻と向きが変わり、全 OFF の値も 16.9 → 15.0 ms と変わった。計画の式の差（−1.24 ms）は場面の差なので、合否は同じ場面で `Urp` と `Depth`（変更前と同じ処理）を交互に測った差で決め、深度法線のパス単体の GPU の時間も測った。測る間はウィンドウを閉じ（`isEnable = false`）、カメラを止めた
- 2026-12-04 / URP の機能を使った画質向上 Unit 2 / `ValueOverride<T>` の「最後に書いた値」は、要求値ではなく書いた直後に読み直した値にした。URP の `taaSettings` は setter で値を丸め（`baseBlendFactor` は `1 - frameInfluence` で持つので、書いた値と読んだ値がずれうる）、要求値で比べると毎フレーム「外が書いた」と取り違えて元の値を失うため。書く前に今の値を「最後に書いた値」にしておき、`write` が例外を投げても `Release` で元の値へ戻せるようにした
- 2026-12-04 / URP の機能を使った画質向上 Unit 2 / SMAA の品質の列挙型は計画の `AntialiasingQuality` ではなく `SmaaQuality` にした。URP に同名の `UnityEngine.Rendering.Universal.AntialiasingQuality` があり、`using UnityEngine.Rendering.Universal` のファイルで曖昧になるため。XML の型名は `AntialiasingMethod`・`AntialiasingSmaaQuality`・`AntialiasingTaaQuality`。3 つの列挙型は `AntialiasingSetting.cs` に置き、テストへは `*Setting.cs` のワイルドカードで入る
- 2026-12-04 / URP の機能を使った画質向上 Unit 2 / 計画の `CameraAntialiasingState` は作らず、`AntialiasingPlan` が手法・SMAA の品質・`TaaValues` と、所有する項目（`ownsMode`・`ownsSmaaQuality`・`ownsAllowMsaa`・`ownsTaa`・`drawsPostEffect`）を持つ形にした。方式は手法から決まり、`allowMSAA` に書く値は常に false なので、値として持つ意味が無いため。元の値は項目ごとの `ValueOverride` が URP の型のまま持つ
- 2026-12-04 / URP の機能を使った画質向上 Unit 2 / 対象の切り替えのクラスは `OverrideTarget<TTarget>` と入れ子の `Item<T>` にした。対象はカメラではなく `UniversalAdditionalCameraData`（`allowMSAA` だけ `GetComponent<Camera>()` で読み書きする）。URP のカメラでないカメラは null として扱い、前のカメラを戻すため
- 2026-12-04 / URP の機能を使った画質向上 Unit 2 / 新しい要素（`method` と SMAA・TAA の 7 つ）は `AntialiasingSetting` の既存の要素の後ろに置いた。書き出す XML の既存の要素の並びを変えないため
- 2026-12-04 / URP の機能を使った画質向上 Unit 2 / TAA を ON にしても輪郭が滑らかにならなかった。ゲームの影の描画パス（`DirectionalLightCustomShadowRendererFeature` の `CustomRenderPass.RenderShadow`）が、影を描いた後でカメラの行列をジッターの無い `camera.projectionMatrix` で設定し直すため（Unit 2 の 2-d）。計画にない `TaaJitterRestorer`（`src/Rendering/TaaJitterRestorer.cs`）を足し、Harmony の postfix で `cameraData.GetProjectionMatrix()`（ジッター付き）を設定し直す。ジッターが無いフレーム（TAA が動いていない）は `camera.projectionMatrix` と同じなので何もしない。対象が見つからない・パッチに失敗したときは警告かエラーを出して TAA を滑らかにしないまま動く。計画の「条件を補う書き換えはしない」は TAA が止まる条件の話で、これは TAA が動いているのに効かない原因を塞ぐもの
- 2026-12-04 / URP の機能を使った画質向上 Unit 2 / TAA を始めるときの `resetHistory` は書かない。URP は TAA が止まったフレームで蓄積 RT を手放し、次に確保したときに履歴を捨てる（2-e2 で、OFF の間にカメラを動かしても前の絵が残らないことを確かめた）
- 2026-12-04 / URP の機能を使った画質向上 Unit 2 / 2-e の「キャラマスクを使うエフェクト」は、スロット 1 にマスクの対象が映らない（メイドはゲームが隠し、主人公は一人称で隠れている。モブはマスクに入らない）ので、主人公の Renderer の `forceRenderingOff` を一時的に外して確かめ、元へ戻した。2-f の「動くキャラ」は歩くキャラが居ないので、モブを eval で動かして代えた
- 2026-12-04 / URP の機能を使った画質向上 Unit 2 / 性能は同じ条件でも 1 回ごとに 14〜17.5 ms とばらつき、基準の幅が 1.75 ms あった。計画の式（変更後の中央値 − 基準の中央値）は −0.40・−0.85 ms で、どちらも幅より小さいので「差なし」とした
- 2026-12-04 / URP の機能を使った画質向上 Unit 3 / `RenderScalePlan` は有効なら倍率を常に所有する（1.0 にそろえた倍率でも 1.0 を書く）。ユーザーが 1.0 を選んだら、ゲームや他の MOD の値に関わらず等倍で描くため。NaN・無限大は計画どおり既定の 1.5 ではなく 1.0 にする
- 2026-12-04 / URP の機能を使った画質向上 Unit 3 / 「拡大の方法」の表示名は URP の Inspector に合わせて自動・バイリニア・ニアレストネイバー・FSR 1.0 にした。XML の値は `Auto`・`Linear`・`Point`・`Fsr`（`RenderUpscaleFilter`）
- 2026-12-04 / URP の機能を使った画質向上 Unit 3 / 3-d の「キャラマスクを使うエフェクト」は、ディフュージョンの「キャラに適用しない」をモブの正面で確かめた。モブはキャラマスクに入る（計画外の修正、2026-11-30）ので、主人公の Renderer を触らずに済む。3-0 の値（0.9・Linear）は 3-c の後で 1.0・Auto へ戻し、3-d は等倍と 1.5 倍を比べた
- 2026-12-04 / URP の機能を使った画質向上 Unit 3 / 性能の基準は配備前の DLL で、変更後は再起動とロードの後で測った（Unit 1・2 と同じく場面が変わる）。差 −0.61 ms は基準の幅より小さいので差なし。倍率でフレーム時間が変わらない理由は ProfilerRecorder の `GPU Frame Time` で確かめた（Unit 3 の行）
- 2026-12-04 / URP の機能を使った画質向上 Unit 4 / README には収録エフェクトの一覧が無い（一覧と使い方はドキュメントサイトにある）ので、「URP の機能を使う設定」の節を足してレンダースケール・SMAA / TAA と TAA の制約・法線の作り方を書いた。ドキュメントサイト（別リポジトリ）の更新はこの計画の範囲外
- 2026-12-04 / URP の機能を使った画質向上 Unit 4 / TAA の後にカメラの `depthTextureMode` に `Depth, MotionVectors` が残る件は直さない。書くのは URP の `MotionVectorRenderPass` で、URP もプラグインもこの値を読まないので描画は変わらない。`CameraAntialiasingOverride` の項目にしても、URP が毎フレーム書き直すので「外が書いた値」として残り、戻せない
- 2026-12-04 / URP 画質向上 Unit 4 / code-review（両側とも codex-review、gpt-6.1-sol）: 機能面 REQUEST CHANGES（MID 2・LOW 2）、可読性 APPROVE WITH COMMENTS（LOW 4）。取り込み 8 件: `ValueOverride.Release` は書き戻しに成功してから未所有にする（失敗した項目は次の `Release` でやり直せる）、`Apply` は書き込みが例外を投げても読み直した値を「最後に書いた値」にする、`OverrideTarget.Item` の読み書きのデリゲートを 1 回だけ作る（毎フレームの割り当てを無くす）、`AntialiasingPlan`・`RenderScalePlan` の既定値のインスタンス生成と `Enum.IsDefined` を範囲の比較に替える、使われていない `original` を消す、処理を言い換えたコメント 3 か所を消す
- 2026-12-04 / URP 画質向上 Unit 4 / code-review の却下: 「書き戻しに失敗したコントローラーを Manager が次のフレーム以降も再試行する経路」（MID の一部）。Unity のカメラと URP アセットのプロパティの書き込みが例外を投げる条件が見当たらず、`OverrideTarget.Use` と次の `Restore` でやり直せるようにしたので足りると判断した
- 2026-12-04 / ユーザーの判断 / 「法線の作り方」の既定を `Depth`（深度から復元）にした。ユーザーの言葉は「現状のゲーム画面がわかりやすいけど深度から復元のほうが自然だから」。`Urp` は設定タブで選べるまま残す。保存済みの `PostEffects.xml` に `<normalSource>Urp</normalSource>` が書かれていればそちらが優先される
- 2026-12-04 / TAA のシャープ / `taaSharpening` と「シャープ」のスライダーを消し、TAA の間は URP の `contrastAdaptiveSharpening` に常に 0 を書く。URP の最終パスはシャープ（`_RCAS`）を掛けるとき入力をリニアとみなして sRGB へ変換するので、ガンマ色空間の CRC では画面全体が白っぽくなる（ユーザーの報告を実機で再現。シャープ 0.39 で白っぽく、0 で戻る）。代わりは「シャープネス」（TAA の後に掛かる）。TAA + 0.7 倍 + FSR では色が変わらないことも確かめた
- 2026-12-05 / 間接光 Unit 3 / 3-e の「木の台を `forceRenderingOff` で消す」は、木の台がラウンジの床・壁と 1 つの Renderer（`crc_House_1FCorridor_001`）に入っていて消せないので、木の台の材質だけを URP が描かない `Standard` の材質へ一時的に差し替えて消した。3-b の「空が 0」は、ラウンジに空が映らないので `farClipPlane` を 12 m にして背景の画素を作って確かめた
- 2026-12-05 / 間接光 Unit 3 / 3-j の「シェーダーを null にすると画面が OFF と同じ」は、サンプルCRC（環境遮蔽で不透明の段が積まれる）の上で画素単位で一致した。他を全部 OFF にすると、GI が素通しでも描画ホストの不透明の段が積まれるだけで、ガラスのテーブルの縁など 1,154 画素が OFF と違う（GI を使わずに段だけを積んでも同じ差）。描画ホストの元からの性質なので、この Unit では直さない
- 2026-12-05 / 間接光 Unit 3 / 性能の GI OFF は基準の幅を速い側へ超えた（1.0 で −0.99 ms、1.5 で −0.44 ms）。GI OFF のフレームは描画に入らないので、再起動とロードで変わった場面の差とみなし、ON の増分は同じセッションの GI OFF とも比べた（どちらでも線の内側）
- 2026-12-05 / ユーザーの判断 / 間接光の「ユーザーの判断を待つ所」の 3 つ。(1) 強度と「暗い面を抑える」の既定値は計画のまま 1 と 1 (2) 「キャラに適用しない」の既定値は計画のまま OFF（エフェクト自体の既定も OFF のまま） (3) 未確認の項目（3-j の `ARGBHalf`・`ARGBFloat` が非対応の経路）を残したまま Unit 5 へ進めてよい。リリース（バージョン上げ・公開）は指示されていないので行わない
- 2026-12-05 / 間接光 Unit 5 / README の節「URP の機能を使う設定」を「COM3D2 版に無い画質の設定」の下の小見出しにし、隣に「間接光 (GI)」を置いた。GI は URP の機能ではなく、URP アセットやカメラの値も書き換えないため。節の末尾の「どれも URP アセットやカメラの値を書き換えます」は、計画では 3 つの設定に掛ける文に直すとしていたが、「法線の作り方」は URP に法線のテクスチャを頼む（`ConfigureInput`）だけで値を書き換えないので、レンダースケールとアンチエイリアスの手法だけに掛け、法線の作り方は書き換えないと書いた
- 2026-12-05 / 間接光 Unit 5 / 負荷の数字は、同じ起動の GI OFF との差を使った（Unit 3 と Unit 4 の 2 回分。レンダースケール 1.0 の半解像度は +0.303 と +0.116 で、基準の幅 0.35〜0.56 より小さいので「0.1〜0.3 ms」と幅で書いた）。基準（配備前の DLL）との差は、再起動の前後で場面が変わる分を含むので使わない
- 2026-12-05 / 間接光 Unit 5 / Unit 3 の節の「FOV 40」を 35 に直した。Unit 3 の担当の記録では、FOV を読んだのは再起動とロードの前の 1 回（40）だけで、ロードの後には読んでいない。Unit 4 と code-review の反映は、同じ位置のロード直後に 35 を読んでいる
- 2026-12-05 / ユーザーの判断 / 同梱プリセット「サンプルCRC」で、間接光 (GI) を ON（項目は既定値）にし、環境遮蔽の CORTAO の品質を Medium から Ultra にした。ユーザーの依頼。起動時の既定プリセットなので、新しく入れた人は GI ON・環境遮蔽 Ultra で始まる。リポジトリの `assets/PostEffects/Presets/サンプルCRC.xml` は、ユーザーがゲーム内で保存していた配備先の同名ファイルとバイト一致する。Ultra の負荷は台帳に実測が無い（未計測）
- 2026-12-05 / 計画外の修正 / スタイリッシュフォグがプレイヤーの透けた影の手前に重なる不具合を、`[ImageEffectOpaque]` で不透明直後の段へ移して直した（ユーザーの依頼）。参照元とは段が変わるが、XML の互換には影響しない。経緯は `docs/crc-porting-notes.md` の「スタイリッシュフォグの段」

## ユーザーの判断待ち

自分では決められないことを書き、その項目を飛ばして他の作業を続ける。ここに項目があることは、作業を止める理由にならない。

（形式: 日付 / 何を決めてほしいか / 選択肢とおすすめ / これが決まるまで止めている作業）

- 2026-11-29 / 実際のキーボード・マウスでの確認をお願いしたい。(1) ゲーム中に `Alt+P` でウィンドウが開閉する (2) ウィンドウ上でのクリック・ドラッグ・ホイールでカメラが動かず、ウィンドウ裏のゲーム UI も押されない (3) 計画 6 で追加: ウィンドウを動かす・「既定」を押すなど設定を変えてマウスの左ボタンを離すと `BepInEx\config\PostEffects.xml` が書き換わる（Config の自動保存）。ゲーム標準エフェクト無効化と SceneCapture の取り込みの行の GUI 操作 / 合成入力がゲームに届かないため自動では確かめられない。おすすめは計画 1 の最後にまとめて確認していただくこと / 止めている作業は無い（Task 5 以降は eval で進める）

- 2026-11-29 / メイドが画面に映る場面のセーブを用意していただきたい。計画 5（キャラマスク・頭部マスク・メイド非表示）の確認で、メイドの顔・髪・前髪にマスクが掛かるかを見る必要があるが、今のスロット 0 ではメイドがプレイヤーの近くに居らず、ゲームが描画を止めている（eval でカメラを動かしても映せなかった） / 選択肢: (a) メイドと同じ部屋に居る・会話中などメイドが画面に映る状態で、空いているスロット（例: 1）にセーブしていただく（おすすめ。こちらはロードだけ行う）(b) フィールド撮影モードでメイドを映す手順を教えていただく (c) メイドに固有の確認を省き、プレイヤーのシルエットで確かめた範囲で完了とする / 止めている作業: 計画 5 の Task 2〜7 のうちメイドに固有の確認項目（Task 2 の 2-o、Task 6 の 6-n・6-o、Task 7 の 7-m・7-n）。他の項目は進める

- 2026-11-29 / `filmicBokeh` の六角形ボケ（`useHexBokeh`）が CRC で黒くなる件。参照元の `filmicbokehshader` のパス 27（縦）が、こちらで渡せる値をどう組んでも NaN を出す。COM3D2 版で六角形ボケが正しく出ていたか（参照元でも黒いなら元からの不具合）を確かめていただきたい / 選択肢: (a) 円形で描くまま「（未対応）」の表示を残す（おすすめ。今の状態）(b) 六角形ボケを MIT の実装で書き直す (c) COM3D2 版で出ていたなら、COM3D2.5 で実機の値を取り直して合わせる / 止めている作業は無い（`FilmicBokehEffect` の六角形の分岐は削った。戻すときは参照元の `useHexBokeh` の分岐と計画 3 Task 4 Step 2 を見る）
- 2026-11-29 / `maidHide` を ON のままセーブを読み直すと、OFF にした後で、ゲームが隠していたメイド（その場に居ないメイド。スロット 0 では 140 個中 63 個）まで表示される。読み直しで Renderer が作り直され、ゲームが隠す前にこちらが先に `forceRenderingOff = true` を書くため、ゲームの書き込みと区別できない（ON/OFF・`effectsEnabled`・`RestoreAll` は、落ち着いた状態からなら全部元に戻る。もう一度読み直すと直る） / 選択肢: (a) 今のまま `forceRenderingOff` を使い、この制約を README に書く (b) 隠し方を `renderingLayerMask = 0` に変える（実機でプレイヤーのシルエットが消えることは確かめた。ゲームは場所の出来事ではこの値を書かないので取り違えが起きない。ただしゲームは読み込み時に 13・9 を入れており、影が消えるか・ライトのレイヤーへの影響はまだ見ていない。計画の「書き換えるのは forceRenderingOff だけ」を変えることになる）(c) ゲームが場所に応じて隠し直す処理を探して、OFF のときに呼ぶ。おすすめは (b)。実機で影とライトへの影響を確かめてから入れ替える / 止めている作業: 無い（Task 8 以降を進める。決まったら maidHide だけ直す）
- 2026-11-29 / 平行光源の光の筋の見え方を、COM3D2.5 の参照元と見比べていただきたい。CRC では、光源の位置（光の箱の上の面）より上の画面にも筋の明るさが広がって見える（光源をカメラの 3 m 先・目の高さ +1 m・真下向き、箱 1.2×1.2×3 m、明るさ 1.2 で確かめた。箱の影は出る）。参照元でも同じ見え方なら問題ない / 選択肢: (a) 参照元で同じ設定を撮って見比べていただく（おすすめ）(b) このままにする / 止めている作業: 無い（Task 9 の残りと Task 10 は進める）
- 2026-11-29 / 光の筋の `colored` の見え方も、参照元と見比べていただきたい。色の付いた板（赤、`cullingMask` から外す）を筋の中に置くと、板を通る筋は板の手前（光源側）も含めて暗い赤になり、白い背景の上ではほとんど見えない。色フィルターの RT は正しい（板の範囲 (0.5, 0, 0)、他は白）。シェーダーは参照元のバンドルのままなので同じ見え方のはずだが、確かめていない / 選択肢: (a) 参照元で色付きの板を置いて見比べていただく（おすすめ）(b) このままにする / 止めている作業: 無い
- 2026-11-29 / スポットの光の筋が、カメラが光の錐台の near の面の高さに近いと出ない件を、参照元でも同じか確かめていただきたい。分かったこと: 効くのは `range` ではなく「錐台の奥行き方向でのカメラの位置」。光源をカメラの 3 m 先・目の高さ +1 m・真下向き（スポット角 30）にすると、near が 0.4 m・far 4 m なら全体が出る、near 0.4 m・far 10 m では床に近い下の方だけ出る、near 1 m（カメラと同じ高さ）なら far が 4 m でも 10 m でも何も出ない。光源を目の高さ +1.6 m に上げると `range` 10（near 1 m）でも出る。明るさを 5 倍にしても出ないので暗いのではない。シャドウマップは正しく（床で 0.267）、遮蔽物を 0 にしても出ないのでシャドウマップのせいでもない。シェーダーに渡す `_FrustumRays`・`_CameraPosLocal`・`_FrustumApex`・箱の大きさ・光源の画面位置を求める C# は参照元と一字一句同じ。残る原因はバンドルのシェーダー（錐台との交差の計算。ソースが無い）か、URP の `_CameraDepthTexture` との組み合わせ。既定の `range` 10・`spotNear` 0.1 では、光源が目の高さ +1 m 付近にあると出ない / 選択肢: (a) COM3D2.5 の参照元で同じ配置（光源を目の高さ +1 m、`range` 10、真下向き）を見ていただく。参照元でも出なければ元からの制約として README に書く（おすすめ）(b) 光の筋のシェーダーを、公開されている元の LightShafts（Robert Cupisz、Public domain）から書き直して原因を直す（大きな作業になる）(c) このままにする / 止めている作業: 無い（計画 6 を進める）

- 2026-11-29 / 内蔵エフェクトを `gameEffect` で止めている間に、ゲームのフォトモードで同じ機能のフィルターを外すと（ゲームも false を書く）、プラグインはそれを区別できず、`gameEffect` を OFF にしたときに止める前の値（ブルームなら ON）へ戻す。フォトモードでフィルターを外した後もブルームが掛かったままになる / 選択肢: (a) 既知の制約として README に書く（おすすめ。フォトモードと併用したときだけ起き、フォトモードでもう一度付け外しすれば直る）(b) フォトモードの状態（`CrcMove.PhotoMode.Effect` のフィルター一覧）を読んで、外されたものは戻さない（ゲームの内部に依存する）/ 止めている作業: 無い

- 2026-11-29 / 同梱サンプルプリセット 9 本の見た目を、COM3D2.5 の参照元と見比べていただきたい。CRC では 9 本とも破綻は無いが、(1) サイバーパンク・シネマティック・モノクロフィルムの filmicLetterBox の帯が見えない（`position` 0.1・0.08）、(2) ビネットが白い壁の部屋ではほとんど分からない、(3) ダークホラーが名前ほど暗くない。シェーダーと値は参照元のままなので、同じ見え方のはず / 選択肢: (a) 参照元で同じプリセットを掛けて見比べていただく（おすすめ）(b) このままにする / 止めている作業: 無い。スクリーンショットは `C:/Users/kidon/.claude/plugins/data/crc3d3-devbridge-crc3d3-devbridge/screenshots/` の capture-1795954986896（サイバーパンク）〜1795955044148（絵画風）

## 行き詰まりの記録

同じ Step で 2 回続けて失敗したら、試したこと・出力・次に試すことをここへ書く。
同じ Step で 3 回失敗したら、その Task を「保留」にして理由を書き、依存しない次の Task へ進む。進める Task が無ければ loop を止める。

- なし（2026-11-29 に光の筋が `range` 8 以上で出ない件を調べ、原因の範囲を絞って「ユーザーの判断待ち」へ移した）
