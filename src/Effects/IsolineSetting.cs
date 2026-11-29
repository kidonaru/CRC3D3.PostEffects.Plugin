using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class IsolineSetting
    {
        public bool enabled = false;
        public Color lineColor = Color.white;
        public Color backgroundColor = Color.black;
        public float luminanceBlending = 1f;
        public float fallOffDepth = 40f;
        public float interval = 0.25f;

        // 等高線の向き
        public float axisX = 0.577f;
        public float axisY = 0.577f;
        public float axisZ = 0.577f;

        // 流れる向きと速さ
        public float directionX = 0.577f;
        public float directionY = 0.577f;
        public float directionZ = 0.577f;
        public float speed = 0.2f;

        // 歪み
        public float distortionFrequency = 1f;
        public float distortionAmount = 0f;

        // 明滅
        public IsolineEffect.ModulationMode modulationMode = IsolineEffect.ModulationMode.None;
        public float modulationAxisX = 0f;
        public float modulationAxisY = 0f;
        public float modulationAxisZ = 1f;
        public float modulationFrequency = 0.2f;
        public float modulationSpeed = 1f;
        public float modulationExponent = 24f;

        public bool excludeCharacters = false;
    }
}
