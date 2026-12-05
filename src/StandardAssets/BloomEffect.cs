using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 1/4 解像度で明部を抜き出してぼかし、レンズフレアを足して元画像へ合成するブルーム。
    /// 旧 Standard Assets の Bloom と同じ公開フィールド・列挙型を持つ (シェーダーは imageeffects バンドルの
    /// blurandflaresshader・brightpassfiltershader・lensflareshader・screenblendshader)
    /// </summary>
    public class BloomEffect : MonoBehaviour
    {
        /// <summary>XML に名前で保存されるので、名前と並びを変えない</summary>
        public enum LensFlareStyle
        {
            Ghosting,
            Anamorphic,
            Combined,
        }

        public enum TweakMode
        {
            Basic,
            Complex,
        }

        /// <summary>XML に名前で保存されるので、名前と並びを変えない</summary>
        public enum HDRBloomMode
        {
            Auto,
            On,
            Off,
        }

        /// <summary>XML に名前で保存されるので、名前と並びを変えない。値は screenblendshader の合成パス番号</summary>
        public enum BloomScreenBlendMode
        {
            Screen,
            Add,
        }

        public enum BloomQuality
        {
            Cheap,
            High,
        }

        // ぼかしの広がりを画面サイズに依らない値にするための基準幅
        private const float OneOverBaseSize = 1f / 512f;
        private const int MaxBlurIterations = 10;
        // 合成元が 4 px 未満だと 1/4 解像度のバッファが作れない
        private const int MinSourceSize = 4;

        /// <summary>ARGB64 を描画先にできるか。最初の Render (メインスレッド) で 1 回だけ問い合わせて覚える</summary>
        private static bool? _argb64Supported;

        // screenblendshader のパス
        private const int DownsamplePass = 2;
        private const int VignetteCopyPass = 3;
        private const int SmoothDownsamplePass = 6;
        private const int VignetteInPlacePass = 7;
        private const int AddPass = 9;
        private const int MaxPass = 10;

        // blurandflaresshader のパス
        private const int StretchPass = 1;
        private const int FlareCutPass = 2;
        private const int FlarePostPass = 3;
        private const int BlurPass = 4;

        public TweakMode tweakMode = TweakMode.Basic;
        public BloomScreenBlendMode screenBlendMode = BloomScreenBlendMode.Add;
        /// <summary>
        /// HDR として扱う (加算合成と ARGBHalf の作業バッファ) か。On だけが HDR で、Auto は CRC の色が LDR として
        /// 作られているので、色バッファの形式に関わらず Off と同じく LDR として扱う
        /// </summary>
        public HDRBloomMode hdr = HDRBloomMode.Auto;
        public float sepBlurSpread = 2.5f;
        public BloomQuality quality = BloomQuality.High;
        public float bloomIntensity = 0.5f;
        public float bloomThreshhold = 0.5f;
        public Color bloomThreshholdColor = Color.white;
        public int bloomBlurIterations = 2;

        public int hollywoodFlareBlurIterations = 2;
        public float flareRotation = 0f;
        public LensFlareStyle lensflareMode = LensFlareStyle.Anamorphic;
        public float hollyStretchWidth = 2.5f;
        public float lensflareIntensity = 0f;
        public float lensflareThreshhold = 0.3f;
        public float lensFlareSaturation = 0.75f;
        public Color flareColorA = new Color(0.4f, 0.4f, 0.8f, 0.75f);
        public Color flareColorB = new Color(0.4f, 0.8f, 0.8f, 0.75f);
        public Color flareColorC = new Color(0.8f, 0.4f, 0.8f, 0.75f);
        public Color flareColorD = new Color(0.8f, 0.4f, 0f, 0.75f);

        /// <summary>フレアの縁を落とすマスク。null なら縁を落とさない</summary>
        public Texture2D lensFlareVignetteMask;

        public Shader lensFlareShader;
        public Shader screenBlendShader;
        public Shader blurAndFlaresShader;
        public Shader brightPassFilterShader;

        private Material _lensFlare;
        private Material _screenBlend;
        private Material _blurAndFlares;
        private Material _brightPass;

        private void OnDisable()
        {
            ReleaseMaterials();
        }

        private void OnDestroy()
        {
            ReleaseMaterials();
        }

        private void ReleaseMaterials()
        {
            ImageEffectMaterials.Release(ref _lensFlare);
            ImageEffectMaterials.Release(ref _screenBlend);
            ImageEffectMaterials.Release(ref _blurAndFlares);
            ImageEffectMaterials.Release(ref _brightPass);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            Render(source, destination);
        }

        /// <summary>
        /// 分離描画用の、source を半分の大きさの half へ縮める処理の差し替え。
        /// highQuality なら 2×2 画素の最大、そうでなければ平均を書くこと (差し替えない場合の縮小と同じ結果)
        /// </summary>
        public delegate void HalfDownsample(RenderTexture source, RenderTexture half, bool highQuality);

        /// <summary>
        /// source にブルームを掛けて destination へ書く。コンポーネントが無効でも描ける。
        /// シェーダーが揃わないときと source が小さすぎるときは素通しする
        /// </summary>
        public void Render(RenderTexture source, RenderTexture destination)
        {
            var bloom = RenderBloomTexture(source);
            if (bloom == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var screenBlend = ImageEffectMaterials.Ensure(ref _screenBlend, screenBlendShader);
            try
            {
                screenBlend.SetFloat("_Intensity", bloomIntensity);
                screenBlend.SetTexture("_ColorBuffer", source);
                Graphics.Blit(bloom, destination, screenBlend, (int)(usesScreenBlend ? BloomScreenBlendMode.Screen : BloomScreenBlendMode.Add));
            }
            finally
            {
                screenBlend.SetTexture("_ColorBuffer", null);
                RenderTexture.ReleaseTemporary(bloom);
            }
        }

        /// <summary>
        /// source のブルーム成分 (強さを掛けて合成する前の光) を一時 RT に作って返す。解放は呼び出し側が行う。
        /// コンポーネントが無効でも描ける。シェーダーが揃わないときと source が小さすぎるときは null を返す。
        /// downsampleToHalf を渡すと、最初の半分への縮小をそれで行う (キャラ・背景の分離描画用)
        /// </summary>
        public RenderTexture RenderBloomTexture(RenderTexture source, HalfDownsample downsampleToHalf = null)
        {
            var lensFlare = ImageEffectMaterials.Ensure(ref _lensFlare, lensFlareShader);
            var screenBlend = ImageEffectMaterials.Ensure(ref _screenBlend, screenBlendShader);
            var blurAndFlares = ImageEffectMaterials.Ensure(ref _blurAndFlares, blurAndFlaresShader);
            var brightPass = ImageEffectMaterials.Ensure(ref _brightPass, brightPassFilterShader);
            if (lensFlare == null || screenBlend == null || blurAndFlares == null || brightPass == null ||
                source.width < MinSourceSize || source.height < MinSourceSize)
            {
                return null;
            }

            var format = isHdr
                ? RenderTextureFormat.ARGBHalf
                : LdrWorkFormat(source.format, Argb64Supported());
            var highQuality = quality > BloomQuality.Cheap;
            var widthOverHeight = source.width / (float)source.height;

            var quarter = ImageEffectMaterials.GetTemporary(source.width / 4, source.height / 4, format);
            var bloom = ImageEffectMaterials.GetTemporary(quarter.width, quarter.height, format);
            try
            {
                Downsample(source, quarter, screenBlend, format, highQuality, downsampleToHalf);
                BrightFilter(brightPass, bloomThreshhold * bloomThreshholdColor, quarter, bloom);
                bloom = Blur(bloom, quarter, blurAndFlares, screenBlend, format, widthOverHeight, highQuality);

                if (lensflareIntensity > Mathf.Epsilon)
                {
                    AddLensFlares(bloom, quarter, lensFlare, screenBlend, blurAndFlares, brightPass, format, widthOverHeight, highQuality);
                }

                var result = bloom;
                if (highQuality)
                {
                    result = ImageEffectMaterials.GetTemporary(source.width / 2, source.height / 2, format);
                    try
                    {
                        Graphics.Blit(bloom, result);
                    }
                    catch
                    {
                        RenderTexture.ReleaseTemporary(result);
                        throw;
                    }
                }
                else
                {
                    bloom = null;
                }
                return result;
            }
            finally
            {
                RenderTexture.ReleaseTemporary(quarter);
                if (bloom != null)
                {
                    RenderTexture.ReleaseTemporary(bloom);
                }
            }
        }

        private static bool Argb64Supported()
        {
            // 描画ごとに問い合わせる案は採らない。SupportsRenderTextureFormat は列挙値をボックス化し、毎フレーム割り当てが出る
            if (!_argb64Supported.HasValue)
            {
                _argb64Supported = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB64);
            }
            return _argb64Supported.Value;
        }

        /// <summary>
        /// LDR の作業バッファには、入力が ARGBHalf かつ ARGB64 が使えるなら ARGB64、それ以外は既定の形式 (8bit) を返す。
        /// 浮動小数の形式は返さない
        /// </summary>
        public static RenderTextureFormat LdrWorkFormat(RenderTextureFormat sourceFormat, bool argb64Supported)
        {
            // ARGBHalf は採らない。1 を超える値が残り、Screen 合成の式が破綻して明るい所の見え方が変わる
            return sourceFormat == RenderTextureFormat.ARGBHalf && argb64Supported
                ? RenderTextureFormat.ARGB64
                : RenderTextureFormat.Default;
        }

        /// <summary>
        /// format の RT に書いた値が保たれる範囲 (x = 下限、y = 上限)。
        /// 符号つきの浮動小数は切り詰めず、符号なしの浮動小数は負だけ、それ以外 (整数の形式) は [0, 1] に切り詰める
        /// </summary>
        public static Vector2 StoredRange(RenderTextureFormat format)
        {
            switch (format)
            {
                case RenderTextureFormat.ARGBHalf:
                case RenderTextureFormat.ARGBFloat:
                    return new Vector2(float.MinValue, float.MaxValue);
                case RenderTextureFormat.RGB111110Float:
                    return new Vector2(0f, float.MaxValue);
                default:
                    return new Vector2(0f, 1f);
            }
        }

        /// <summary>合成が Screen なら true (HDR では常に加算)</summary>
        // HDR で Screen 合成は採らない。1 を超える明るさで式が破綻し、色が反転する
        public bool usesScreenBlend => !isHdr && screenBlendMode == BloomScreenBlendMode.Screen;

        // 入力の形式 (ARGBHalf・ARGBFloat なら HDR) で決める参照元の Auto は採らない。色バッファを 64bit にすると
        // 加算合成に切り替わり、Screen 合成前提のプリセットで空が飽和しキャラが白飛びする
        private bool isHdr => hdr == HDRBloomMode.On;

        private static void Downsample(RenderTexture source, RenderTexture quarter, Material screenBlend,
            RenderTextureFormat format, bool highQuality, HalfDownsample downsampleToHalf)
        {
            var half = ImageEffectMaterials.GetTemporary(source.width / 2, source.height / 2, format);
            try
            {
                if (downsampleToHalf != null)
                {
                    downsampleToHalf(source, half, highQuality);
                }
                else if (highQuality)
                {
                    Graphics.Blit(source, half, screenBlend, DownsamplePass);
                }
                else
                {
                    Graphics.Blit(source, half);
                }

                if (!highQuality)
                {
                    Graphics.Blit(half, quarter, screenBlend, SmoothDownsamplePass);
                    return;
                }

                var down = ImageEffectMaterials.GetTemporary(quarter.width, quarter.height, format);
                try
                {
                    Graphics.Blit(half, down, screenBlend, DownsamplePass);
                    Graphics.Blit(down, quarter, screenBlend, SmoothDownsamplePass);
                }
                finally
                {
                    RenderTexture.ReleaseTemporary(down);
                }
            }
            finally
            {
                RenderTexture.ReleaseTemporary(half);
            }
        }

        /// <summary>
        /// bloom をぼかした一時 RT を返す。入力の bloom は解放され、work の内容は上書きされる。
        /// 戻り値の解放は呼び出し側が行う。
        /// </summary>
        private RenderTexture Blur(RenderTexture bloom, RenderTexture work, Material blurAndFlares, Material screenBlend,
            RenderTextureFormat format, float widthOverHeight, bool highQuality)
        {
            var iterations = Mathf.Clamp(bloomBlurIterations, 1, MaxBlurIterations);
            for (var i = 0; i < iterations; i++)
            {
                var spread = (1f + i * 0.25f) * sepBlurSpread;
                bloom = BlurOnce(bloom, blurAndFlares, format, new Vector4(0f, spread * OneOverBaseSize, 0f, 0f));
                bloom = BlurOnce(bloom, blurAndFlares, format, new Vector4(spread / widthOverHeight * OneOverBaseSize, 0f, 0f, 0f));

                if (!highQuality)
                {
                    continue;
                }
                if (i == 0)
                {
                    Clear(work);
                    Graphics.Blit(bloom, work);
                }
                else
                {
                    Graphics.Blit(bloom, work, screenBlend, MaxPass);
                }
            }

            if (highQuality)
            {
                Clear(bloom);
                Graphics.Blit(work, bloom, screenBlend, SmoothDownsamplePass);
            }
            return bloom;
        }

        private static RenderTexture BlurOnce(RenderTexture from, Material blurAndFlares, RenderTextureFormat format, Vector4 offsets)
        {
            var to = ImageEffectMaterials.GetTemporary(from.width, from.height, format);
            blurAndFlares.SetVector("_Offsets", offsets);
            Graphics.Blit(from, to, blurAndFlares, BlurPass);
            RenderTexture.ReleaseTemporary(from);
            return to;
        }

        private void AddLensFlares(RenderTexture bloom, RenderTexture work, Material lensFlare, Material screenBlend,
            Material blurAndFlares, Material brightPass, RenderTextureFormat format, float widthOverHeight, bool highQuality)
        {
            var flares = ImageEffectMaterials.GetTemporary(bloom.width, bloom.height, format);
            try
            {
                if (lensflareMode == LensFlareStyle.Ghosting)
                {
                    BrightFilter(brightPass, lensflareThreshhold, bloom, flares);
                    if (highQuality)
                    {
                        blurAndFlares.SetVector("_Offsets", new Vector4(0f, 1.5f / work.height, 0f, 0f));
                        Clear(work);
                        Graphics.Blit(flares, work, blurAndFlares, BlurPass);
                        blurAndFlares.SetVector("_Offsets", new Vector4(1.5f / work.width, 0f, 0f, 0f));
                        Clear(flares);
                        Graphics.Blit(work, flares, blurAndFlares, BlurPass);
                    }
                    Vignette(screenBlend, flares, flares);
                    BlendFlares(lensFlare, flares, bloom);
                    return;
                }

                var rotX = Mathf.Cos(flareRotation);
                var rotY = Mathf.Sin(flareRotation);
                var stretch = hollyStretchWidth / widthOverHeight * OneOverBaseSize;

                blurAndFlares.SetVector("_Offsets", new Vector4(rotX, rotY, 0f, 0f));
                blurAndFlares.SetVector("_Threshhold", new Vector4(lensflareThreshhold, 1f, 0f, 0f));
                blurAndFlares.SetVector("_TintColor", (Vector4)flareColorA * flareColorA.a * lensflareIntensity);
                blurAndFlares.SetFloat("_Saturation", lensFlareSaturation);
                Graphics.Blit(bloom, work, blurAndFlares, FlareCutPass);
                Graphics.Blit(work, flares, blurAndFlares, FlarePostPass);

                blurAndFlares.SetVector("_Offsets", new Vector4(rotX * stretch, rotY * stretch, 0f, 0f));
                blurAndFlares.SetFloat("_StretchWidth", hollyStretchWidth);
                Graphics.Blit(flares, work, blurAndFlares, StretchPass);
                blurAndFlares.SetFloat("_StretchWidth", hollyStretchWidth * 2f);
                Graphics.Blit(work, flares, blurAndFlares, StretchPass);
                blurAndFlares.SetFloat("_StretchWidth", hollyStretchWidth * 4f);
                Graphics.Blit(flares, work, blurAndFlares, StretchPass);

                var blurStretch = hollyStretchWidth * 2f / widthOverHeight * OneOverBaseSize;
                blurAndFlares.SetVector("_Offsets", new Vector4(rotX * blurStretch, rotY * blurStretch, 0f, 0f));
                var flareIterations = Mathf.Clamp(hollywoodFlareBlurIterations, 0, MaxBlurIterations);
                for (var i = 0; i < flareIterations; i++)
                {
                    Graphics.Blit(work, flares, blurAndFlares, BlurPass);
                    Graphics.Blit(flares, work, blurAndFlares, BlurPass);
                }

                if (lensflareMode == LensFlareStyle.Combined)
                {
                    Vignette(screenBlend, work, flares);
                    BlendFlares(lensFlare, flares, work);
                }
                AddTo(screenBlend, 1f, work, bloom);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(flares);
            }
        }

        private static void Clear(RenderTexture target)
        {
            Graphics.SetRenderTarget(target);
            GL.Clear(false, true, Color.black);
        }

        private static void AddTo(Material screenBlend, float intensity, RenderTexture from, RenderTexture to)
        {
            screenBlend.SetFloat("_Intensity", intensity);
            Graphics.Blit(from, to, screenBlend, AddPass);
        }

        private void BlendFlares(Material lensFlare, RenderTexture from, RenderTexture to)
        {
            lensFlare.SetVector("colorA", (Vector4)flareColorA * lensflareIntensity);
            lensFlare.SetVector("colorB", (Vector4)flareColorB * lensflareIntensity);
            lensFlare.SetVector("colorC", (Vector4)flareColorC * lensflareIntensity);
            lensFlare.SetVector("colorD", (Vector4)flareColorD * lensflareIntensity);
            Graphics.Blit(from, to, lensFlare);
        }

        private static void BrightFilter(Material brightPass, float threshold, RenderTexture from, RenderTexture to)
        {
            brightPass.SetVector("_Threshhold", new Vector4(threshold, threshold, threshold, threshold));
            Graphics.Blit(from, to, brightPass, 0);
        }

        private static void BrightFilter(Material brightPass, Color threshold, RenderTexture from, RenderTexture to)
        {
            brightPass.SetVector("_Threshhold", threshold);
            Graphics.Blit(from, to, brightPass, 1);
        }

        private void Vignette(Material screenBlend, RenderTexture from, RenderTexture to)
        {
            if (lensFlareVignetteMask != null)
            {
                screenBlend.SetTexture("_ColorBuffer", lensFlareVignetteMask);
                if (from == to)
                {
                    Graphics.Blit(null, to, screenBlend, VignetteInPlacePass);
                }
                else
                {
                    Graphics.Blit(from, to, screenBlend, VignetteCopyPass);
                }
                return;
            }

            if (from != to)
            {
                Clear(to);
                Graphics.Blit(from, to);
            }
        }
    }
}
