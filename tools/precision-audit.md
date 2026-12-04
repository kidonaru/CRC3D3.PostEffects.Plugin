# 色バッファの精度の監査

URP アセットの `hdrColorBufferPrecision` を `_32Bits`（R11G11B10）から `_64Bits`（ARGBHalf）へ変えたとき、
各エフェクトの見た目がどう変わるかを実機で撮り比べる手順。計画 `docs/superpowers/plans/2026-12-05-banding-dither.md` の Unit 1 で作り、Unit 2 で回し直す。

C# の断片は devbridge（MCP `crc3d3-devbridge`）の `eval_csharp` に 1 つずつ渡す。REPL はクラスの定義と、それを使う文を同じ呼び出しに書けないので、見出しごとに分けて渡す。
リポジトリのコードには入れない。

## 1. 基準の場面

| 項目 | 値 |
|---|---|
| セーブ | スロット 2（`SaveData002.save`、2026-12-01 03:54）。ロードだけ行う |
| 場所 | 砂浜のフィールド。空が画面の上半分を占める |
| カメラ | 位置 (−332.96, 1.59, −173.13)、回転 (0, 0, 0)、FOV 35（ロード直後の向き） |
| 解像度 | 1920×1080・ウィンドウ |
| 止めるもの | `Time.timeScale = 0`、カメラの `CameraMain`・`UltimateOrbitCamera`、`ScreenSpaceOverlay` のルートの Canvas（ゲームの UI。7 個） |
| プリセット | サンプルCRC。プラグインのウィンドウは閉じる |
| 空の矩形 | `--rect 1200,20,600,340`（雲・鳥・ヤシの木が入らない範囲） |

ロードは `CRC.Save.GameSaveManager.LoadFromFile(CRC.Save.GameSaveManager.GetSaveFilePath(2), null)`。完了は `GameSaveManager.IsLoading` が false で判定する。
ロードの後に次を定義して `Scene.Freeze()` を呼ぶ。終わったら `Scene.Unfreeze()` で戻す。

```csharp
public static class Scene {
  public static System.Collections.Generic.List<UnityEngine.Canvas> hidden = new System.Collections.Generic.List<UnityEngine.Canvas>();
  public static void Freeze() {
    UnityEngine.Time.timeScale = 0f;
    var cam = UnityEngine.Camera.main;
    ((UnityEngine.Behaviour)cam.GetComponent("CameraMain")).enabled = false;
    ((UnityEngine.Behaviour)cam.GetComponent("UltimateOrbitCamera")).enabled = false;
    cam.transform.position = new UnityEngine.Vector3(-332.96f, 1.59f, -173.13f);
    cam.transform.rotation = UnityEngine.Quaternion.Euler(0f, 0f, 0f);
    cam.fieldOfView = 35f;
    foreach (var c in UnityEngine.Object.FindObjectsOfType<UnityEngine.Canvas>())
      if (c.isRootCanvas && c.renderMode == UnityEngine.RenderMode.ScreenSpaceOverlay && c.enabled) { c.enabled = false; hidden.Add(c); }
  }
  public static void Unfreeze() {
    foreach (var c in hidden) if (c != null) c.enabled = true;
    hidden.Clear();
    var cam = UnityEngine.Camera.main;
    ((UnityEngine.Behaviour)cam.GetComponent("CameraMain")).enabled = true;
    ((UnityEngine.Behaviour)cam.GetComponent("UltimateOrbitCamera")).enabled = true;
    UnityEngine.Time.timeScale = 1f;
  }
}
```

## 2. 撮影の仕組み

行（名前・準備・待つフレーム数・撮る枚数）ごとに、32bit と 64bit で次を繰り返す。
プリセットを読み直す → 全エフェクトを OFF → 精度を書く → 10 フレーム待つ → 行の準備（エフェクトを ON にし、値を変える）→ 待つ → 3 フレームおきに撮る。
エフェクトを毎回 OFF から ON にするので、履歴を持つエフェクト（`MotionBlur`・TAA）も 32bit と 64bit で同じフレーム数だけ蓄積してから撮る。

