using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    public class EdgeDetectSetting
    {
        public bool enabled = false;
        public EdgeDetectEffect.EdgeDetectMode mode = EdgeDetectEffect.EdgeDetectMode.SobelDepthThin;
        public float sensitivityDepth = 1f;
        public float sensitivityNormals = 1f;
        public float lumThreshhold = 0.2f;
        public float edgeExp = 1f;
        public float sampleDist = 1f;
        public float edgesOnly = 0f;
        public float edgePower = 0.5f;
        public Color edgesOnlyBgColor = Color.white;
        // コンポーネント側の既定は黒だが、移植元 UI の初期値に合わせて灰にしている
        public Color edgeColor = Color.gray;
        public bool excludeCharacters = false;
    }
}
