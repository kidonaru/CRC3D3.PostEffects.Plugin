using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class ScreenOverlayController : EffectControllerBase<ScreenOverlayEffect, ScreenOverlaySetting>
    {
        public override string effectName => "オーバーレイ";

        protected override ScreenOverlaySetting setting
        {
            get => settings.screenOverlay;
            set => settings.screenOverlay = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        private readonly TextureFileCache _textureCache = new TextureFileCache(TextureFileCache.SUB_DIR_OVERLAY);

        // カラーソース用の 1x1 単色テクスチャ。全テクセル同色なので UV 変換やフィルタの影響を受けない。
        // コントローラはプロセス寿命の間 1 個だけなので、破棄せず使い回す
        private Texture2D _solidTexture;
        private Color32 _solidColor;

        protected override void ApplySetting(ScreenOverlayEffect component)
        {
            if (component.overlayShader == null)
            {
                component.overlayShader = EffectShaders.GetShader(EffectShaders.ImageEffects, "overlayshader");
            }
            component.blendMode = setting.blendMode;
            component.intensity = setting.intensity;
            component.texture = setting.source == ScreenOverlaySource.Color
                ? GetSolidTexture(GetOverlayColor(setting))
                : _textureCache.GetOrLoad(setting.texturePath);
        }

        /// <summary>
        /// カラーソースで渡す色。AlphaBlend はシェーダーが強度を見ず α だけで混ぜるため、
        /// 「強度 0→1 で色へフェード」の操作にそろうよう α に強度を掛けて渡す
        /// </summary>
        private static Color GetOverlayColor(ScreenOverlaySetting s)
        {
            var color = s.color;
            if (s.blendMode == ScreenOverlayEffect.OverlayBlendMode.AlphaBlend)
            {
                color.a = Mathf.Clamp01(color.a * s.intensity);
            }
            return color;
        }

        // ApplySetting は有効中に毎フレーム呼ばれるため、色が変わったときだけ書き直す。
        // テクスチャは RGBA32 なので、比較も同じ 8bit 精度 (Color32) で行う
        private Texture2D GetSolidTexture(Color32 color)
        {
            if (_solidTexture == null)
            {
                _solidTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Point,
                    name = "PostEffects ScreenOverlay Solid",
                };
            }
            else if (_solidColor.r == color.r && _solidColor.g == color.g &&
                _solidColor.b == color.b && _solidColor.a == color.a)
            {
                return _solidTexture;
            }

            _solidColor = color;
            _solidTexture.SetPixels32(new[] { color });
            _solidTexture.Apply(false);
            return _solidTexture;
        }

        private Texture2D _capturedTexture;

        protected override void Capture(ScreenOverlayEffect component)
        {
            _capturedEnabled = component.enabled;
            _capturedSetting.blendMode = component.blendMode;
            _capturedSetting.intensity = component.intensity;
            _capturedTexture = component.texture;
        }

        protected override void RestoreSetting(ScreenOverlayEffect component)
        {
            component.enabled = _capturedEnabled;
            component.blendMode = _capturedSetting.blendMode;
            component.intensity = _capturedSetting.intensity;
            component.texture = _capturedTexture;
        }

        private GUIComboBox<ScreenOverlayEffect.OverlayBlendMode> _blendModeComboBox = new GUIComboBox<ScreenOverlayEffect.OverlayBlendMode>
        {
            items = MTEUtils.GetEnumValues<ScreenOverlayEffect.OverlayBlendMode>(),
            getName = (mode, _) => mode.ToString(),
            buttonSize = new Vector2(100, 20),
        };

        private static readonly string[] SourceNames = { "テクスチャ", "カラー" };

        private GUIComboBox<ScreenOverlaySource> _sourceComboBox = new GUIComboBox<ScreenOverlaySource>
        {
            items = MTEUtils.GetEnumValues<ScreenOverlaySource>(),
            getName = (source, _) => SourceNames[(int)source],
            buttonSize = new Vector2(100, 20),
        };

        public override void DrawContent(GUIView view)
        {
            view.BeginHorizontal();
            {
                view.DrawLabel("ブレンドモード", 100, 20);
                _blendModeComboBox.currentIndex = (int)setting.blendMode;
                _blendModeComboBox.onSelected = (mode, _) => { setting.blendMode = mode; SetDirty(); };
                _blendModeComboBox.DrawButton(view);
            }
            view.EndLayout();

            view.BeginHorizontal();
            {
                view.DrawLabel("ソース", 100, 20);
                _sourceComboBox.currentIndex = (int)setting.source;
                _sourceComboBox.onSelected = (source, _) => { setting.source = source; SetDirty(); };
                _sourceComboBox.DrawButton(view);
            }
            view.EndLayout();

            view.DrawSliderValue(new GUIView.SliderOption
            {
                label = "強度",
                labelWidth = 80,
                width = -1,
                min = 0f,
                max = 3f,
                step = 0.01f,
                defaultValue = 1f,
                value = setting.intensity,
                onChanged = value => { setting.intensity = value; SetDirty(); },
            });

            var isAlphaBlend = setting.blendMode == ScreenOverlayEffect.OverlayBlendMode.AlphaBlend;
            if (setting.source == ScreenOverlaySource.Color)
            {
                // ラベルはカラーピッカーの同定キーを兼ねるため、他エフェクトの「色」と衝突しない名前にする
                view.DrawColor(view.GetColorFieldCache("オーバーレイ色", true), setting.color, Color.black,
                    value => { setting.color = value; SetDirty(); });
                view.DrawLabel(isAlphaBlend
                        ? "不透明度は 色のアルファ × 強度 (1 で打ち止め)"
                        : "色のアルファは AlphaBlend でのみ効きます",
                    -1, 20, textColor: Color.gray);
            }
            else
            {
                _textureCache.DrawPathField(view, "テクスチャパス", setting.texturePath,
                    value => { setting.texturePath = value; SetDirty(); });
                if (isAlphaBlend)
                {
                    view.DrawLabel("AlphaBlend では強度は効かず、画像のアルファで混ざります", -1, 20,
                        textColor: Color.gray);
                }
            }
        }
    }
}
