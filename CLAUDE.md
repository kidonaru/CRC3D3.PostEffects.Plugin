# CRC3D3.PostEffects.Plugin

COM3D2 版 `COM3D2.PostEffects.Plugin` を CRC 3D 3（URP）へ全移植するプロジェクト。GitHub で公開する前提。

親ディレクトリの `D:\CRC 3D 3\work\CLAUDE.md`（ワークスペース共通の規約・ゲーム側の知見）も適用される。

## どこに何があるか

| ファイル | 役割 |
|---|---|
| `docs/superpowers/specs/2026-11-29-postfx-port-design.md` | 設計書（承認済み）。判断に迷ったらこれが最優先 |
| `docs/roadmap.md` | 全 6 計画の範囲・順序・完了条件 |
| `docs/progress.md` | 現在地の台帳。**作業の前に必ず読み、作業の後に必ず更新する** |
| `docs/loop-prompt.md` | `/loop` に渡す 1 回分の指示 |
| `docs/superpowers/plans/` | 計画ごとの実装計画 |
| `docs/crc-porting-notes.md` | 実機で分かった CRC 固有の事情（計画 1 の Task 4 以降で作る） |

## コマンド

- ビルド: `dotnet build -p:GameDir="D:\CRC 3D 3"`
- テスト: `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`（ゲーム同梱の Unity モジュールを実行時に使うため `GameDir` が要る。成功に加え、実行件数が `docs/progress.md` の「テスト件数」と合うことを見る）
- 配備: `dotnet build -p:GameDir="D:\CRC 3D 3" -p:Deploy=true`（ゲーム停止中のみ）
- 実機確認: `crc3d3-devbridge:restart-verify` スキルで終了 → 配備 → 起動 → セーブのロード。ロードするのは `D:\CRC 3D 3\SaveData\` で更新日時が最も新しいスロット

## 決まり

- 参照元 `W:\COM3D2_5\work\COM3D2.PostEffects.Plugin`（コミット `9edfbe3`）は読むだけ。変更しない
- 設定・プリセットの XML の要素名と値の意味を変えない（COM3D2 版のプリセットを読めること）
- MTEUtils から複製したファイルの名前空間は `COM3D2.MotionTimelineEditor` のまま
- 有効なエフェクトが 0 のフレームは描画パスを積まず、カメラ設定も触らない。ゲーム本体の URP アセットを恒久的に書き換えない
- 公開前提なので、**COM3D2 / COM3D2.5 / CRC の逆コンパイル結果をソースとして取り込まない**。旧 Standard Assets のクラスは Unity 配布の原本を出典にし、`THIRD-PARTY-NOTICES.md` に記載する
- git worktree を使わない。ブランチは `main` で直接作業する

## ユーザーが事前に許可したこと（2026-11-29）

- 実機確認のために、起動中の CRC 3D 3 を**確認なしで終了・再起動してよい**
- plan-review・code-review は確認を待たずに進めてよい

## してはいけないこと

- ユーザーの指示が無いままの、GitHub Releases へ公開するコマンド・リモートの作成・`git push`
- ゲームのセーブデータ（`D:\CRC 3D 3\SaveData\`）の上書き・削除。実機確認ではロードだけを行い、ゲーム内でセーブしない
- ゲーム本体のファイル（`BepInEx\plugins\CRC3D3.PostEffects.Plugin\` と `BepInEx\config\PostEffects.xml` 以外）の変更
- エフェクトを「再現できない」と自分で判断して外すこと（`docs/progress.md` の「ユーザーの判断待ち」に書いて、他の作業を続ける）
