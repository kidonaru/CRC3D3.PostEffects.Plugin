# フォグとホワイトバランスを時間帯に合わせる Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** スタイリッシュフォグの色をゲームの空に追従させ、ホワイトバランスの色温度を昼・朝夕・夜の 3 値の間でなめらかに移す。

**Architecture:** どちらのコントローラーも毎フレーム `ApplySetting` で設定値をコンポーネントへ書いている。ここで、設定値の代わりに「ゲームの状態から求めた値」を書く。求める計算は Unity に依らない純粋な関数に分け、ゲームの状態を読む部分は 1 つの静的クラスに閉じ込める。エフェクト本体（`StylisticFogEffect`・`WhiteBalanceEffect`）とシェーダーは変えない。

**Tech Stack:** C# (netstandard2.1) / Unity 2022.3.62 / BepInEx 5 / xUnit。ゲームの型は Publicize した `Assembly-CSharp` を直接参照する。

**Spec:** `docs/superpowers/specs/2026-11-30-time-of-day-fog-whitebalance-design.md`

## Global Constraints

- 設定・プリセット XML の既存の要素名と値の意味を変えない。足すのは新しい要素と、列挙型の末尾の値だけ
- 新しい項目の既定値は「いまと同じ動き」になる値にする（`timeOfDayEnabled = false`、色温度 0、色の指定は既存の既定のまま）
- ゲーム本体の値（`RenderSettings`・`CRC.DayNightCycle`）は読むだけ。書き換えない
- ゲームの逆コンパイル結果をソースへ取り込まない（API を呼ぶのは可）
- コメントとログ文言は日本語。関数・クラスの中のコメントは `// <却下した案>は採らない。<採ると起きる問題>` の形だけ。宣言の `<summary>` は要約 1〜2 文と、名前から読めない契約だけ
- テスト名は仕様を日本語で書く（`FieldCursorRuleTests.cs` と同じ書き方）
- コマンド: ビルド `dotnet build -p:GameDir="D:\CRC 3D 3"`、テスト `dotnet test tests/CRC3D3.PostEffects.Plugin.Tests -p:GameDir="D:\CRC 3D 3"`。ビルドは警告 0 を保つ
- `git push`・リモート作成・Releases への公開はしない。セーブデータを書き換えない。git worktree を使わない

## Review Focus

1. 時刻が取れない場面（タイトル、`GameMain.GameManager` や `dayNightCycle` が null）→ 例外を出さず、色温度は昼の値を使う（Task 1 のテスト「重みが全部 0 なら昼の値」と、Task 2 の null 判定）
2. 重みの和が 1 にならない瞬間（切り替わりの途中、負や NaN）→ 色温度が設定値の範囲の外へ飛ばない（Task 1 のテスト）
3. 新しい項目を持たない古いプリセット → 読めて、動きがいまと同じ（Task 2・3 の XML テスト）
4. 距離・高さの両方を「空に合わせる」にした、片方が「もう一方と共通」→ どちらも空の色になる（Task 3 のテスト対象の関数は 1 色ずつ変換するだけなので、実機確認 Task 4 で見る）
5. 夜（フォグ色がほぼ黒）→ 画面が黒い霧で潰れないか（Task 4 の実機確認で見て、濃さで調整する）

---

### Task 1: 色温度を重みで混ぜる純粋な関数

**Files:**
- Create: `src/Effects/TimeOfDayBlend.cs`
- Create: `tests/CRC3D3.PostEffects.Plugin.Tests/TimeOfDayBlendTests.cs`
- Modify: `tests/CRC3D3.PostEffects.Plugin.Tests/CRC3D3.PostEffects.Plugin.Tests.csproj`（`FieldCursorRule.cs` のリンク行の隣に `../../src/Effects/TimeOfDayBlend.cs` を足す）

**Interfaces:**
- Produces:

```csharp
namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>昼・朝夕・夜の混ざり具合。どれも 0 以上で、和が 1 とは限らない</summary>
    public struct TimeOfDayWeights
    {
        public float day;
        public float twilight;
        public float night;
    }

    public static class TimeOfDayBlend
    {
        /// <summary>
        /// 3 つの値を重みで加重平均する。重みは負・NaN・無限大を 0 として扱い、和が 0 なら day を返す。値は有限であること
        /// </summary>
        public static float Blend(float day, float twilight, float night, TimeOfDayWeights weights);
    }
}
```

- [ ] **Step 1: 失敗するテストを書く**（`TimeOfDayBlendTests`、名前付き引数で書く）

| テスト名 | 入力（day, twilight, night の値 / 重み） | 期待 |
|---|---|---|
| `昼だけなら昼の値` | 10, 40, -30 / (1, 0, 0) | 10 |
| `朝夕だけなら朝夕の値` | 10, 40, -30 / (0, 1, 0) | 40 |
| `夜だけなら夜の値` | 10, 40, -30 / (0, 0, 1) | -30 |
| `昼と朝夕が半々ならその中間` | 10, 40, -30 / (0.5, 0.5, 0) | 25 |
| `重みの和が1でなくても加重平均になる` | 10, 40, -30 / (0.2, 0.2, 0) | 25 |
| `重みが全部0なら昼の値` | 10, 40, -30 / (0, 0, 0) | 10 |
| `負の重みは0として扱う` | 10, 40, -30 / (1, -5, 0) | 10 |
| `NaNの重みは0として扱う` | 10, 40, -30 / (1, NaN, 0) | 10 |
| `無限大の重みは0として扱う` | 10, 40, -30 / (1, +∞, 0) | 10 |

浮動小数の比較は `Assert.Equal(expected, actual, 4)`。

- [ ] **Step 2: テストが失敗することを見る**（コンパイルエラー: `TimeOfDayBlend` が無い）
- [ ] **Step 3: `TimeOfDayBlend.cs` を実装する**
- [ ] **Step 4: テストが通ることを見る**（128 + 9 = 137 件）
- [ ] **Step 5: コミット** `feat: 時間帯の重みで値を混ぜる計算を追加`

### Task 2: ホワイトバランスを時間帯で変える

**Files:**
- Modify: `src/Effects/WhiteBalanceSetting.cs`
- Create: `src/Effects/TimeOfDaySource.cs`
- Modify: `src/Effects/WhiteBalanceController.cs`
- Modify: `tests/CRC3D3.PostEffects.Plugin.Tests/PresetXmlTests.cs`

**Interfaces:**
- Consumes: `TimeOfDayBlend.Blend`、`TimeOfDayWeights`（Task 1）
- Produces:

```csharp
// WhiteBalanceSetting へ足すフィールド（既存の temperature・tint の後ろ）
// 3 つとも [DefaultValue(...)]（System.ComponentModel）を付け、既定値のときは XML へ書き出さない
[DefaultValue(false)] public bool timeOfDayEnabled = false;
[DefaultValue(0f)] public float twilightTemperature = 0f;
[DefaultValue(0f)] public float nightTemperature = 0f;

/// <summary>ゲームの時刻の状態を読む。書き換えない</summary>
public static class TimeOfDaySource
{
    /// <summary>
    /// 昼・朝夕・夜の混ざり具合を返す。時刻を持つ場面でなければ false を返し、weights は既定値のまま
    /// </summary>
    public static bool TryGetWeights(out TimeOfDayWeights weights);
}
```

- `TryGetWeights` の中身: `GameMain.GameManager`（static）と、その `dayNightCycle` のどちらかが null なら false。そうでなければ day = `blendWeightDay`、twilight = `blendWeightSunrise + blendWeightSunset`、night = `blendWeightNight + blendWeightMidnight`
- `TimeOfDaySource.cs` はゲームの型に依るので、テストのプロジェクトへはリンクしない