撮影は `WaitForEndOfFrame` の後の `ScreenCapture.CaptureScreenshotAsTexture` で行い、PNG を同期で書く（`CaptureScreenshot` はファイルを書き終える時期が決まらないため）。

```csharp
public static class Audit {
  public static string status = "idle";
  public static string dir;
  public static System.Collections.Generic.List<System.Tuple<string, System.Action, int, int>> rows = new System.Collections.Generic.List<System.Tuple<string, System.Action, int, int>>();
  static CRC3D3.PostEffects.Plugin.PostEffectManager pm => CRC3D3.PostEffects.Plugin.PostEffectManager.instance;
  public static void Enable(string id) { pm.GetController(id).effectEnabled = true; }
  public static void AllOff() { foreach (var c in pm.controllers) c.effectEnabled = false; }
  public static void SetPrecision(bool high) {
    UnityEngine.Rendering.Universal.UniversalRenderPipeline.asset.hdrColorBufferPrecision = high
      ? UnityEngine.Rendering.Universal.HDRColorBufferPrecision._64Bits
      : UnityEngine.Rendering.Universal.HDRColorBufferPrecision._32Bits;
  }
  public static System.Collections.IEnumerator Shot(string name) {
    yield return new UnityEngine.WaitForEndOfFrame();
    var tex = UnityEngine.ScreenCapture.CaptureScreenshotAsTexture();
    System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
    UnityEngine.Object.Destroy(tex);
  }
  public static System.Collections.IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
  public static System.Collections.IEnumerator Run(string preset) {
    System.IO.Directory.CreateDirectory(dir);
    foreach (var row in rows) {
      foreach (var high in new[] { false, true }) {
        status = row.Item1 + (high ? " 64" : " 32");
        CRC3D3.PostEffects.Plugin.PresetManager.instance.LoadPreset(preset);
        AllOff();
        SetPrecision(high);
        yield return Frames(10);
        try { row.Item2(); } catch (System.Exception e) { status = "setup error " + row.Item1 + " " + e.Message; yield break; }
        yield return Frames(row.Item3);
        for (int k = 0; k < row.Item4; k++) {
          yield return Shot(row.Item1 + "_" + (high ? "64" : "32") + "_" + k);
          yield return Frames(3);
        }
      }
    }
    CRC3D3.PostEffects.Plugin.PresetManager.instance.LoadPreset(preset);
    SetPrecision(false);
    status = "done";
  }
}
```

## 3. 行

### 登録された全エフェクトと、設定・経路の行

`none`（エフェクトなし。精度そのものによる差の基準）と、`PostEffectManager` に登録された各エフェクトを 1 つずつ ON にする行。値はサンプルCRC にあればその値、無ければ既定値。
`motionBlur` だけ 60 フレーム待つ。どの行も 3 枚ずつ撮る（決定的かどうかは撮った 3 枚で確かめる）。

```csharp
Audit.dir = @"<スクラッチ>\shots";
Audit.rows.Clear();
Audit.rows.Add(System.Tuple.Create("none", (System.Action)(() => {}), 30, 3));
foreach (var c in CRC3D3.PostEffects.Plugin.PostEffectManager.instance.controllers) {
  var id = c.effectId;
  Audit.rows.Add(System.Tuple.Create(id, (System.Action)(() => Audit.Enable(id)), id == "motionBlur" ? 60 : 30, 3));
}
Audit.rows.Add(System.Tuple.Create("bloom-nosep", (System.Action)(() => { CRC3D3.PostEffects.Plugin.EffectSettings.instance.bloom.separation.enabled = false; Audit.Enable("bloom"); }), 30, 3));
Audit.rows.Add(System.Tuple.Create("depthOfField-dx11", (System.Action)(() => { CRC3D3.PostEffects.Plugin.EffectSettings.instance.depthOfField.useDX11Bokeh = true; Audit.Enable("depthOfField"); }), 30, 3));
foreach (CRC3D3.PostEffects.Plugin.AAMode m in System.Enum.GetValues(typeof(CRC3D3.PostEffects.Plugin.AAMode))) {
  var mode = m;
  Audit.rows.Add(System.Tuple.Create("antialiasing-" + mode, (System.Action)(() => { var a = CRC3D3.PostEffects.Plugin.EffectSettings.instance.antialiasing; a.method = CRC3D3.PostEffects.Plugin.AntialiasingMethod.PostEffect; a.mode = mode; Audit.Enable("antialiasing"); }), 30, 3));
}
Audit.rows.Add(System.Tuple.Create("antialiasing-Smaa", (System.Action)(() => { CRC3D3.PostEffects.Plugin.EffectSettings.instance.antialiasing.method = CRC3D3.PostEffects.Plugin.AntialiasingMethod.Smaa; Audit.Enable("antialiasing"); }), 30, 3));
Audit.rows.Add(System.Tuple.Create("antialiasing-Taa", (System.Action)(() => { CRC3D3.PostEffects.Plugin.EffectSettings.instance.antialiasing.method = CRC3D3.PostEffects.Plugin.AntialiasingMethod.Taa; Audit.Enable("antialiasing"); }), 30, 3));
```

