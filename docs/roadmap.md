# ロードマップ

設計書 `docs/superpowers/specs/2026-11-29-postfx-port-design.md` の全範囲を、6 つの計画に分けて順に実装する。
状態（どこまで終わったか）はここに書かず、`docs/progress.md` に書く。

## 計画の一覧

各計画は、前の計画が完了してから書く（前の計画で分かった実機の事情を反映するため）。
計画ファイルは `docs/superpowers/plans/<日付>-plan<N>-<名前>.md`。

### 計画 1: 土台と描画ホスト

- 計画ファイル: `docs/superpowers/plans/2026-11-29-plan1-foundation-and-render-host.md`（レビュー済み）
- 範囲: プロジェクト、MTEUtils の取り込み、設定、ウィンドウ、描画ホスト、エフェクト 5 種（セピア・ビネット・ホワイトバランス・CAS シャープ・GT トーンマップ）、プリセット
- 完了条件: 計画 1 の Task 1〜8 がすべて完了

### 計画 2: 残りの単純なエフェクトと旧 Standard Assets のクラス

- 範囲: 深度・法線・マスク・サブカメラ・`CameraEvent` のどれも使わないエフェクトすべて。
  対象の洗い出しは、参照元 `Effects/*Effect.cs` と各 controller が参照するコンポーネント型を調べて行う（下の「エフェクトの振り分け」）
- 旧 Standard Assets のクラス（`GrayscaleEffect`、`Bloom`、`BlurFx`、`ContrastEnhance`、`Fisheye`、`MotionBlur`、`NoiseAndGrain`、
  `AntialiasingAsPostEffect`、`TiltShiftHdr`、`PostEffectsBase` など、参照元に定義が無くゲーム本体にあったもの）をプラグイン内へ持つ
  - 出典は Unity 配布の原本だけ。最初の Task で、入手元と再配布条件を調べて `THIRD-PARTY-NOTICES.md` に書く
  - 再配布できると確認できないクラスは、同じ公開フィールド（controller が読み書きしているもの）を持つ実装を自前で書く。
    シェーダーは `imageeffects` バンドルのものを使うので、C# 側はシェーダーのプロパティへ値を渡して Blit する部分だけでよい
  - 逆コンパイル結果を写さない
- 完了条件: 対象エフェクトがすべて GUI から ON/OFF でき、実機で破綻（真っ黒・上下反転・色化け・UI への漏れ）が無い

### 計画 3: 深度・法線を使うエフェクト

- 最初の Task: `docs/crc-porting-notes.md` の「不透明直後の位置」「2 段同時」が「不可」だった場合の対処
  （その位置のエフェクトを CommandBuffer だけで描く方式へ直す）
- 範囲: 深度テクスチャの供給（有効な間だけ `requiresDepthTexture` を立て、OFF で戻す）、`_CameraDepthNormalsTexture` の代替、
  被写界深度系・フォグ系・AO・輪郭抽出など深度や法線を読むエフェクトすべて。`FilmicBokehEffect` の深度用サブカメラは深度テクスチャへ置き換える
- 完了条件: 対象エフェクトが実機で破綻なく動き、全 OFF でカメラ設定が元に戻る

### 計画 4: Hub 系 3 エフェクト

- 範囲: `PostEffectHub`・`PostEffectContext`・`PostEffectModelBase` と、パラフィン・距離フォグ・リムライト（model / settings / controller）。
  `CameraEvent` ごとの `CommandBuffer` を、対応する `RenderPassEvent` のパスから実行する形へ直す。データのコピー・ペーストと色 2 の簡易表示を含む
- 完了条件: 3 エフェクトが複数データで動き、プリセットへ保存・復元できる

### 計画 5: キャラマスク系

- 範囲: `CharacterMask`（計画 1 では空実装）の実装、`HeadMask`、キャラ別ブルーム（`SeparatedBloom`）、輪郭の色にじみ（`OutlineColor`）、
  `MaidHide`、`LightShaftsEffect`（シャドウマップ用サブカメラ）。置換シェーダー描画を「レイヤーで絞り、上書きマテリアルで RT へ描くパス」へ直す。
  計画 1 で操作不可にした「キャラに適用しない」トグルを有効に戻す
- 最初の Task: CRC のキャラ構造（`Maid` / `TBody`、髪・顔のレンダラー、`OutlineRenderObjectsFeature` の輪郭の描かれ方）を実機で調べる
- 完了条件: キャラ除外・頭部マスク・キャラ別ブルームが実機で動く。輪郭の色にじみは、同じ見た目にならない場合「ユーザーの判断待ち」に書く

### 計画 6: ゲーム内蔵エフェクト、取り込み、仕上げ

- 計画ファイル: `docs/superpowers/plans/2026-11-29-plan6-game-effects-and-finish.md`（レビュー済み）

- 範囲: `GameEffectController` を CRC のレンダラー機能（`URPBloomEffect`×2、`URPSepiaEffect`、`URPMonochromeEffect`、`URPNoiseEffect`、
  `URPKawaseBlurEffect`、`URPHueSaturationEffect`）と Volume の `Bloom` へ向け直す（設計書 5.3(6) の規則どおり）、
  `SceneCaptureImporter`（取り込みだけ。`SceneCaptureCompat` は入れない）、同梱サンプルプリセット 9 本の見た目確認、
  `README.md`、`LICENSE`、`THIRD-PARTY-NOTICES.md` の仕上げ、`docs/` の整理
- 完了条件: 設計書「2. ゴール」の全項目を実機で確認し、結果を `docs/progress.md` に書いた

## エフェクトの振り分け（計画 2 の最初に行う）

参照元の全 controller（`PostEffectManager.Init` の登録一覧）を、次の順で判定して計画 2〜6 へ振り分け、
結果を表にして `docs/progress.md` の「エフェクト一覧」へ書く。以後、エフェクトごとの進み具合はその表で管理する。

1. `PostEffectHub` 経由（パラフィン・距離フォグ・リムライト）→ 計画 4
2. `CharacterMask` / `HeadMask` を必ず使う、または自前のサブカメラ・置換シェーダー描画を使う（`MaidHide`、`OutlineColor`、`LightShafts`、キャラ別ブルームの分離部分）→ 計画 5
3. 深度・法線を読む（C# かシェーダーで `_CameraDepthTexture` / `_CameraDepthNormalsTexture` / `depthTextureMode` を使う）→ 計画 3
4. `GameEffectController` → 計画 6
5. どれでもない → 計画 2

「キャラに適用しない」（`CharacterMaskableEffect` を継承しているだけ）は 2 に当てはめない。エフェクト本体は該当する計画で移植し、除外機能は計画 5 で有効になる。

## 計画を書くときの決まり

- `superpowers:writing-plans` スキルで書き、`plan-review` スキルでレビューして、妥当な指摘を取り込んでから実装に入る
- 計画 1 と同じ形にする（Global Constraints、Review Focus、Task ごとの Files / Interfaces / Steps、各 Task の終わりでビルドとテストが通る）
- `docs/crc-porting-notes.md` と `docs/progress.md` の「裁定」を読み、前の計画で分かった事情を反映する
- 各 Task に実機確認の手順を入れる。ON/OFF のスクリーンショット、`tail_log` に例外が無いこと、全 OFF でカメラ設定が戻ること
- 1 つの Task が抱えるエフェクトは 6 個まで（実機確認とレビューの単位を保つため）

## 全体の完了条件

計画 1〜6 がすべて完了し、`docs/progress.md` の「ユーザーの判断待ち」以外に未完了の項目が無い。
