using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 光の筋をカメラの後処理の段へつなぐ入口。メインカメラに付き、描画ホストから OnRenderImage を呼ばれて
    /// effect (光源側の LightShaftsEffect) に画面の上へ筋を重ねさせる。深度は IDepthInputConsumer で申告する
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class LightShaftsStage : MonoBehaviour, IDepthInputConsumer
    {
        /// <summary>描く光の筋。LightShaftsController.Apply が毎フレーム渡す</summary>
        public LightShaftsEffect effect;

        private Camera _camera;

        public DepthInput depthInput => DepthInput.Depth;

        private void OnEnable()
        {
            _camera = GetComponent<Camera>();
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            Graphics.Blit(source, destination);
            if (effect != null && effect.isActiveAndEnabled)
            {
                effect.Render(_camera, destination);
            }
        }
    }
}
