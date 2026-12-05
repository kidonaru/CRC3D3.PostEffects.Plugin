using System;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public abstract class SeparatedBloomController<TComponent, TSetting> : EffectControllerBase<TComponent, TSetting>
        where TComponent : Behaviour
        where TSetting : class, new()
    {
        protected abstract BloomSeparationSetting separation { get; }
        protected abstract void ApplyCharacterSetting(TComponent component);
        protected abstract void RenderBloom(TComponent component, RenderTexture source, RenderTexture destination);

        /// <summary>ブルーム本体の合成が Screen なら true (加算などは false)。キャラの外へ広がる光の重ね方を揃えるのに使う</summary>
        protected abstract bool UsesScreenBlend(TComponent component);

        /// <summary>RenderBloomTexture でブルーム成分だけを作れる種類なら true。分離描画が全画面の描画を 1 回で済ませるのに使う</summary>
        protected virtual bool canRenderBloomTexture => false;

        /// <summary>
        /// source のブルーム成分 (合成前の光) を一時 RT に作って返し、合成に掛ける強さを intensity に入れる。解放は呼び出し側。
        /// 最初の半分への縮小は downsample で行うこと。作れなかったら null を返す
        /// </summary>
        protected virtual RenderTexture RenderBloomTexture(TComponent component, RenderTexture source,
            BloomEffect.HalfDownsample downsample, out float intensity)
        {
            intensity = 0f;
            return null;
        }
        private SeparatedBloomEffect _separatedEffect;

        // 分離はキャラマスクが使えるときだけ行う。使えない間は分離の設定が立っていても全体へ掛ける
        private bool isSeparating => separation.enabled && CharacterMask.isAvailable;

        public override void Prepare()
        {
            base.Prepare();
            if (_component != null && CharacterMask.isAvailable)
            {
                EnsureSeparatedEffect(_component);
            }
        }

        public override void Apply()
        {
            if (!isSeparating)
            {
                StopSeparation();
                base.Apply();
                return;
            }

            var component = GetOrAddComponent();
            if (component == null) return;
            component.enabled = false;
            EnsureSeparatedEffect(component).enabled = true;
        }

        // 分離描画用コンポーネントは本体の直後に並ぶよう、本体追加と同じタイミングで無効状態で追加する
        private SeparatedBloomEffect EnsureSeparatedEffect(TComponent component)
        {
            if (_separatedEffect == null)
            {
                _separatedEffect = component.gameObject.AddComponent<SeparatedBloomEffect>();
                _separatedEffect.renderRegion = RenderRegion;
                if (canRenderBloomTexture)
                {
                    _separatedEffect.renderRegionBloom = RenderRegionBloom;
                }
                _separatedEffect.usesScreenBlend = () => _component != null && UsesScreenBlend(_component);
                _separatedEffect.enabled = false;
            }
            return _separatedEffect;
        }

        private void RenderRegion(RenderTexture source, RenderTexture destination, bool character)
        {
            if (!(character ? separation.charactersEnabled : separation.backgroundEnabled))
            {
                Graphics.Blit(source, destination);
                return;
            }
            try
            {
                ApplySetting(_component);
                if (character) ApplyCharacterSetting(_component);
                RenderBloom(_component, source, destination);
            }
            finally
            {
                // 本体を有効のまま残す形は採らない。分離描画と本体の OnRenderImage で二重に掛かる
                _component.enabled = false;
            }
        }

        private RenderTexture RenderRegionBloom(RenderTexture source, bool character,
            BloomEffect.HalfDownsample downsample, out float intensity)
        {
            intensity = 0f;
            if (!(character ? separation.charactersEnabled : separation.backgroundEnabled))
            {
                return null;
            }
            try
            {
                ApplySetting(_component);
                if (character) ApplyCharacterSetting(_component);
                return RenderBloomTexture(_component, source, downsample, out intensity);
            }
            finally
            {
                // 本体を有効のまま残す形は採らない。分離描画と本体の OnRenderImage で二重に掛かる
                _component.enabled = false;
            }
        }

        private void StopSeparation()
        {
            if (_separatedEffect == null || !_separatedEffect.enabled) return;
            _separatedEffect.enabled = false;
            if (_component != null)
            {
                // 手動描画中に作られたマテリアルも通常の無効化処理で解放する。
                _component.enabled = true;
                _component.enabled = false;
            }
        }

        public override void Restore()
        {
            StopSeparation();
            base.Restore();
        }

        protected void DrawSeparation(GUIView view, float defaultIntensity, float defaultThreshold,
            float defaultRadius, float maxRadius, string radiusLabel)
        {
            var s = separation;
            var available = CharacterMask.isAvailable;
            var label = available ? "キャラと背景を別々に設定" : "キャラと背景を別々に設定（未対応）";
            view.DrawToggle(label, s.enabled, 300, 20, available, value =>
            {
                s.enabled = value;
                SetDirty();
            });
            if (!s.enabled || !available) return;

            view.DrawLabel("キャラ", -1, 20);
            view.DrawToggle("キャラのブルームを有効化", s.charactersEnabled, 300, 20,
                value => { s.charactersEnabled = value; SetDirty(); });
            DrawSlider(view, "キャラ強度", 0f, 10f, defaultIntensity, s.characterIntensity,
                value => s.characterIntensity = value);
            DrawSlider(view, "キャラしきい値", 0f, 3f, defaultThreshold, s.characterThreshold,
                value => s.characterThreshold = value);
            DrawSlider(view, "キャラ" + radiusLabel, 0f, maxRadius, defaultRadius, s.characterRadius,
                value => s.characterRadius = value);
            view.DrawLabel("品質・色・フレアなどは共通設定です", -1, 20);
            view.DrawHorizontalLine(Color.gray);
            view.DrawLabel("背景", -1, 20);
            view.DrawToggle("背景のブルームを有効化", s.backgroundEnabled, 300, 20,
                value => { s.backgroundEnabled = value; SetDirty(); });
        }
    }

    // 各ブルームの描画をマスク済み入力で実行する。キャラの画素にはキャラ側の結果だけを使い、背景の光を乗せない。
    // キャラから輪郭の外へ広がる光は残す。
    public class SeparatedBloomEffect : MonoBehaviour
    {
        private const string CompositeShaderAsset = "separatedbloomcompositeurp";
        private const string DirectShaderAsset = "separatedbloomdirecturp";
        private const int DirectMaxDownsamplePass = 0;
        private const int DirectAverageDownsamplePass = 1;
        private const int DirectCompositePass = 2;

        /// <summary>キャラ (true) か背景 (false) のブルーム成分を作って返す。その領域が無効か、作れなかったら null</summary>
        public delegate RenderTexture RegionBloomRenderer(RenderTexture source, bool character,
            BloomEffect.HalfDownsample downsample, out float intensity);

        public Action<RenderTexture, RenderTexture, bool> renderRegion;

        /// <summary>設定されていれば、領域ごとのブルーム成分だけを作って 1 回の全画面描画で重ねる。null なら renderRegion で領域ごとに全画面へ描く</summary>
        public RegionBloomRenderer renderRegionBloom;
        public Func<bool> usesScreenBlend;
        private Material _material;
        private Material _compositeMaterial;
        private Material _directMaterial;
        private readonly BloomEffect.HalfDownsample _downsampleCharacters;
        private readonly BloomEffect.HalfDownsample _downsampleBackground;
        private bool _directUnavailable;
        private bool _warned;

        public SeparatedBloomEffect()
        {
            // 描画のたびにラムダを作る形は採らない。毎フレーム割り当てが出る
            _downsampleCharacters = (source, half, highQuality) => DownsampleRegion(source, half, highQuality, true);
            _downsampleBackground = (source, half, highQuality) => DownsampleRegion(source, half, highQuality, false);
        }

        private void OnPreCull()
        {
            CharacterMask.Render(GetComponent<Camera>(), true);
        }

        private void OnDisable()
        {
            if (_material != null) DestroyImmediate(_material);
            _material = null;
            if (_compositeMaterial != null) DestroyImmediate(_compositeMaterial);
            _compositeMaterial = null;
            if (_directMaterial != null) DestroyImmediate(_directMaterial);
            _directMaterial = null;
            _directUnavailable = false;
        }

        private void DownsampleRegion(RenderTexture source, RenderTexture half, bool highQuality, bool character)
        {
            _directMaterial.SetFloat("_Characters", character ? 1f : 0f);
            Graphics.Blit(source, half, _directMaterial, highQuality ? DirectMaxDownsamplePass : DirectAverageDownsamplePass);
        }

        /// <summary>
        /// 領域ごとのブルーム成分を作り、1 回の全画面描画で source に重ねて destination へ書く。
        /// シェーダーが無くて描けなかったら false を返す (destination には何も書かない)
        /// </summary>
        private bool RenderDirect(RenderTexture source, RenderTexture destination)
        {
            if (_directMaterial == null)
            {
                // 描画のたびにシェーダーを引く形は採らない。引くたびにキャッシュのキーの文字列が割り当てられる
                if (_directUnavailable)
                {
                    return false;
                }
                var shader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, DirectShaderAsset);
                if (shader == null || !shader.isSupported)
                {
                    _directUnavailable = true;
                    return false;
                }
                _directMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            }

            RenderTexture characters = null, background = null;
            try
            {
                _directMaterial.SetTexture("_MaskTex", CharacterMask.texture);
                characters = renderRegionBloom(source, true, _downsampleCharacters, out var characterIntensity);
                background = renderRegionBloom(source, false, _downsampleBackground, out var backgroundIntensity);

                _directMaterial.SetTexture("_CharacterBloomTex", characters != null ? characters : (Texture)Texture2D.blackTexture);
                _directMaterial.SetTexture("_BackgroundBloomTex", background != null ? background : (Texture)Texture2D.blackTexture);
                _directMaterial.SetFloat("_CharacterIntensity", characters != null ? characterIntensity : 0f);
                _directMaterial.SetFloat("_BackgroundIntensity", background != null ? backgroundIntensity : 0f);
                _directMaterial.SetFloat("_ScreenBlend", usesScreenBlend != null && usesScreenBlend() ? 1f : 0f);
                _directMaterial.SetVector("_RegionRange", BloomEffect.StoredRange(source.format));
                Graphics.Blit(source, destination, _directMaterial, DirectCompositePass);
                return true;
            }
            finally
            {
                _directMaterial.SetTexture("_MaskTex", null);
                _directMaterial.SetTexture("_CharacterBloomTex", null);
                _directMaterial.SetTexture("_BackgroundBloomTex", null);
                if (characters != null) RenderTexture.ReleaseTemporary(characters);
                if (background != null) RenderTexture.ReleaseTemporary(background);
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var shader = EffectShaders.GetShader(EffectShaders.PostEffects, "SeparatedBloom");
            var compositeShader = EffectShaders.GetShader(EffectShaders.CrcPostEffects, CompositeShaderAsset);
            var shadersReady = shader != null && shader.isSupported && compositeShader != null && compositeShader.isSupported;
            if (!shadersReady || renderRegion == null || CharacterMask.texture == null)
            {
                if (!_warned)
                {
                    MTEUtils.LogError(shadersReady
                        ? "キャラ・背景ブルームのキャラマスクがこのカメラに描かれていないため、ブルームを掛けずに描きます"
                        : "キャラ・背景ブルームのシェーダーが利用できません。シェーダーバンドルを更新してください");
                    _warned = true;
                }
                Graphics.Blit(source, destination);
                return;
            }
            if (_material == null)
                _material = new Material(shader) { hideFlags = HideFlags.DontSave };
            if (_compositeMaterial == null)
                _compositeMaterial = new Material(compositeShader) { hideFlags = HideFlags.DontSave };

            RenderTexture input = null, characters = null, background = null;
            try
            {
                if (renderRegionBloom != null && RenderDirect(source, destination))
                {
                    _warned = false;
                    return;
                }

                input = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
                characters = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
                background = RenderTexture.GetTemporary(source.width, source.height, 0, source.format);
                _material.SetTexture("_MaskTex", CharacterMask.texture);
                _material.SetFloat("_Characters", 1f);
                Graphics.Blit(source, input, _material, 0);
                renderRegion(input, characters, true);

                _material.SetFloat("_Characters", 0f);
                Graphics.Blit(source, input, _material, 0);
                renderRegion(input, background, false);

                // 2 つの結果を足すだけの形 (参照元の合成) は採らない。背景の光がキャラの上に加算で乗り、キャラが白飛びする
                _compositeMaterial.SetTexture("_MaskTex", CharacterMask.texture);
                _compositeMaterial.SetTexture("_CharacterTex", characters);
                _compositeMaterial.SetTexture("_BackgroundTex", background);
                _compositeMaterial.SetFloat("_ScreenBlend", usesScreenBlend != null && usesScreenBlend() ? 1f : 0f);
                Graphics.Blit(source, destination, _compositeMaterial, 0);
                _warned = false;
            }
            catch (Exception e)
            {
                if (!_warned)
                {
                    MTEUtils.LogError("キャラ・背景ブルームの描画に失敗しました");
                    MTEUtils.LogException(e);
                    _warned = true;
                }
                Graphics.Blit(source, destination);
            }
            finally
            {
                _material.SetTexture("_MaskTex", null);
                if (_compositeMaterial != null)
                {
                    _compositeMaterial.SetTexture("_MaskTex", null);
                    _compositeMaterial.SetTexture("_CharacterTex", null);
                    _compositeMaterial.SetTexture("_BackgroundTex", null);
                }
                if (input != null) RenderTexture.ReleaseTemporary(input);
                if (characters != null) RenderTexture.ReleaseTemporary(characters);
                if (background != null) RenderTexture.ReleaseTemporary(background);
            }
        }
    }
}
