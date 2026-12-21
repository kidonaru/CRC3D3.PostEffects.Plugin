using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class StylisticFogController : EffectControllerBase<StylisticFogEffect, StylisticFogSetting>
    {
        public override string effectName => "スタイリッシュフォグ";

        private static readonly Color DefaultFirstColor = new Color(1f, 1f, 1f, 0f);
        private static readonly Color DefaultLastColor = new Color(1f, 1f, 1f, 1f);

        protected override StylisticFogSetting setting
        {
            get => settings.stylisticFog;
            set => settings.stylisticFog = value;
        }

        public override bool effectEnabled
        {
            get => setting.enabled;
            set => setting.enabled = value;
        }

        private readonly TextureFileCache _distanceRampCache = new TextureFileCache(TextureFileCache.SUB_DIR_RAMP);
        private readonly TextureFileCache _heightRampCache = new TextureFileCache(TextureFileCache.SUB_DIR_RAMP);

        protected override void ApplySetting(StylisticFogEffect component)
        {
            if (component.shader == null)
            {
                component.shader = EffectShaders.GetShader(EffectShaders.Cinematic, "stylisticfogshader");
            }

            // 戻り値で分岐する形は採らない。取れないときの weights は全部 0 で、TimeOfDayBlend.Blend がそのまま昼の濃さを返す
            TimeOfDaySource.TryGetWeights(out var weights);

            component.highPrecisionRamp = setting.highPrecisionRamp;
            component.exponentialSquared = setting.exponentialSquared;
            component.sunInfluence = setting.ResolveSunInfluence(weights);
            component.sunSpread = setting.sunSpread;
            component.autoSunColor = !setting.sunColorByTime && setting.autoSunColor;
            component.sunColor = setting.sunColorByTime
                ? TimeOfDayBlend.Blend(setting.daySunColor, setting.twilightSunColor, setting.nightSunColor, weights)
                : setting.sunColor;
            component.distanceFogEnabled = setting.distanceFogEnabled;
            component.distanceFogSkybox = setting.distanceFogSkybox;
            component.distanceFogEndDistance = setting.distanceFogEndDistance;
            component.distanceColorSource = setting.distanceColorSource;
            ResolveColors(setting.distanceColorSource, setting.distanceFirstColor, setting.distanceLastColor,
                setting.distanceSkyDensity, weights, out component.distanceFirstColor, out component.distanceLastColor);
            component.distanceColorRamp = setting.distanceColorSource == StylisticFogEffect.ColorSource.TextureRamp
                ? _distanceRampCache.GetOrLoad(setting.distanceRampPath)
                : null;

            component.heightFogEnabled = setting.heightFogEnabled;
            component.heightFogSkybox = setting.heightFogSkybox;
            component.heightFogBaseHeight = setting.heightFogBaseHeight;
            component.heightFogBaseDensity = setting.heightFogBaseDensity;
            component.heightFogDensityFalloff = setting.heightFogDensityFalloff;
            component.heightColorSource = setting.heightColorSource;
            ResolveColors(setting.heightColorSource, setting.heightFirstColor, setting.heightLastColor,
                setting.heightSkyDensity, weights, out component.heightFirstColor, out component.heightLastColor);
            component.heightColorRamp = setting.heightColorSource == StylisticFogEffect.ColorSource.TextureRamp
                ? _heightRampCache.GetOrLoad(setting.heightRampPath)
                : null;
        }

        private static void ResolveColors(
            StylisticFogEffect.ColorSource source,
            Color firstColor,
            Color lastColor,
            SkyFogDensity skyDensity,
            TimeOfDayWeights weights,
            out Color first,
            out Color last)
        {
            if (source == StylisticFogEffect.ColorSource.Sky)
            {
                SkyFogColor.Resolve(TimeOfDaySource.skyFogColor, skyDensity, weights, out first, out last);
                return;
            }

            first = firstColor;
            last = lastColor;
        }

        protected override void Capture(StylisticFogEffect component)
        {
            var c = _capturedSetting;
            _capturedEnabled = component.enabled;
            c.highPrecisionRamp = component.highPrecisionRamp;
            c.exponentialSquared = component.exponentialSquared;
            c.sunInfluence = component.sunInfluence;
            c.sunSpread = component.sunSpread;
            c.autoSunColor = component.autoSunColor;
            c.sunColor = component.sunColor;
            c.distanceFogEnabled = component.distanceFogEnabled;
            c.distanceFogSkybox = component.distanceFogSkybox;
            c.distanceFogEndDistance = component.distanceFogEndDistance;
            c.distanceColorSource = component.distanceColorSource;
            c.distanceFirstColor = component.distanceFirstColor;
            c.distanceLastColor = component.distanceLastColor;
            c.heightFogEnabled = component.heightFogEnabled;
            c.heightFogSkybox = component.heightFogSkybox;
            c.heightFogBaseHeight = component.heightFogBaseHeight;
            c.heightFogBaseDensity = component.heightFogBaseDensity;
            c.heightFogDensityFalloff = component.heightFogDensityFalloff;
            c.heightColorSource = component.heightColorSource;
            c.heightFirstColor = component.heightFirstColor;
            c.heightLastColor = component.heightLastColor;
        }

        protected override void RestoreSetting(StylisticFogEffect component)
        {
            var c = _capturedSetting;
            component.enabled = _capturedEnabled;
            component.highPrecisionRamp = c.highPrecisionRamp;
            component.exponentialSquared = c.exponentialSquared;
            component.sunInfluence = c.sunInfluence;
            component.sunSpread = c.sunSpread;
            component.autoSunColor = c.autoSunColor;
            component.sunColor = c.sunColor;
            component.distanceFogEnabled = c.distanceFogEnabled;
            component.distanceFogSkybox = c.distanceFogSkybox;
            component.distanceFogEndDistance = c.distanceFogEndDistance;
            component.distanceColorSource = c.distanceColorSource;
            component.distanceFirstColor = c.distanceFirstColor;
            component.distanceLastColor = c.distanceLastColor;
            component.heightFogEnabled = c.heightFogEnabled;
            component.heightFogSkybox = c.heightFogSkybox;
            component.heightFogBaseHeight = c.heightFogBaseHeight;
            component.heightFogBaseDensity = c.heightFogBaseDensity;
            component.heightFogDensityFalloff = c.heightFogDensityFalloff;
            component.heightColorSource = c.heightColorSource;
            component.heightFirstColor = c.heightFirstColor;
            component.heightLastColor = c.heightLastColor;
        }

        private static GUIComboBox<StylisticFogEffect.ColorSource> CreateColorSourceComboBox()
        {
            return new GUIComboBox<StylisticFogEffect.ColorSource>
            {
                items = MTEUtils.GetEnumValues<StylisticFogEffect.ColorSource>(),
                getName = (source, _) => GetColorSourceName(source),
                buttonSize = new Vector2(140, 20),
            };
        }

        private static string GetColorSourceName(StylisticFogEffect.ColorSource source)
        {
            switch (source)
            {
                case StylisticFogEffect.ColorSource.Gradient: return "グラデーション";
                case StylisticFogEffect.ColorSource.CopyOther: return "もう一方と共通";
                case StylisticFogEffect.ColorSource.TextureRamp: return "ランプテクスチャ";
                case StylisticFogEffect.ColorSource.Sky: return "空に合わせる";
                default: return source.ToString();
            }
        }

        private readonly GUIComboBox<StylisticFogEffect.ColorSource> _distanceSourceComboBox = CreateColorSourceComboBox();
        private readonly GUIComboBox<StylisticFogEffect.ColorSource> _heightSourceComboBox = CreateColorSourceComboBox();

        public override void DrawContent(GUIView view)
        {
            view.DrawToggle("高精度グラデーション", setting.highPrecisionRamp, 250, 20, value =>
            {
                setting.highPrecisionRamp = value;
                SetDirty();
            });
            view.DrawToggle("光の影響度を時間帯で変える", setting.sunInfluenceByTime, 250, 20, value =>
            {
                setting.sunInfluenceByTime = value;
                SetDirty();
            });
            if (setting.sunInfluenceByTime)
            {
                DrawSlider(view, "影響度・昼", 0f, 1f, StylisticFogSetting.DefaultDaySunInfluence,
                    setting.daySunInfluence, v => setting.daySunInfluence = v);
                DrawSlider(view, "影響度・朝夕", 0f, 1f, StylisticFogSetting.DefaultTwilightSunInfluence,
                    setting.twilightSunInfluence, v => setting.twilightSunInfluence = v);
                DrawSlider(view, "影響度・夜", 0f, 1f, StylisticFogSetting.DefaultNightSunInfluence,
                    setting.nightSunInfluence, v => setting.nightSunInfluence = v);
            }
            else
            {
                DrawSlider(view, "太陽光の影響度", 0f, 1f, 0f,
                    setting.sunInfluence, v => setting.sunInfluence = v);
            }
            if (setting.sunInfluenceByTime || setting.sunInfluence > 0f)
            {
                DrawSlider(view, "光の集中度", 1f, 64f, 8f,
                    setting.sunSpread, v => setting.sunSpread = v);
                view.DrawToggle("太陽光の色を時間帯で変える", setting.sunColorByTime, 250, 20, value =>
                {
                    setting.sunColorByTime = value;
                    SetDirty();
                });
                if (setting.sunColorByTime)
                {
                    view.DrawColor(view.GetColorFieldCache("太陽光の色（昼）", false),
                        setting.daySunColor, StylisticFogSetting.DefaultDaySunColor,
                        color => { setting.daySunColor = color; SetDirty(); }, "光の色・昼");
                    view.DrawColor(view.GetColorFieldCache("太陽光の色（朝夕）", false),
                        setting.twilightSunColor, StylisticFogSetting.DefaultTwilightSunColor,
                        color => { setting.twilightSunColor = color; SetDirty(); }, "光の色・朝夕");
                    view.DrawColor(view.GetColorFieldCache("太陽光の色（夜）", false),
                        setting.nightSunColor, StylisticFogSetting.DefaultNightSunColor,
                        color => { setting.nightSunColor = color; SetDirty(); }, "光の色・夜");
                }
                else
                {
                    view.DrawToggle("太陽光の色を自動取得", setting.autoSunColor, 250, 20, value =>
                    {
                        setting.autoSunColor = value;
                        SetDirty();
                    });
                    if (!setting.autoSunColor)
                    {
                        view.DrawColor(view.GetColorFieldCache("太陽光の色", false),
                            setting.sunColor, Color.white, color => { setting.sunColor = color; SetDirty(); });
                    }
                }
            }
            view.DrawHorizontalLine(Color.gray);

            view.DrawToggle("距離フォグ", setting.distanceFogEnabled, 250, 20, value =>
            {
                setting.distanceFogEnabled = value;
                SetDirty();
            });

            if (setting.distanceFogEnabled)
            {
                DrawColorSource(view, _distanceSourceComboBox, setting.distanceColorSource,
                    source => setting.distanceColorSource = source);

                view.DrawToggle("空にも掛ける", setting.distanceFogSkybox, 250, 20, value =>
                {
                    setting.distanceFogSkybox = value;
                    SetDirty();
                });

                DrawColorSourceDetail(view, setting.distanceColorSource, _distanceRampCache,
                    "距離フォグ", setting.distanceRampPath, path => setting.distanceRampPath = path,
                    setting.distanceFirstColor, color => setting.distanceFirstColor = color,
                    setting.distanceLastColor, color => setting.distanceLastColor = color,
                    setting.distanceSkyDensity);

                view.DrawToggle("指数二乗（Exp²）", setting.exponentialSquared, 250, 20, value =>
                {
                    setting.exponentialSquared = value;
                    SetDirty();
                });
                DrawSlider(view, setting.exponentialSquared ? "95%到達距離" : "到達距離", 0f, 1000f, 100f,
                    setting.distanceFogEndDistance, v => setting.distanceFogEndDistance = v);
            }

            view.DrawHorizontalLine(Color.gray);

            view.DrawToggle("高さフォグ", setting.heightFogEnabled, 250, 20, value =>
            {
                setting.heightFogEnabled = value;
                SetDirty();
            });

            if (setting.heightFogEnabled)
            {
                DrawColorSource(view, _heightSourceComboBox, setting.heightColorSource,
                    source => setting.heightColorSource = source);

                view.DrawToggle("空にも掛ける", setting.heightFogSkybox, 250, 20, value =>
                {
                    setting.heightFogSkybox = value;
                    SetDirty();
                });

                DrawColorSourceDetail(view, setting.heightColorSource, _heightRampCache,
                    "高さフォグ", setting.heightRampPath, path => setting.heightRampPath = path,
                    setting.heightFirstColor, color => setting.heightFirstColor = color,
                    setting.heightLastColor, color => setting.heightLastColor = color,
                    setting.heightSkyDensity);

                DrawSlider(view, "基準の高さ", -10f, 10f, 0f,
                    setting.heightFogBaseHeight, v => setting.heightFogBaseHeight = v);
                DrawSlider(view, "基準の濃度", 0f, 2f, 0.1f,
                    setting.heightFogBaseDensity, v => setting.heightFogBaseDensity = v);
                DrawSlider(view, "減衰率", 0.001f, 1f, 0.5f,
                    setting.heightFogDensityFalloff, v => setting.heightFogDensityFalloff = v);
            }

            if (setting.distanceColorSource == StylisticFogEffect.ColorSource.CopyOther &&
                setting.heightColorSource == StylisticFogEffect.ColorSource.CopyOther)
            {
                view.DrawLabel("両方を「もう一方と共通」にはできないため、距離側をグラデーションとして扱います", -1, 20, Color.yellow);
            }
        }

        private void DrawColorSource(
            GUIView view,
            GUIComboBox<StylisticFogEffect.ColorSource> comboBox,
            StylisticFogEffect.ColorSource current,
            System.Action<StylisticFogEffect.ColorSource> onChanged)
        {
            view.BeginHorizontal();
            {
                view.DrawLabel("色の指定", 70, 20);
                comboBox.currentIndex = (int)current;
                comboBox.onSelected = (source, _) => { onChanged(source); SetDirty(); };
                comboBox.DrawButton(view);
            }
            view.EndLayout();
        }

        private void DrawColorSourceDetail(
            GUIView view,
            StylisticFogEffect.ColorSource source,
            TextureFileCache rampCache,
            string label,
            string rampPath,
            System.Action<string> onRampPathChanged,
            Color firstColor,
            System.Action<Color> onFirstColorChanged,
            Color lastColor,
            System.Action<Color> onLastColorChanged,
            SkyFogDensity skyDensity)
        {
            if (source == StylisticFogEffect.ColorSource.TextureRamp)
            {
                rampCache.DrawPathField(view, label + "のランプテクスチャ", rampPath,
                    value => { onRampPathChanged(value); SetDirty(); });
                return;
            }

            if (source == StylisticFogEffect.ColorSource.CopyOther)
            {
                return;
            }

            if (source == StylisticFogEffect.ColorSource.Sky)
            {
                DrawSlider(view, "指定色の割合", 0f, 1f, 0f,
                    skyDensity.colorMix, v => skyDensity.colorMix = v);
                if (skyDensity.colorMix > 0f)
                {
                    view.DrawColor(view.GetColorFieldCache(label + "の色（昼）", false),
                        skyDensity.dayColor, SkyFogDensity.DefaultDayColor,
                        color => { skyDensity.dayColor = color; SetDirty(); }, "霧の色・昼");
                    view.DrawColor(view.GetColorFieldCache(label + "の色（朝夕）", false),
                        skyDensity.twilightColor, SkyFogDensity.DefaultTwilightColor,
                        color => { skyDensity.twilightColor = color; SetDirty(); }, "霧の色・朝夕");
                    view.DrawColor(view.GetColorFieldCache(label + "の色（夜）", false),
                        skyDensity.nightColor, SkyFogDensity.DefaultNightColor,
                        color => { skyDensity.nightColor = color; SetDirty(); }, "霧の色・夜");
                }
                DrawSlider(view, "昼の開始の濃さ", 0f, 1f, SkyFogDensity.DefaultFirst,
                    skyDensity.dayFirst, v => skyDensity.dayFirst = v);
                DrawSlider(view, "昼の終了の濃さ", 0f, 1f, SkyFogDensity.DefaultDayLast,
                    skyDensity.dayLast, v => skyDensity.dayLast = v);
                DrawSlider(view, "朝夕の開始の濃さ", 0f, 1f, SkyFogDensity.DefaultFirst,
                    skyDensity.twilightFirst, v => skyDensity.twilightFirst = v);
                DrawSlider(view, "朝夕の終了の濃さ", 0f, 1f, SkyFogDensity.DefaultTwilightLast,
                    skyDensity.twilightLast, v => skyDensity.twilightLast = v);
                DrawSlider(view, "夜の開始の濃さ", 0f, 1f, SkyFogDensity.DefaultFirst,
                    skyDensity.nightFirst, v => skyDensity.nightFirst = v);
                DrawSlider(view, "夜の終了の濃さ", 0f, 1f, SkyFogDensity.DefaultNightLast,
                    skyDensity.nightLast, v => skyDensity.nightLast = v);
                return;
            }

            view.DrawColor(
                view.GetColorFieldCache("開始色", true),
                firstColor,
                DefaultFirstColor,
                color => { onFirstColorChanged(color); SetDirty(); });

            view.DrawColor(
                view.GetColorFieldCache("終了色", true),
                lastColor,
                DefaultLastColor,
                color => { onLastColorChanged(color); SetDirty(); });
        }
    }
}