- [ ] **Step 1: 失敗するテストを書く**（`PresetXmlTests`）

```csharp
[Fact]
public void ホワイトバランスの時間帯の値が保存して読み戻せる()
{
    var preset = new PostEffectsPreset();
    preset.whiteBalance.timeOfDayEnabled = true;
    preset.whiteBalance.twilightTemperature = 30f;
    preset.whiteBalance.nightTemperature = -20f;
    var sw = new StringWriter();
    PresetXml.Save(preset, sw);
    var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error);
    Assert.Null(error);
    Assert.True(loaded.whiteBalance.timeOfDayEnabled);
    Assert.Equal(30f, loaded.whiteBalance.twilightTemperature);
    Assert.Equal(-20f, loaded.whiteBalance.nightTemperature);
}

[Fact]
public void 時間帯の値を持たない古いプリセットは時間帯で変えない()
{
    var xml = "<?xml version=\"1.0\"?><PostEffectsPreset><whiteBalance><enabled>true</enabled><temperature>12</temperature><tint>0</tint></whiteBalance></PostEffectsPreset>";
    var loaded = PresetXml.Load(new StringReader(xml), out var error);
    Assert.Null(error);
    Assert.False(loaded.whiteBalance.timeOfDayEnabled);
    Assert.Equal(12f, loaded.whiteBalance.temperature);
}
```

```csharp
[Fact]
public void 時間帯の値が既定のままなら要素を書き出さない()
{
    var preset = new PostEffectsPreset();
    preset.whiteBalance.enabled = true;
    preset.whiteBalance.temperature = 12f;
    var sw = new StringWriter();
    PresetXml.Save(preset, sw);
    var xml = sw.ToString();
    Assert.Contains("<temperature>12</temperature>", xml);
    Assert.DoesNotContain("timeOfDayEnabled", xml);
    Assert.DoesNotContain("twilightTemperature", xml);
    Assert.DoesNotContain("nightTemperature", xml);
}
```

- [ ] **Step 2: テストが失敗することを見る**（コンパイルエラー）
- [ ] **Step 3: `WhiteBalanceSetting` にフィールドを足し、`TimeOfDaySource` を作る**
- [ ] **Step 4: `WhiteBalanceController.ApplySetting` を変える**
  - `setting.timeOfDayEnabled` が true で `TryGetWeights` が true のとき、`component.temperature = TimeOfDayBlend.Blend(setting.temperature, setting.twilightTemperature, setting.nightTemperature, weights)`。それ以外は従来どおり `setting.temperature`
  - `Capture`・`RestoreSetting` は変えない（コンポーネントの値を控えて戻すだけなので、足した項目は関係しない）
- [ ] **Step 5: `DrawContent` を変える**
  - 先頭にトグル「時間帯で変える」（`view.DrawToggle(label, value, 250, 20, onChanged)`、変更時に `SetDirty()`。`StylisticFogController` の「距離フォグ」トグルと同じ書き方）
  - オフのとき: 従来どおり「色温度」「ティント」
  - オンのとき: 「色温度（昼）」「色温度（朝夕）」「色温度（夜）」「ティント」。3 本とも `DrawSlider(view, label, -100f, 100f, 0f, ...)`
- [ ] **Step 6: ビルド（警告 0）とテスト（140 件）**
- [ ] **Step 7: コミット** `feat: ホワイトバランスの色温度を時間帯で変えられるようにする`

### Task 3: スタイリッシュフォグの色を空に合わせる

**Files:**
- Modify: `src/Effects/StylisticFogEffect.Enums.cs`
- Create: `src/Effects/SkyFogColor.cs`
- Modify: `src/Effects/TimeOfDaySource.cs`
- Modify: `src/Effects/StylisticFogController.cs`
- Create: `tests/CRC3D3.PostEffects.Plugin.Tests/SkyFogColorTests.cs`
- Modify: `tests/CRC3D3.PostEffects.Plugin.Tests/PresetXmlTests.cs`
- Modify: `tests/CRC3D3.PostEffects.Plugin.Tests/CRC3D3.PostEffects.Plugin.Tests.csproj`（`../../src/Effects/SkyFogColor.cs` のリンクを足す）

