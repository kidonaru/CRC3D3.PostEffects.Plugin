namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>光芒を作る縮小バッファの大きさ。XML に名前で保存されるので、名前と並びを変えない</summary>
    public enum SunShaftsResolution
    {
        Low,
        Normal,
        High,
    }

    /// <summary>光芒の合成方法。XML に名前で保存されるので、名前と並びを変えない</summary>
    public enum ShaftsScreenBlendMode
    {
        Screen,
        Add,
    }
}
