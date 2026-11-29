using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 錯乱円 (CoC) を使う円形ボケの被写界深度 (シェーダーは filmic バンドル)。
    /// useHexBokeh が true でも CRC では円形で描く
    /// </summary>
    public partial class FilmicBokehEffect : MonoBehaviour, IDepthInputConsumer
    {
        // シェーダーのパス番号
        private const int PrefilterPass = 14;
        // ぼかしは PrefilterPass の次から KernelSize の順に 4 本並んでいる
        private const int BlurPassBase = PrefilterPass + 1;
        private const int PostBlurPass = 19;
        private const int CompositePass = 20;
        private const int VisualizePass = 26;

        public Shader shader;
        /// <summary>_CameraDepthTexture を _DepthTex の符号化 (EncodeFloatRGBA(Linear01Depth)) へ変換するシェーダー</summary>
        public Shader depthShader;

        // ピント合わせの対象。null なら focusDistance を使う
        public Transform pointOfFocus;
        public float focusDistance = 10f;
        public float fNumber = 1.4f;
        public bool useCameraFov = true;
        public float focalLength = 0.05f;
        public float focalRange = 1f;
        public KernelSize kernelSize = KernelSize.Medium;
        public bool useARGBHalf = true;
        public int radiusBasePixel = 6;
        public bool useHexBokeh = false;
        public float angle = 0f;
        public bool visualize = false;

        private static bool _hexFallbackLogged;

        private Camera _camera;
        private Material _material;
        private Material _depthMaterial;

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
            if (_material != null)
            {
                DestroyImmediate(_material);
                _material = null;
            }
            if (_depthMaterial != null)
            {
                DestroyImmediate(_depthMaterial);
                _depthMaterial = null;
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (shader == null || !shader.isSupported || depthShader == null || !depthShader.isSupported)
            {
                Graphics.Blit(source, destination);
                return;
            }

            if (_material == null)
            {
                _material = new Material(shader);
                _material.hideFlags = HideFlags.DontSave;
            }
            if (_depthMaterial == null)
            {
                _depthMaterial = new Material(depthShader);
                _depthMaterial.hideFlags = HideFlags.DontSave;
            }

            SetUpShaderParameters(source);

            RenderTexture depthRT = null;
            RenderTexture rt1 = null;
            RenderTexture rt2 = null;
            try
            {
                // ARGBHalf に符号化した値を入れることは採らない。EncodeFloatRGBA は 8bit 4 チャンネルを前提にした分け方
                depthRT = RenderTexture.GetTemporary(
                    source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                depthRT.filterMode = FilterMode.Point;
                Graphics.Blit(source, depthRT, _depthMaterial);
                _material.SetTexture("_DepthTex", depthRT);

                if (visualize)
                {
                    Graphics.Blit(source, destination, _material, VisualizePass);
                    return;
                }

                var width = source.width / 2;
                var height = source.height / 2;
                var format = useARGBHalf ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.Default;

                rt1 = RenderTexture.GetTemporary(width, height, 0, format);
                rt2 = RenderTexture.GetTemporary(width, height, 0, format);

                // CoC の計算はテクセルを混ぜたくないので等倍サンプルで前処理する
                var sourceFilter = source.filterMode;
                source.filterMode = FilterMode.Point;
                Graphics.Blit(source, rt1, _material, PrefilterPass);
                source.filterMode = sourceFilter;
                rt1.filterMode = FilterMode.Bilinear;

                // 参照元の六角形ボケのパス (27・28) を使うことは採らない。CRC の実機では縦方向のパスが NaN を出し、画面が黒くなる
                if (useHexBokeh && !_hexFallbackLogged)
                {
                    _hexFallbackLogged = true;
                    MTEUtils.LogWarning("フィルミックボケ: 六角形ボケは CRC では未対応のため、円形のボケで描きます");
                }
                Graphics.Blit(rt1, rt2, _material, BlurPassBase + (int)kernelSize);
                Swap(ref rt1, ref rt2);

                rt2.filterMode = FilterMode.Bilinear;
                Graphics.Blit(rt1, rt2, _material, PostBlurPass);
                Swap(ref rt1, ref rt2);
                Graphics.Blit(rt1, rt2, _material, PostBlurPass);

                _material.SetTexture("_BlurTex", rt2);
                Graphics.Blit(source, destination, _material, CompositePass);
            }
            finally
            {
                _material.SetTexture("_DepthTex", null);
                _material.SetTexture("_BlurTex", null);
                if (depthRT != null)
                {
                    RenderTexture.ReleaseTemporary(depthRT);
                }
                if (rt1 != null)
                {
                    RenderTexture.ReleaseTemporary(rt1);
                }
                if (rt2 != null)
                {
                    RenderTexture.ReleaseTemporary(rt2);
                }
            }
        }

        private void SetUpShaderParameters(RenderTexture source)
        {
            var focalLengthValue = CalculateFocalLength();
            var distance = Mathf.Max(CalculateFocusDistance(), focalLengthValue);
            var maxCoC = CalculateMaxCoCRadius(source.height);

            _material.SetFloat("_Distance", distance);
            _material.SetFloat("_Range", focalRange);
            _material.SetFloat("_Angle", angle);
            _material.SetFloat("_viewWidth", source.width);
            _material.SetFloat("_viewHeight", source.height);
            // 焦点距離と F 値からレンズの錯乱円係数を求める (0.024 = 35mm フィルムの縦幅)。
            // ピント位置が焦点距離と一致すると 0 除算になるため下限を入れている (移植元は未対策)
            var focusOffset = Mathf.Max(distance - focalLengthValue, 1E-04f);
            _material.SetFloat("_LensCoeff",
                focalLengthValue * focalLengthValue / (fNumber * focusOffset * 0.024f * 2f));
            _material.SetFloat("_MaxCoC", maxCoC);
            _material.SetFloat("_RcpMaxCoC", 1f / maxCoC);
            _material.SetFloat("_RcpAspect", (float)source.height / source.width);
        }

        private float CalculateFocusDistance()
        {
            if (pointOfFocus == null)
            {
                return Mathf.Max(focusDistance, 0.001f);
            }

            var cameraTransform = targetCamera.transform;
            return Vector3.Dot(pointOfFocus.position - cameraTransform.position, cameraTransform.forward);
        }

        private float CalculateFocalLength()
        {
            if (!useCameraFov)
            {
                return focalLength;
            }
            return 0.012f / Mathf.Tan(0.5f * targetCamera.fieldOfView * Mathf.Deg2Rad);
        }

        // ぼけ半径の上限。解像度が上がるほど画素数ベースの半径も広げる
        private float CalculateMaxCoCRadius(int screenHeight)
        {
            var radius = (int)kernelSize * 4f + radiusBasePixel;
            radius *= Mathf.Max(screenHeight / 1080, 1f);
            return Mathf.Min(0.05f, Mathf.Max(radius / screenHeight, 0.0001f));
        }

        private static void Swap(ref RenderTexture a, ref RenderTexture b)
        {
            var temp = a;
            a = b;
            b = temp;
        }
    }
}