**Interfaces:**
- Produces:

```csharp
// StylisticFogEffect.ColorSource の末尾（TextureRamp の後ろ）に足す
// ゲームの空のフォグ色を使う。濃さ（アルファ）だけ開始色・終了色から取る
Sky,

public static class SkyFogColor
{
    /// <summary>空の色の RGB と、設定の色のアルファを組み合わせて返す</summary>
    public static Color WithDensityOf(Color sky, Color setting);
}

// TimeOfDaySource へ足す
/// <summary>ゲームがいま使っているフォグの色（空に合わせて毎フレーム変わる）</summary>
public static Color skyFogColor { get; }   // RenderSettings.fogColor を返す
```

- エフェクト本体（`StylisticFogEffect.cs`）は原則変えない。例外: Task 4 の実機計測で、色が変わり続ける間の焼き直し（毎回 `new Color[width]`）による GC が問題になったときだけ、配列の使い回しに限って変えてよい。`Sky` は、ランプテクスチャでも「もう一方と共通」でもないので、既存の分岐でそのままグラデーションとして焼かれる。色が変わったフレームだけ焼き直す仕組み（`BakeGradient` の比較）もそのまま効く

- [ ] **Step 1: 失敗するテストを書く**

`SkyFogColorTests`:

```csharp
[Fact]
public void 色は空から濃さは設定から取る()
{
    var result = SkyFogColor.WithDensityOf(
        sky: new Color(1f, 0.48f, 0.11f, 0.4f),
        setting: new Color(0.2f, 0.3f, 0.4f, 0.75f));
    Assert.Equal(new Color(1f, 0.48f, 0.11f, 0.75f), result);
}
```

`PresetXmlTests`:

```csharp
[Fact]
public void フォグの色の指定の空に合わせるが保存して読み戻せる()
{
    var preset = new PostEffectsPreset();
    preset.stylisticFog.distanceColorSource = StylisticFogEffect.ColorSource.Sky;
    var sw = new StringWriter();
    PresetXml.Save(preset, sw);
    Assert.Contains("<distanceColorSource>Sky</distanceColorSource>", sw.ToString());
    var loaded = PresetXml.Load(new StringReader(sw.ToString()), out var error);
    Assert.Null(error);
    Assert.Equal(StylisticFogEffect.ColorSource.Sky, loaded.stylisticFog.distanceColorSource);
}

[Fact]
public void フォグの色の指定の既存の値の番号は変わらない()
{
    Assert.Equal(0, (int)StylisticFogEffect.ColorSource.Gradient);
    Assert.Equal(1, (int)StylisticFogEffect.ColorSource.CopyOther);
    Assert.Equal(2, (int)StylisticFogEffect.ColorSource.TextureRamp);
}
```

（番号のテストは、コンボボックスが `currentIndex = (int)current` で列挙値を添字として使っているため）

- [ ] **Step 2: テストが失敗することを見る**
- [ ] **Step 3: 列挙値・`SkyFogColor`・`TimeOfDaySource.skyFogColor` を足す**
- [ ] **Step 4: `StylisticFogController.ApplySetting` を変える**
  - 距離側: `setting.distanceColorSource == Sky` のとき、`component.distanceFirstColor`・`distanceLastColor` へ `SkyFogColor.WithDensityOf(TimeOfDaySource.skyFogColor, setting.distanceFirstColor / LastColor)` を書く。それ以外は従来どおり
  - 高さ側も同じ
  - `Capture`・`RestoreSetting` は変えない
