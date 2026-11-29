using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 距離と高さで掛かるフォグ。旧 Standard Assets の GlobalFog と同じ公開フィールド・列挙型を持つ
    /// (シェーダーは imageeffects バンドルの fogshader = Hidden/GlobalFog)。
    /// 不透明物とスカイボックスの直後に掛け、半透明の物にはフォグを重ねない
    /// </summary>
    public partial class GlobalFog : MonoBehaviour, IDepthInputConsumer
    {
        // シェーダーのパス: 0 = 距離と高さ、1 = 距離だけ、2 = 高さだけ
        private const int DistanceAndHeightPass = 0;
        private const int DistanceOnlyPass = 1;
        private const int HeightOnlyPass = 2;

        // シェーダーの _SceneFogMode.x は UnityEngine.FogMode の値 (2 = Exponential)
        private const float ExponentialFogMode = 2f;
        // 1 / ln(2)。シェーダーは exp2 で減衰を求めるので、密度をこの倍率で渡す
        private const float InvLn2 = 1.4426950408f;

        public FogMode fogMode = FogMode.AbsoluteYAndDistance;
        public float startDistance = 200f;
        public float globalDensity = 1f;
        public float heightScale = 100f;
        public float height = 0f;
        public Color globalFogColor = Color.grey;

        public Shader fogShader;

        private Material _material;
        private Camera _camera;

        private Camera targetCamera
        {
            get
            {
                if (_camera == null)
                {
                    _camera = GetComponent<Camera>();
                }
                return _camera;
            }
        }

        /// <summary>深度だけを読む (カメラの depthTextureMode は描画ホストが ConfigureInput で代わりに頼む)</summary>
        public DepthInput depthInput => DepthInput.Depth;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _material);
        }

        [ImageEffectOpaque]
        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var material = ImageEffectMaterials.Ensure(ref _material, fogShader);
            var camera = targetCamera;
            if (material == null || camera == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var useDistance = fogMode != FogMode.AbsoluteY;
            var useHeight = fogMode != FogMode.Distance;
            var cameraTransform = camera.transform;
            var cameraPosition = cameraTransform.position;
            var fogHeight = fogMode == FogMode.RelativeYAndDistance ? cameraPosition.y + height : height;
            var heightAboveFog = cameraPosition.y - fogHeight;

            material.SetMatrix("_FrustumCornersWS", CalculateFrustumCorners(camera));
            material.SetVector("_CameraWS", cameraPosition);
            material.SetVector("_HeightParams", new Vector4(
                fogHeight, heightAboveFog, heightAboveFog <= 0f ? 1f : 0f, 1f / Mathf.Max(heightScale, 0.0001f)));
            // y = 2 は遠端の画素 (空) にもフォグを掛ける指定
            material.SetVector("_DistanceParams", new Vector4(-Mathf.Max(startDistance, 0f), 2f, 0f, 0f));
            material.SetVector("_SceneFogMode", new Vector4(ExponentialFogMode, 0f, 0f, 0f));
            var density = Mathf.Max(globalDensity, 0f) * 0.01f;
            material.SetVector("_SceneFogParams", new Vector4(0f, density * InvLn2, 0f, 0f));

            var pass = useDistance && useHeight ? DistanceAndHeightPass : useDistance ? DistanceOnlyPass : HeightOnlyPass;

            // シェーダーはフォグの色を組み込みの unity_FogColor から読む (マテリアルの値は効かない)。
            // ゲームのフォグの色を書き換えたままにしないよう、この描画の間だけ差し替えて戻す
            var sceneFogColor = Shader.GetGlobalColor("unity_FogColor");
            Shader.SetGlobalColor("unity_FogColor", globalFogColor);
            try
            {
                DrawFrustumQuad(source, destination, material, pass);
            }
            finally
            {
                Shader.SetGlobalColor("unity_FogColor", sceneFogColor);
            }
        }

        // 行 i は、DrawFrustumQuad で z = i の頂点 (左下・右下・右上・左上) を通る、遠端までのワールド方向
        private static Matrix4x4 CalculateFrustumCorners(Camera camera)
        {
            var corners = new Vector3[4];
            // CalculateFrustumCorners の並びは 左下・左上・右上・右下
            camera.CalculateFrustumCorners(new Rect(0f, 0f, 1f, 1f), camera.farClipPlane, Camera.MonoOrStereoscopicEye.Mono, corners);
            var cameraTransform = camera.transform;
            var matrix = Matrix4x4.identity;
            matrix.SetRow(0, cameraTransform.TransformVector(corners[0]));
            matrix.SetRow(1, cameraTransform.TransformVector(corners[3]));
            matrix.SetRow(2, cameraTransform.TransformVector(corners[2]));
            matrix.SetRow(3, cameraTransform.TransformVector(corners[1]));
            return matrix;
        }

        // Graphics.Blit を使うことは採らない。シェーダーは頂点の z を四隅の番号として読むので、z の入った全画面の四角形を描く
        private static void DrawFrustumQuad(RenderTexture source, RenderTexture destination, Material material, int pass)
        {
            RenderTexture.active = destination;
            material.SetTexture("_MainTex", source);
            GL.PushMatrix();
            GL.LoadOrtho();
            material.SetPass(pass);
            GL.Begin(GL.QUADS);
            GL.MultiTexCoord2(0, 0f, 0f);
            GL.Vertex3(0f, 0f, 0f);
            GL.MultiTexCoord2(0, 1f, 0f);
            GL.Vertex3(1f, 0f, 1f);
            GL.MultiTexCoord2(0, 1f, 1f);
            GL.Vertex3(1f, 1f, 2f);
            GL.MultiTexCoord2(0, 0f, 1f);
            GL.Vertex3(0f, 1f, 3f);
            GL.End();
            GL.PopMatrix();
        }
    }
}
