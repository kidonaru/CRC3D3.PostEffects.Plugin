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

        /// <summary>source に掛けるときのブルーム本体の合成が Screen なら true (加算などは false)。キャラの外へ広がる光の重ね方を揃えるのに使う</summary>
        protected abstract bool UsesScreenBlend(TComponent component, RenderTexture source);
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
                _separatedEffect.usesScreenBlend = source => _component != null && UsesScreenBlend(_component, source);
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

        public Action<RenderTexture, RenderTexture, bool> renderRegion;
        public Func<RenderTexture, bool> usesScreenBlend;
        private Material _material;
        private Material _compositeMaterial;
        private bool _warned;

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
                _compositeMaterial.SetFloat("_ScreenBlend", usesScreenBlend != null && usesScreenBlend(source) ? 1f : 0f);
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