`bloom` はサンプルCRC でキャラ・背景の分離が ON なので、分離の経路はこの行が通る。`bloom-nosep` は分離 OFF の経路。

### 効果が見える値に上げる行

サンプルCRC の値・既定値で画面が素通しと変わらない行（下の「素通しとの比べ方」で見つける）は、値を上げて撮り直す。別のフォルダに撮り、`none` も入れる。

```csharp
Audit.dir = @"<スクラッチ>\shots2";
Audit.rows.Clear();
System.Action<string, System.Action> add = (name, act) => Audit.rows.Add(System.Tuple.Create(name, act, 30, 3));
System.Func<CRC3D3.PostEffects.Plugin.EffectSettings> S = () => CRC3D3.PostEffects.Plugin.EffectSettings.instance;
add("none", () => {});
add("colorCorrectionCurves-boost", () => { S().colorCorrectionCurves.saturation = 1.8f; Audit.Enable("colorCorrectionCurves"); });
add("whiteBalance-boost", () => { S().whiteBalance.temperature = 40f; S().whiteBalance.tint = 20f; Audit.Enable("whiteBalance"); });
add("filmicBloom-boost", () => { S().filmicBloom.threshold = 0.6f; Audit.Enable("filmicBloom"); });
add("sunShafts-boost", () => { var s = S().sunShafts; s.followMainLight = false; s.sunPosX = -312.96f; s.sunPosY = 40f; s.sunPosZ = -73.13f; Audit.Enable("sunShafts"); });
add("lightShafts-boost", () => { var s = S().lightShafts; s.position = new UnityEngine.Vector3(-332.96f, 5f, -166f); s.eulerAngles = new UnityEngine.Vector3(90f, 0f, 0f); Audit.Enable("lightShafts"); });
add("depthOfField-boost", () => { S().depthOfField.focalLength = 30f; S().depthOfField.aperture = 20f; Audit.Enable("depthOfField"); });
add("depthOfField-dx11-boost", () => { S().depthOfField.focalLength = 30f; S().depthOfField.aperture = 20f; S().depthOfField.useDX11Bokeh = true; Audit.Enable("depthOfField"); });
add("digitalGlitch-boost", () => { S().digitalGlitch.intensity = 0.3f; Audit.Enable("digitalGlitch"); });
add("analogGlitch-boost", () => { var s = S().analogGlitch; s.scanLineJitter = 0.2f; s.colorDrift = 0.2f; s.horizontalShake = 0.05f; Audit.Enable("analogGlitch"); });
add("cinematicLensAberrations-boost", () => { var s = S().cinematicLensAberrations; s.distortionEnabled = true; s.distortionAmount = 30f; s.chromaticAberrationEnabled = true; s.chromaticAberrationAmount = 2f; s.vignetteEnabled = true; Audit.Enable("cinematicLensAberrations"); });
add("screenOverlay-boost", () => { var s = S().screenOverlay; s.source = CRC3D3.PostEffects.Plugin.ScreenOverlaySource.Color; s.blendMode = CRC3D3.PostEffects.Plugin.ScreenOverlayEffect.OverlayBlendMode.AlphaBlend; s.color = new UnityEngine.Color(1f, 0.5f, 0f, 1f); s.intensity = 0.4f; Audit.Enable("screenOverlay"); });
add("globalIllumination-boost", () => { S().globalIllumination.intensity = 3f; Audit.Enable("globalIllumination"); });
```

