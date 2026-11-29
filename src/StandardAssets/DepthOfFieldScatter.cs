using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// 深度から錯乱円 (CoC) を求めてぼかす被写界深度。DX11 のボケでは明るい点をボケ画像の粒として貼る。
    /// 旧 Standard Assets の DepthOfFieldScatter と同じ公開フィールド・列挙型を持つ
    /// (シェーダーは imageeffects バンドルの dofhdrshader = Hidden/Dof/DepthOfFieldHdr と dx11bokehshader = Hidden/Dof/DX11Dof)
    /// </summary>
    public partial class DepthOfFieldScatter : MonoBehaviour, IDepthInputConsumer
    {
        // dofhdrshader のパス
        private const int CaptureCocPass = 0;
        private const int ForegroundBlurPass = 2;
        private const int MergeForegroundCocPass = 3;
        private const int CaptureForegroundCocPass = 4;
        private const int BoxBlurPass = 5;
        private const int DownsamplePass = 6;
        private const int CombineDx11LowPass = 9;
        private const int LowSampleBlurPass = 11;
        private const int LowSampleCombinePass = 12;
        private const int MergeForegroundOverlapPass = 13;
        private const int FrequencyDownsamplePass = 15;
        private const int VisualizePass = 16;
        private const int HighSampleBlurPass = 17;
        private const int HighSampleCombinePass = 18;
        private const int FrequencyBlurPass = 19;
        private const int LayOutAlphaPass = 20;
        private const int BoxBlurHighPass = 21;

        // dx11bokehshader のパス
        private const int CollectBokehPass = 0;
        private const int DrawBokehLowPass = 1;
        private const int DrawBokehHighPass = 2;

        // ボケの粒の上限と 1 粒の大きさ (float3 位置 + float4 色)
        private const int MaxBokehPoints = 90000;
        private const int BokehPointStride = 12 + 16;

        public bool visualizeFocus = false;
        public float focalLength = 10f;
        public float focalSize = 0.05f;
        public float aperture = 11.5f;
        public Transform focalTransform;
        public float maxBlurSize = 2f;
        public bool highResolution = false;
        public BlurType blurType = BlurType.DiscBlur;
        public BlurSampleCount blurSampleCount = BlurSampleCount.High;
        public bool nearBlur = false;
        public float foregroundOverlap = 1f;

        public Shader dofHdrShader;
        public Shader dx11BokehShader;

        public float dx11BokehThreshhold = 0.5f;
        public float dx11SpawnHeuristic = 0.0875f;
        public Texture2D dx11BokehTexture;
        public float dx11BokehScale = 1.2f;
        public float dx11BokehIntensity = 2.5f;

        private Material _dofMaterial;
        private Material _bokehMaterial;
        private ComputeBuffer _drawArgs;
        private ComputeBuffer _points;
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

        /// <summary>この環境で DX11 のボケ (コンピュートバッファと間接描画) が使えるか</summary>
        public static bool isDx11Supported =>
            SystemInfo.supportsComputeShaders && SystemInfo.graphicsShaderLevel >= 50;

        private void OnDisable()
        {
            ImageEffectMaterials.Release(ref _dofMaterial);
            ImageEffectMaterials.Release(ref _bokehMaterial);
            ReleaseComputeResources();
        }

        private void ReleaseComputeResources()
        {
            if (_drawArgs != null)
            {
                _drawArgs.Release();
                _drawArgs = null;
            }
            if (_points != null)
            {
                _points.Release();
                _points = null;
            }
        }

        private void EnsureComputeResources()
        {
            if (_drawArgs == null)
            {
                _drawArgs = new ComputeBuffer(1, 16, ComputeBufferType.IndirectArguments);
                _drawArgs.SetData(new[] { 0, 1, 0, 0 });
            }
            if (_points == null)
            {
                _points = new ComputeBuffer(MaxBokehPoints, BokehPointStride, ComputeBufferType.Append);
            }
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            var dofMaterial = ImageEffectMaterials.Ensure(ref _dofMaterial, dofHdrShader);
            var camera = targetCamera;
            if (dofMaterial == null || camera == null)
            {
                Graphics.Blit(source, destination);
                return;
            }

            var bokehMaterial = blurType == BlurType.DX11 && isDx11Supported
                ? ImageEffectMaterials.Ensure(ref _bokehMaterial, dx11BokehShader)
                : null;

            var blurWidth = Mathf.Max(maxBlurSize, 0.1f);
            var focalDistance01 = focalTransform != null
                ? camera.WorldToViewportPoint(focalTransform.position).z / camera.farClipPlane
                : FocalDistance01(camera, focalLength);
            dofMaterial.SetVector("_CurveParams",
                new Vector4(1f, Mathf.Clamp(focalSize, 0f, 2f), Mathf.Max(aperture, 0f) / 10f, focalDistance01));

            // 入力へそのまま CoC を書き込むことは採らない。CRC のカメラの色 (RGB111110Float) はアルファを持たず、CoC が消える
            var work = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGBHalf);
            try
            {
                work.filterMode = FilterMode.Bilinear;
                Graphics.Blit(source, work);

                if (visualizeFocus)
                {
                    WriteCoc(dofMaterial, work, true, blurWidth);
                    Graphics.Blit(work, destination, dofMaterial, VisualizePass);
                }
                else if (bokehMaterial != null)
                {
                    EnsureComputeResources();
                    if (highResolution)
                    {
                        RenderDx11High(dofMaterial, bokehMaterial, work, destination, blurWidth);
                    }
                    else
                    {
                        RenderDx11Low(dofMaterial, bokehMaterial, work, destination, blurWidth);
                    }
                }
                else
                {
                    RenderDiscBlur(dofMaterial, work, destination, blurWidth);
                }
            }
            finally
            {
                dofMaterial.SetTexture("_FgOverlap", null);
                dofMaterial.SetTexture("_LowRez", null);
                RenderTexture.ReleaseTemporary(work);
            }
        }

        private static float FocalDistance01(Camera camera, float worldDistance)
        {
            var cameraTransform = camera.transform;
            var point = (worldDistance - camera.nearClipPlane) * cameraTransform.forward + cameraTransform.position;
            return camera.WorldToViewportPoint(point).z / (camera.farClipPlane - camera.nearClipPlane);
        }

        // CoC を fromTo のアルファへ書く。手前のボケを広げるときは、手前の CoC をぼかしてから重ねる
        private void WriteCoc(Material dofMaterial, RenderTexture fromTo, bool dilateForeground, float blurWidth)
        {
            dofMaterial.SetTexture("_FgOverlap", null);
            if (!nearBlur || !dilateForeground)
            {
                // パス 0 は入力を読まずにアルファだけを書く
                Graphics.Blit(fromTo, fromTo, dofMaterial, CaptureCocPass);
                return;
            }

            var width = fromTo.width / 2;
            var height = fromTo.height / 2;
            var overlap = blurWidth * foregroundOverlap;
            RenderTexture a = null;
            RenderTexture b = null;
            try
            {
                a = ImageEffectMaterials.GetTemporary(width, height, fromTo.format);
                b = ImageEffectMaterials.GetTemporary(width, height, fromTo.format);
                Graphics.Blit(fromTo, a, dofMaterial, CaptureForegroundCocPass);
                dofMaterial.SetVector("_Offsets", new Vector4(0f, overlap, 0f, overlap));
                Graphics.Blit(a, b, dofMaterial, ForegroundBlurPass);
                dofMaterial.SetVector("_Offsets", new Vector4(overlap, 0f, 0f, overlap));
                Graphics.Blit(b, a, dofMaterial, ForegroundBlurPass);
                // パス 13 は _FgOverlap と深度から CoC を作り直してアルファだけを書く
                dofMaterial.SetTexture("_FgOverlap", a);
                Graphics.Blit(fromTo, fromTo, dofMaterial, MergeForegroundOverlapPass);
            }
            finally
            {
                dofMaterial.SetTexture("_FgOverlap", null);
                if (a != null)
                {
                    RenderTexture.ReleaseTemporary(a);
                }
                if (b != null)
                {
                    RenderTexture.ReleaseTemporary(b);
                }
            }
        }

        private void RenderDiscBlur(Material dofMaterial, RenderTexture work, RenderTexture destination, float blurWidth)
        {
            if (highResolution)
            {
                blurWidth *= 2f;
            }
            WriteCoc(dofMaterial, work, true, blurWidth);

            var useManySamples = blurSampleCount == BlurSampleCount.High || blurSampleCount == BlurSampleCount.Medium;
            var blurPass = useManySamples ? HighSampleBlurPass : LowSampleBlurPass;
            if (highResolution)
            {
                dofMaterial.SetVector("_Offsets", new Vector4(0f, blurWidth, 0.025f, blurWidth));
                Graphics.Blit(work, destination, dofMaterial, blurPass);
                return;
            }

            RenderTexture low = null;
            RenderTexture low2 = null;
            try
            {
                low = ImageEffectMaterials.GetTemporary(work.width >> 1, work.height >> 1, work.format);
                low2 = ImageEffectMaterials.GetTemporary(work.width >> 1, work.height >> 1, work.format);
                dofMaterial.SetVector("_Offsets", new Vector4(0f, blurWidth, 0.1f, blurWidth));
                Graphics.Blit(work, low, dofMaterial, DownsamplePass);
                Graphics.Blit(low, low2, dofMaterial, blurPass);

                dofMaterial.SetTexture("_LowRez", low2);
                dofMaterial.SetTexture("_FgOverlap", null);
                dofMaterial.SetVector("_Offsets", Vector4.one * ((float)work.width / low2.width) * blurWidth);
                Graphics.Blit(work, destination, dofMaterial,
                    blurSampleCount == BlurSampleCount.High ? HighSampleCombinePass : LowSampleCombinePass);
            }
            finally
            {
                if (low != null)
                {
                    RenderTexture.ReleaseTemporary(low);
                }
                if (low2 != null)
                {
                    RenderTexture.ReleaseTemporary(low2);
                }
            }
        }

        private void SetBokehParameters(Material bokehMaterial, RenderTexture blurredColor, RenderTexture foregroundCoc, float blurWidth)
        {
            bokehMaterial.SetTexture("_BlurredColor", blurredColor);
            bokehMaterial.SetFloat("_SpawnHeuristic", dx11SpawnHeuristic);
            bokehMaterial.SetVector("_BokehParams",
                new Vector4(dx11BokehScale, dx11BokehIntensity, Mathf.Clamp(dx11BokehThreshhold, 0.005f, 4f), blurWidth));
            bokehMaterial.SetTexture("_FgCocMask", foregroundCoc);
        }

        // 明るい点を集める描画。集めた点は _points に追記され、元の点は暗くして to へ書かれる
        private void CollectBokehPoints(Material bokehMaterial, RenderTexture from, RenderTexture to)
        {
            Graphics.SetRandomWriteTarget(1, _points);
            try
            {
                Graphics.Blit(from, to, bokehMaterial, CollectBokehPass);
            }
            finally
            {
                Graphics.ClearRandomWriteTargets();
            }
        }

        private void DrawBokehPoints(Material bokehMaterial, RenderTexture target, int pass, float blurWidth)
        {
            Graphics.SetRenderTarget(target);
            ComputeBuffer.CopyCount(_points, _drawArgs, 0);
            bokehMaterial.SetBuffer("pointBuffer", _points);
            bokehMaterial.SetTexture("_MainTex", dx11BokehTexture);
            bokehMaterial.SetVector("_Screen", new Vector4(1f / target.width, 1f / target.height, blurWidth, 0f));
            bokehMaterial.SetPass(pass);
            Graphics.DrawProceduralIndirectNow(MeshTopology.Points, _drawArgs, 0);
        }

        private void RenderDx11Low(Material dofMaterial, Material bokehMaterial, RenderTexture work, RenderTexture destination, float blurWidth)
        {
            var foregroundBlur = blurWidth * foregroundOverlap;
            var halfWidth = work.width >> 1;
            var halfHeight = work.height >> 1;

            RenderTexture low = null;
            RenderTexture low2 = null;
            RenderTexture superLow1 = null;
            RenderTexture superLow2 = null;
            RenderTexture foregroundCoc = null;
            try
            {
                low = ImageEffectMaterials.GetTemporary(halfWidth, halfHeight, work.format);
                low2 = ImageEffectMaterials.GetTemporary(halfWidth, halfHeight, work.format);

                WriteCoc(dofMaterial, work, false, blurWidth);
                Graphics.Blit(work, low, dofMaterial, DownsamplePass);

                // 明るさの変化を見るため、さらに縮小して少しぼかす
                superLow1 = ImageEffectMaterials.GetTemporary(halfWidth >> 1, halfHeight >> 1, work.format);
                superLow2 = ImageEffectMaterials.GetTemporary(halfWidth >> 1, halfHeight >> 1, work.format);
                Graphics.Blit(low, superLow1, dofMaterial, FrequencyDownsamplePass);
                dofMaterial.SetVector("_Offsets", new Vector4(0f, 1.5f, 0f, 1.5f));
                Graphics.Blit(superLow1, superLow2, dofMaterial, FrequencyBlurPass);
                dofMaterial.SetVector("_Offsets", new Vector4(1.5f, 0f, 0f, 1.5f));
                Graphics.Blit(superLow2, superLow1, dofMaterial, FrequencyBlurPass);

                if (nearBlur)
                {
                    foregroundCoc = ImageEffectMaterials.GetTemporary(halfWidth, halfHeight, work.format);
                    Graphics.Blit(work, foregroundCoc, dofMaterial, CaptureForegroundCocPass);
                }

                SetBokehParameters(bokehMaterial, superLow1, foregroundCoc, blurWidth);
                CollectBokehPoints(bokehMaterial, low, low2);

                if (nearBlur)
                {
                    dofMaterial.SetVector("_Offsets", new Vector4(0f, foregroundBlur, 0f, foregroundBlur));
                    Graphics.Blit(foregroundCoc, low, dofMaterial, ForegroundBlurPass);
                    dofMaterial.SetVector("_Offsets", new Vector4(foregroundBlur, 0f, 0f, foregroundBlur));
                    Graphics.Blit(low, foregroundCoc, dofMaterial, ForegroundBlurPass);
                    Graphics.Blit(foregroundCoc, low2, dofMaterial, MergeForegroundCocPass);
                }

                dofMaterial.SetVector("_Offsets", new Vector4(blurWidth, 0f, 0f, blurWidth));
                Graphics.Blit(low2, low, dofMaterial, BoxBlurPass);
                dofMaterial.SetVector("_Offsets", new Vector4(0f, blurWidth, 0f, blurWidth));
                Graphics.Blit(low, low2, dofMaterial, BoxBlurPass);

                DrawBokehPoints(bokehMaterial, low2, DrawBokehLowPass, blurWidth);

                dofMaterial.SetTexture("_LowRez", low2);
                dofMaterial.SetTexture("_FgOverlap", foregroundCoc);
                dofMaterial.SetVector("_Offsets", Vector4.one * ((float)work.width / low2.width) * blurWidth);
                Graphics.Blit(work, destination, dofMaterial, CombineDx11LowPass);
            }
            finally
            {
                bokehMaterial.SetTexture("_BlurredColor", null);
                bokehMaterial.SetTexture("_FgCocMask", null);
                foreach (var rt in new[] { low, low2, superLow1, superLow2, foregroundCoc })
                {
                    if (rt != null)
                    {
                        RenderTexture.ReleaseTemporary(rt);
                    }
                }
            }
        }

        private void RenderDx11High(Material dofMaterial, Material bokehMaterial, RenderTexture work, RenderTexture destination, float blurWidth)
        {
            var foregroundBlur = blurWidth * foregroundOverlap;
            var halfWidth = work.width >> 1;
            var halfHeight = work.height >> 1;

            RenderTexture low = null;
            RenderTexture result = null;
            RenderTexture superLow1 = null;
            RenderTexture superLow2 = null;
            try
            {
                low = ImageEffectMaterials.GetTemporary(work.width, work.height, work.format);
                result = ImageEffectMaterials.GetTemporary(work.width, work.height, work.format);

                WriteCoc(dofMaterial, work, false, blurWidth);

                superLow1 = ImageEffectMaterials.GetTemporary(halfWidth, halfHeight, work.format);
                superLow2 = ImageEffectMaterials.GetTemporary(halfWidth, halfHeight, work.format);
                Graphics.Blit(work, superLow1, dofMaterial, FrequencyDownsamplePass);
                dofMaterial.SetVector("_Offsets", new Vector4(0f, 1.5f, 0f, 1.5f));
                Graphics.Blit(superLow1, superLow2, dofMaterial, FrequencyBlurPass);
                dofMaterial.SetVector("_Offsets", new Vector4(1.5f, 0f, 0f, 1.5f));
                Graphics.Blit(superLow2, superLow1, dofMaterial, FrequencyBlurPass);

                if (nearBlur)
                {
                    Graphics.Blit(work, superLow2, dofMaterial, CaptureForegroundCocPass);
                }

                SetBokehParameters(bokehMaterial, superLow1, nearBlur ? superLow2 : null, blurWidth);
                CollectBokehPoints(bokehMaterial, work, low);

                if (nearBlur)
                {
                    dofMaterial.SetVector("_Offsets", new Vector4(0f, foregroundBlur, 0f, foregroundBlur));
                    Graphics.Blit(superLow2, superLow1, dofMaterial, ForegroundBlurPass);
                    dofMaterial.SetVector("_Offsets", new Vector4(foregroundBlur, 0f, 0f, foregroundBlur));
                    Graphics.Blit(superLow1, superLow2, dofMaterial, ForegroundBlurPass);
                    Graphics.Blit(superLow2, low, dofMaterial, MergeForegroundCocPass);
                }

                // 結果のアルファを先に敷き、高解像度の輪郭を保つ
                Graphics.Blit(low, result, dofMaterial, LayOutAlphaPass);

                dofMaterial.SetVector("_Offsets", new Vector4(blurWidth, 0f, 0f, blurWidth));
                Graphics.Blit(low, work, dofMaterial, BoxBlurPass);
                dofMaterial.SetVector("_Offsets", new Vector4(0f, blurWidth, 0f, blurWidth));
                Graphics.Blit(work, result, dofMaterial, BoxBlurHighPass);

                DrawBokehPoints(bokehMaterial, result, DrawBokehHighPass, blurWidth);
                Graphics.Blit(result, destination);
            }
            finally
            {
                bokehMaterial.SetTexture("_BlurredColor", null);
                bokehMaterial.SetTexture("_FgCocMask", null);
                foreach (var rt in new[] { low, result, superLow1, superLow2 })
                {
                    if (rt != null)
                    {
                        RenderTexture.ReleaseTemporary(rt);
                    }
                }
            }
        }
    }
}
