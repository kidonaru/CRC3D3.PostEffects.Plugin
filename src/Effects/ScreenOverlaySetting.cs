using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class ScreenOverlaySetting
    {
        public bool enabled = false;
        // 既定値は COM3D2 のゲームがメインカメラの ScreenOverlay に設定していた値
        public ScreenOverlayEffect.OverlayBlendMode blendMode = ScreenOverlayEffect.OverlayBlendMode.Multiply;
        public float intensity = 1f;
        // 既存プリセットの見た目を変えないよう、既定はテクスチャ
        public ScreenOverlaySource source = ScreenOverlaySource.Texture;
        // カラーソースで重ねる色。不透明の黒なら AlphaBlend + 強度 0→1 がそのまま暗転になる
        public Color color = Color.black;
        // 絶対パス、または Config フォルダからの相対パス
        public string texturePath = "";
    }
}
