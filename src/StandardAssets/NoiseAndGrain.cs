using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 画面をタイルに分け、タイルごとに乱数でずらしたノイズを乗せるフィルムグレイン。
    /// 旧 Standard Assets の NoiseAndGrain と同じ公開フィールドを持つ (シェーダーは imageeffects バンドルの noiseshader)。
    /// noiseTexture が null なら素通しする
    /// </summary>
    public class NoiseAndGrain : MonoBehaviour
    {
        // 1 タイルの大きさ (px)。タイリング 64 とノイズ 64 px の組で、ノイズ 1 テクセルが画面 1 px になる
        private const float TileSize = 64f;

        // パス 0: ノイズを直接合成、1: 用意したノイズ RT で合成、2: ノイズだけを描く
        private const int DirectPass = 0;
        private const int CompositePass = 1;
        private const int NoiseOnlyPass = 2;

        private const float MaxSoftness = 0.99f;
        private const float MinMidGrey = 0.001f;

        public float intensityMultiplier = 0.25f;
        public float generalIntensity = 0.5f;
        public float blackIntensity = 1f;
        public float whiteIntensity = 1f;
        public float midGrey = 0.2f;
        public float softness = 0f;
        public bool monochrome = false;
        public Vector3 intensities = Vector3.one;
        public Vector3 tiling = new Vector3(64f, 64f, 64f);
        public float monochromeTiling = 64f;
        public FilterMode filterMode = FilterMode.Bilinear;

        public Texture2D noiseTexture;
        public Shader noiseShader;

        private Material _material;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, noiseShader);
            if (material == null || noiseTexture == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var grey = Mathf.Clamp(midGrey, MinMidGrey, 1f - MinMidGrey);
            material.SetVector("_NoisePerChannel", monochrome ? Vector3.one : intensities);
            material.SetVector("_NoiseTilingPerChannel", monochrome ? Vector3.one * monochromeTiling : tiling);
            material.SetVector("_MidGrey", new Vector3(grey, 1f / (1f - grey), -1f / grey));
            material.SetVector("_NoiseAmount", new Vector3(generalIntensity, blackIntensity, whiteIntensity) * intensityMultiplier);
            noiseTexture.filterMode = filterMode;
            material.SetTexture("_NoiseTex", noiseTexture);

            var soft = Mathf.Clamp(softness, 0f, MaxSoftness);
            if (soft <= 0f)
            {
                DrawNoiseTiles(source, destination, material, DirectPass);
                return;
            }

            var scale = 1f - soft;
            var noise = ImageEffectMaterials.GetTemporary((int)(source.width * scale), (int)(source.height * scale), source.format);
            try
            {
                DrawNoiseTiles(source, noise, material, NoiseOnlyPass);
                material.SetTexture("_NoiseTex", noise);
                Graphics.Blit(source, destination, material, CompositePass);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(noise);
            }
        }

        // Graphics.Blit 1 枚では採らない。ノイズの開始位置 (texcoord0) をタイルごとに乱数でずらせず、模様が固定される
        // (シェーダーは texcoord0 + texcoord1 × タイリング × テクセル幅でノイズを引き、画面の座標は頂点位置から取る)
        private void DrawNoiseTiles(RenderTexture source, RenderTexture destination, Material material, int pass)
        {
            var noiseSize = (float)noiseTexture.width;
            var stepX = TileSize / source.width;
            var stepY = TileSize / source.height;
            var texel = 1f / noiseSize;

            RenderTexture.active = destination;
            material.SetTexture("_MainTex", source);
            GL.PushMatrix();
            GL.LoadOrtho();
            material.SetPass(pass);
            GL.Begin(GL.QUADS);
            for (var x = 0f; x < 1f; x += stepX)
            {
                for (var y = 0f; y < 1f; y += stepY)
                {
                    var u = Mathf.Floor(Random.value * noiseSize) / noiseSize;
                    var v = Mathf.Floor(Random.value * noiseSize) / noiseSize;
                    AddVertex(x, y, u, v, 0f, 0f);
                    AddVertex(x + stepX, y, u + texel, v, 1f, 0f);
                    AddVertex(x + stepX, y + stepY, u + texel, v + texel, 1f, 1f);
                    AddVertex(x, y + stepY, u, v + texel, 0f, 1f);
                }
            }
            GL.End();
            GL.PopMatrix();
        }

        private static void AddVertex(float x, float y, float noiseU, float noiseV, float tileU, float tileV)
        {
            GL.MultiTexCoord2(0, noiseU, noiseV);
            GL.MultiTexCoord2(1, tileU, tileV);
            GL.Vertex3(x, y, 0.1f);
        }
    }
}