- [ ] **Step 5: UI を変える**
  - `GetColorSourceName` に `Sky` → 「空に合わせる」を足す
  - `DrawColorSourceDetail`: `Sky` のとき、色の欄の代わりにスライダー 2 本「開始の濃さ」「終了の濃さ」（0〜1、既定は `DefaultFirstColor.a`・`DefaultLastColor.a`）を出す。値は開始色・終了色のアルファだけを書き換え、RGB は残す（他の指定へ戻したときに元の色が残るように）
- [ ] **Step 6: ビルド（警告 0）とテスト（143 件）**
- [ ] **Step 7: コミット** `feat: スタイリッシュフォグの色を空に合わせられるようにする`

### Task 4: 文書と実機確認

**Files:**
- Modify: `README.md`（使い方に 2 行: フォグの「空に合わせる」、ホワイトバランスの「時間帯で変える」）
- Modify: `docs/progress.md`（テスト件数 128 → 143、作業記録 1 行）
- Modify: `docs/crc-porting-notes.md`（時刻の取り方と、フォグ色の出どころを 1 節）
- Modify（ゲーム側、許可された範囲）: `D:\CRC 3D 3\BepInEx\plugins\CRC3D3.PostEffects.Plugin\PostEffects\Presets\製品版風.xml`

- [ ] **Step 1: 文書を更新する**
- [ ] **Step 2: `crc3d3-devbridge:restart-verify` の手順で配備して起動し、最新のスロットをロードする**（配備先と成果物の DLL のハッシュが一致すること）
- [ ] **Step 3: 実機で確かめる**（`eval_csharp`。セーブしない）
  - 時刻の動かし方: 最初に `dayNightCycle` の時刻・時刻の同期・進む速さの 3 つを REPL の変数へ控える。同期を外し、速さを 0 にしてから時刻を書く（同期を外しただけでは速さに従って進む）。確認が終わったら、途中で失敗した場合も含めて、同じインスタンスへ 3 つとも書き戻し、読み直して一致を見る
  - 昼（12 時）・夕方（日の入り前後）・夜（22 時）・深夜（2 時）で、フォグの色が `RenderSettings.fogColor` と一致し、`WhiteBalanceEffect.temperature` が設定の 3 値と重みから計算した値と一致する
  - フォグの組み合わせ: 「距離 = 空・高さ = もう一方と共通」「距離 = もう一方と共通・高さ = 空」「両方 = 空」「片方だけ有効で空」のどれでも、フォグが空の色になる
  - 元に戻ること: 「空に合わせる」→「グラデーション」、「時間帯で変える」オン → オフと戻すと、コンポーネントの色・色温度が設定値どおりに戻る。「空に合わせる」の間、設定の開始色・終了色の RGB と到達距離は変わらない
  - 既存の動き: 新しい項目を使わないプリセット（配備前の「製品版風」の控え）を読んだとき、フォグの色と色温度が設定値そのまま
  - 負荷: 時刻を早送りして色が変わり続ける状態で、フレーム時間と GC の回数（`System.GC.CollectionCount(0)` の増え方）を、グラデーション指定のときと比べる。目に見える差があれば Task 3 の例外に従って配列を使い回す
  - タイトル画面で例外が出ない（`LogOutput.log` にこのプラグインの名前空間を含むスタックトレースが無い）
  - 夜に画面が黒い霧で潰れていないかをスクリーンショットで見る
- [ ] **Step 4: 「製品版風」を更新する**（フォグの色の指定を「空に合わせる」、ホワイトバランスを「時間帯で変える」にし、昼・朝夕・夜の色温度をスクリーンショットを見ながら決めて、プラグインの保存機能で上書きする。これはユーザー個人の調整で、リポジトリの配布物には含めない。上書きの前に元のファイルをスクラッチへ控える）
- [ ] **Step 5: コミット** `docs: 時間帯に合わせるフォグとホワイトバランスの使い方を追記`

## レビュー却下メモ

- なし（plan-review の指摘 8 件をすべて取り込んだ）