`depthOfField` の `focalLength` は 2 だと CoC がどこも 0 になり（`visualizeFocus` で真っ黒）、ぼけない。30 にする。

## 4. 実行

```csharp
CRC3D3.PostEffects.Plugin.Plugin.instance.StartCoroutine(Audit.Run("サンプルCRC"));
```

進み具合は `Audit.status` を読む（`done` で終わり）。1 行 6 枚で約 10 秒、全 63 行で約 10 分、画像は 1 枚 1.3〜1.5 MB。

## 5. 解析

```sh
python tools/banding-metrics.py --audit <スクラッチ>/shots
python tools/banding-metrics.py --audit <スクラッチ>/shots2
```

各セルは「画素の差の最大値 / 差が 2 を超える画素の数 / 差が基準の行の 32↔64 の最大を超える画素の数」。
「揺れ」は同じ精度で撮った 3 枚の全ての組で項目ごとに最大を取ったもの、「32↔64 の差」は 1 枚目どうしの比べ。

### 素通しとの比べ方

ポスト処理の後の段（`AfterPostProcess`）のエフェクトは、何もしなくても描画ホストの一時 RT を通る。32bit では一時 RT も R11G11B10 なので、通るだけで画面が変わる（`none` と素通しの差: 最大 8、差あり 885,893 画素。64bit では最大 1、差あり 0）。
効果が出ているかは、`none` ではなく素通しの行（テクスチャの無い `screenOverlay`）の 32bit と比べる。差あり画素がほぼ 0 の行は、値を上げる行に回す。

```sh
python tools/banding-metrics.py <スクラッチ>/shots/screenOverlay_32_0.png <スクラッチ>/shots/<行>_32_0.png
```

## 6. 入力のアルファ

R11G11B10 はアルファを持たず、読むと 1 になる。64bit では書かれたアルファがそのまま残る。
`LegacyEffectPass.debugProbe` で描画ホストの入力（`_tempA`）を `ARGBFloat` へ写して読むと、64bit では次のとおり。

- 不透明の後の段（`AfterOpaque`）: アルファ 0.42〜1.71、1 でない画素 549,501（26%）
- ポスト処理の後の段（`AfterPostProcess`）: 全画素 1、RGB の最大 0.996

```csharp
public static class AlphaProbe {
  public static string result = "";
  public static int remaining = 0;
  public static void Probe(CRC3D3.PostEffects.Plugin.LegacyEffectPass pass) {
    if (remaining <= 0) return;
    remaining--;
    var f = typeof(CRC3D3.PostEffects.Plugin.LegacyEffectPass).GetField("_tempA", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    var src = (UnityEngine.RenderTexture)f.GetValue(pass);
    var rt = UnityEngine.RenderTexture.GetTemporary(src.width, src.height, 0, UnityEngine.RenderTextureFormat.ARGBFloat);
    UnityEngine.Graphics.Blit(src, rt);
    var prev = UnityEngine.RenderTexture.active; UnityEngine.RenderTexture.active = rt;
    var tex = new UnityEngine.Texture2D(rt.width, rt.height, UnityEngine.TextureFormat.RGBAFloat, false);
    tex.ReadPixels(new UnityEngine.Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
    UnityEngine.RenderTexture.active = prev; UnityEngine.RenderTexture.ReleaseTemporary(rt);
    var px = tex.GetPixels(); UnityEngine.Object.Destroy(tex);
    float mn = 9, mx = -9; int ne1 = 0; float rmax = 0;
    foreach (var c in px) { mn = System.Math.Min(mn, c.a); mx = System.Math.Max(mx, c.a); if (System.Math.Abs(c.a - 1f) > 1e-3f) ne1++; rmax = System.Math.Max(rmax, System.Math.Max(c.r, System.Math.Max(c.g, c.b))); }
    result += $"stage={pass.stage} fmt={src.format} alpha min={mn} max={mx} a!=1:{ne1} rgbMax={rmax}\n";
  }
}
```

