namespace CRC3D3.PostEffects.Plugin
{
    // ランタイム専用のエフェクト設定一式。config.xml には永続化しない
    // (起動時に必ずプリセットで上書きされるため、永続化はプリセットファイルだけが担う)
    //
    // エフェクトを追加したときはここと PostEffectsPreset にフィールドを 1 行ずつ足す
    public class EffectSettings
    {
        public static EffectSettings instance { get; } = new EffectSettings();

        // プリセット保存されていない変更があるか。現状は書き込みのみで参照箇所はない
        // (将来の未保存インジケーター表示用に意味だけ維持している)
        public bool dirty = false;

        public VignettingSetting vignetting = new VignettingSetting();
        public SepiaSetting sepia = new SepiaSetting();
        public CasSharpenSetting casSharpen = new CasSharpenSetting();
        public WhiteBalanceSetting whiteBalance = new WhiteBalanceSetting();
        public GTToneMapSetting gtToneMap = new GTToneMapSetting();
        public GrayscaleSetting grayscale = new GrayscaleSetting();
        public ContrastSetting contrast = new ContrastSetting();
        public FisheyeSetting fisheye = new FisheyeSetting();
        public MotionBlurSetting motionBlur = new MotionBlurSetting();
        public NoiseAndGrainSetting noiseAndGrain = new NoiseAndGrainSetting();
        public TiltShiftHdrSetting tiltShiftHdr = new TiltShiftHdrSetting();
        public BloomSetting bloom = new BloomSetting();
        public CinematicBloomSetting cinematicBloom = new CinematicBloomSetting();
        public FilmicBloomSetting filmicBloom = new FilmicBloomSetting();
        public StreakSetting streak = new StreakSetting();
        public DiffusionSetting diffusion = new DiffusionSetting();
        public ColorCorrectionLutSetting colorCorrectionLut = new ColorCorrectionLutSetting();
        public TonemappingColorGradingSetting tonemappingColorGrading = new TonemappingColorGradingSetting();
        public CinematicLensAberrationsSetting cinematicLensAberrations = new CinematicLensAberrationsSetting();
        public FilmicMedianFilterSetting filmicMedianFilter = new FilmicMedianFilterSetting();
        public FilmicLetterBoxSetting filmicLetterBox = new FilmicLetterBoxSetting();
        public RampSetting ramp = new RampSetting();
        public AnalogGlitchSetting analogGlitch = new AnalogGlitchSetting();
        public DigitalGlitchSetting digitalGlitch = new DigitalGlitchSetting();
        public HalftoneSetting halftone = new HalftoneSetting();
        public KuwaharaSetting kuwahara = new KuwaharaSetting();
        public RadialBlurSetting radialBlur = new RadialBlurSetting();
        public ScreenOverlaySetting screenOverlay = new ScreenOverlaySetting();
        public AntialiasingSetting antialiasing = new AntialiasingSetting();
        public BlurSetting blur = new BlurSetting();
        public BokehSetting bokeh = new BokehSetting();
        public IsolineSetting isoline = new IsolineSetting();
        public StylisticFogSetting stylisticFog = new StylisticFogSetting();
        public CinematicDepthOfFieldSetting cinematicDepthOfField = new CinematicDepthOfFieldSetting();
        public EdgeDetectSetting edgeDetect = new EdgeDetectSetting();
        public OutlineColorSetting outlineColor = new OutlineColorSetting();
        public ObscuranceSetting obscurance = new ObscuranceSetting();
        public FilmicBokehSetting filmicBokeh = new FilmicBokehSetting();
        public GlobalFogSetting globalFog = new GlobalFogSetting();
        public SunShaftsSetting sunShafts = new SunShaftsSetting();
        public LightShaftsSetting lightShafts = new LightShaftsSetting();
        public CreaseSetting crease = new CreaseSetting();
        public ColorCorrectionCurvesSetting colorCorrectionCurves = new ColorCorrectionCurvesSetting();
        public DepthOfFieldSetting depthOfField = new DepthOfFieldSetting();
        public ColorParaffinEffectSettings paraffin = new ColorParaffinEffectSettings();
        public DistanceFogEffectSettings distanceFog = new DistanceFogEffectSettings();
        public MaidHideSetting maidHide = new MaidHideSetting();
        public RimlightEffectSettings rimlight = new RimlightEffectSettings();
        public GameEffectSetting gameEffect = new GameEffectSetting();
        public RenderScaleSetting renderScale = new RenderScaleSetting();
        public GlobalIlluminationSetting globalIllumination = new GlobalIlluminationSetting();
        public BandingSetting banding = new BandingSetting();
        public NormalsSetting normals = new NormalsSetting();
    }
}
