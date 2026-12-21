# Third-Party Notices

CRC3D3.PostEffects.Plugin は、以下の第三者のソフトウェアを含むか、それをもとにしています。
ライセンスの全文は同梱の `assets/PostEffects/License`（配備先では `PostEffects\License`）にもあります。

## プラグインのソースコード

### COM3D2.MotionTimelineEditor.Plugin（MTEUtils）

- 出典: https://github.com/kidonaru/COM3D2.MotionTimelineEditor.Plugin
- 対象: `src/MTEUtils/` の複製したファイル
- ライセンス: MIT License（全文は `src/MTEUtils/LICENSE`）
- Copyright (c) 2026 kidonaru

### COM3D25.PostEffects.Plugin

- 出典: https://github.com/kidonaru/COM3D25.PostEffects.Plugin
- 対象: `src/` のエフェクトの controller・設定・プリセットの読み書き・SceneCapture の取り込み（`src/Manager/SceneCaptureImporter.cs`）と、プラグインのオリジナルのエフェクト
- ライセンス: MIT License（本プラグインと同じ。`LICENSE`）
- 本プラグインの移植元で、作者が同じ

### 旧 Standard Assets のエフェクトのクラス

COM3D2 ではゲーム本体が持っていた旧 Standard Assets（Unity Technologies）のイメージエフェクトのクラス
（Grayscale・ContrastEnhance・Fisheye・MotionBlur・NoiseAndGrain・TiltShiftHdr・Bloom・ScreenOverlay・
AntialiasingAsPostEffect・Blur）は、再配布してよいと書面で確かめられなかったため、原本を含めていません。
同じ公開フィールドを持つクラスを本プラグインで新たに書いています（`src/StandardAssets/`）。

### CORTAO

- 出典: https://github.com/theagentd/CORTAO （v1.0.3）
- 対象: `unity/Assets/Shaders/CORTAO/` のヘッダー（原本の `.h` を拡張子と include の行だけ変えて同梱。`crcposteffects` に入る）と、遮蔽体のテーブル `src/Resources/CortaoOccluderLut16.bin`（原本の `tables/occluder/24x24x16x16_R16_UNORM.bin`。DLL に埋め込む）
- ライセンス: MIT License（全文は `unity/Assets/Shaders/CORTAO/LICENSE.txt`）
- Copyright (c) 2026 Daniel Isheden

### GT7 Tone Mapping

- [Polyphony Digital の公開実装](https://blog.selfshadow.com/publications/s2025-shading-course/pdi/supplemental/gt7_tone_mapping.cpp) の SDR モードと ICtCp による彩度調整を `crcposteffects` の `GT7ToneMap.shader` と `GT7ToneMapEffect.cs` に移植。
- MIT License（本文は下記）
- Copyright (c) 2025 Polyphony Digital Inc.

## 同梱のシェーダーバンドル（`assets/PostEffects/Shaders/`）

| バンドル | 出典 | ライセンス |
|---|---|---|
| `kino` | Keijiro Takahashi 氏の Kino シリーズ（KinoObscurance・KinoBokeh・KinoGlitch・KinoIsoline・KinoStreak・KinoRamp。https://github.com/keijiro ） | MIT License。Copyright (c) 2015-2017 Keijiro Takahashi、KinoBokeh は Copyright (C) 2016 Unity Technologies も |
| `cinematic` | Unity Technologies の Cinematic Image Effects（https://bitbucket.org/Unity-Technologies/cinematic-image-effects ） | MIT License。Copyright (c) 2014-2015, Unity Technologies |
| `lightshafts` | Robert Cupisz 氏の LightShafts（https://github.com/robertcupisz/LightShafts ） | Public domain |
| `posteffects` | COM3D25.PostEffects.Plugin のオリジナル。PostEffect・GTToneMap は COM3D2.MotionTimelineEditor.Plugin から移植。CasSharpen は AMD FidelityFX CAS（https://github.com/GPUOpen-Effects/FidelityFX-CAS 、MIT License、Copyright (c) 2017-2019 Advanced Micro Devices, Inc.）のアルゴリズムを参考に独自に記述（原典のコードは含まない） | MIT License |
| `imageeffects` | Unity の旧 Standard Assets (Effects) のシェーダー。Copyright (c) Unity Technologies | ライセンスの記載は無い。移植元の COM3D25.PostEffects.Plugin と同じ形で同梱 |
| `filmic` | 出典の記載が無い。中身は Cinematic Image Effects と Kino Streak に近い | ライセンスの記載は無い。移植元と同じ形で同梱 |
| `crcposteffects` | 本プラグインのオリジナル（CRC 3D 3 の URP 向けに書いたキャラマスク・深度の写し・光の筋のライト視点の深度など。ソースは `unity/Assets/Shaders/`）。環境遮蔽の CORTAO の compute shader は、上記の CORTAO のヘッダーを含む。間接光 (GI) のシェーダー（`ScreenSpaceGiUrp.shader`）は、Therrien・Levesque・Gilet "Screen Space Indirect Lighting with Visibility Bitmask"（https://arxiv.org/abs/2301.11376 ）の手法を論文の式から独自に記述したもので、第三者のコードは含まない。| MIT License（本プラグインと同じ）。CORTAO の部分は CORTAO の MIT License |

## MIT License の本文

```
Permission is hereby granted, free of charge, to any person obtaining a copy of this software and
associated documentation files (the "Software"), to deal in the Software without restriction, including
without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the
following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial
portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT
LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO
EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER
IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR
THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```