```csharp
// 段を選ぶため、その段のエフェクトを 1 つだけ ON にしておく（後の段なら sepia、不透明の後なら obscurance）
var p = typeof(CRC3D3.PostEffects.Plugin.LegacyEffectPass).GetProperty("debugProbe", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
p.SetValue(null, (System.Action<CRC3D3.PostEffects.Plugin.LegacyEffectPass>)AlphaProbe.Probe);
AlphaProbe.remaining = 1;
// 次のフレームの後で AlphaProbe.result を読む。終わったら p.SetValue(null, null)
```

不透明の後の段のエフェクト（`[ImageEffectOpaque]` と描画ホストの不透明の段: 間接光・環境遮蔽・輪郭の色にじみ・スタイリッシュフォグ・フォグ・パラフィン・距離フォグ・リムライト）は、アルファを読む場合だけ 64bit で振る舞いが変わる。
ソースのあるシェーダー（`unity/Assets/Shaders/`、参照元の `UnityProject/Assets/Shaders/`）を `.a` と `ColorMask` で検索した範囲では、入力のアルファは素通しするだけで、RGB の計算には使っていない。

## 7. 判定

色バッファを 64bit にすると、エフェクトが無くても画面のほぼ全体が明るくなる（`none` の 32↔64: 最大 21、差あり 1,933,835 画素、64bit − 32bit の平均 R +0.83・G +2.38・B +4.89）。
R11G11B10 への書き込みが値を切り捨てる向きに丸めるため（推測。差はどの画素でも 64bit の方が明るい）。だから「差あり画素の数」は、どの行でもほぼ全画素になり、それだけでは判定できない。
次の順で判定する。

1. 決定的でない行（3 枚の揺れの「基準の最大を超える画素」が 0 でない行）は、32↔64 の差が 32bit と 64bit の揺れの大きい方を超えたときだけ「差あり」とする
2. 決定的な行は、32↔64 の差の最大値と「基準の最大を超える画素」を見る。0 か少ない（数千以下）行は、入力の値の差がエフェクトの増幅（コントラスト・しきい値）で広がっただけとして「精度による差」とする
3. 大きい行は、32bit・64bit・差（4 倍）を並べた画像を見て、コードが入力の形式で分岐していないか（`source.format` を読む所）、アルファを読んでいないかを確かめる。分岐やアルファで見た目が変わる行が「直すもの」

並べた画像は 1 行あたり 32bit・64bit・差を 480×270 に縮めて横に並べる（スクラッチの `sheet.py`。リポジトリには入れない）。

## 8. 決定的でないエフェクト

コードから先に洗い出したもの。実測の揺れは台帳の表にある。

| エフェクト | 決定的でない理由 | 実測（`timeScale` 0） |
|---|---|---|
| `noiseAndGrain` | 描画ごとに `Random.value` | 揺れる |
| `digitalGlitch` | `Random.value`・`Time.frameCount` | 強度 0（既定）では効果なし。0.3 では揺れる |
| `analogGlitch` | `Time.time`・`Time.deltaTime` | `timeScale` 0 では止まり、揺れない |
| `isoline` | `Time.deltaTime` で模様が動く | `timeScale` 0 では止まり、揺れない |
| `motionBlur` | 前のフレームの蓄積 | 静止した場面では入力と同じ絵になり、揺れない |
| `antialiasing`（TAA） | ジッターと前のフレームの蓄積 | 揺れる |
| `depthOfField`（DX11 ボケ） | ボケの粒を追加バッファで描く順序 | わずかに揺れる（最大 16、差あり 108 画素） |

## 9. 後片付け

`Audit.Run` の最後でプリセットを読み直し、精度を `_32Bits` へ戻す。`debugProbe` は null に戻す。`Scene.Unfreeze()` を呼ぶ。
