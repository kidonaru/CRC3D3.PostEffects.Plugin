namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// アンチエイリアスの方式。旧 Standard Assets の AAMode と同じ名前・並び。
    /// XML に名前で保存されるので、名前と並びを変えない
    /// </summary>
    public enum AAMode
    {
        FXAA2,
        FXAA3Console,
        FXAA1PresetA,
        FXAA1PresetB,
        NFAA,
        SSAA,
        DLAA,
    }
}
