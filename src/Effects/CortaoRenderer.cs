using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using COM3D2.MotionTimelineEditor;
using UnityEngine;

namespace CRC3D3.PostEffects.Plugin
{
    /// <summary>
    /// CORTAO (https://github.com/theagentd/CORTAO) の前処理・本処理・フィルタを compute shader で回し、遮蔽量の RT を作る。
    /// 詰めたデータの RT と遮蔽体のテーブルを持つので、使い終わったら Dispose する
    /// </summary>
    public sealed class CortaoRenderer : IDisposable
    {
        private const string ComputeAsset = "cortaoao";
        private const string LutResource = "CortaoOccluderLut16.bin";
        private const int LutWidth = 24;
        private const int LutHeight = 24;
        private const int LutDepth = 16;
        private const int FilterPixelsPerThread = 2;
        private const int FilterGroupSize = 8;

        private static readonly int PackedResolutionId = Shader.PropertyToID("_CortaoPackedResolution");
        private static readonly int RandomSeedId = Shader.PropertyToID("_CortaoRandomSeed");
        private static readonly int MipCountId = Shader.PropertyToID("_CortaoMipCount");
        private static readonly int PackedDataId = Shader.PropertyToID("_CortaoPackedData");
        private static readonly int DepthScaleId = Shader.PropertyToID("_CortaoDepthScale");
        private static readonly int DepthOffsetId = Shader.PropertyToID("_CortaoDepthOffset");
        private static readonly int NormalBiasId = Shader.PropertyToID("_CortaoNormalBias");
        private static readonly int RadiusId = Shader.PropertyToID("_CortaoRadius");
        private static readonly int UnprojectParamsId = Shader.PropertyToID("_CortaoUnprojectParams");
        private static readonly int ProjectionParamsId = Shader.PropertyToID("_CortaoProjectionParams");
        private static readonly int MaxApparentCircleRadiusCoefficientId =
            Shader.PropertyToID("_CortaoMaxApparentCircleRadiusCoefficient");
        private static readonly int MipBiasId = Shader.PropertyToID("_CortaoMipBias");
        private static readonly int InverseMaxSlopeCompensationId = Shader.PropertyToID("_CortaoInverseMaxSlopeCompensation");
        private static readonly int BackfaceThresholdId = Shader.PropertyToID("_CortaoBackfaceThreshold");
        private static readonly int BackfaceBoostId = Shader.PropertyToID("_CortaoBackfaceBoost");
        private static readonly int IntensityId = Shader.PropertyToID("_CortaoIntensity");
        private static readonly int OccluderLutId = Shader.PropertyToID("_CortaoOccluderLut");
        private static readonly int OcclusionOutputId = Shader.PropertyToID("_CortaoOcclusionOutput");
        private static readonly int FilterDepthSensitivityId = Shader.PropertyToID("_CortaoFilterDepthSensitivity");
        private static readonly int FilterNormalSensitivityId = Shader.PropertyToID("_CortaoFilterNormalSensitivity");
        private static readonly int OcclusionInputId = Shader.PropertyToID("_CortaoOcclusionInput");
        private static readonly int FilterOutputId = Shader.PropertyToID("_CortaoFilterOutput");
        private static readonly int[] PackedMipIds = BuildPackedMipIds();

        private const string DepthTextureName = "_CameraDepthTexture";
        private const string DepthNormalsTextureName = "_CameraDepthNormalsTexture";

        // 毎フレームの警告出力は採らない。同じ原因のログが繰り返される
        private static readonly HashSet<string> _reportedReasons = new HashSet<string>();

        // 失敗をインスタンスごとに覚える案は採らない。AO の OFF→ON やカメラの交換で作り直されるたびに、同じ失敗を黙って繰り返す
        private static bool _broken;

        // 毎フレームの対応判定とカーネル検索は採らない。環境で決まる可否のためにバンドルとカーネルの確認を繰り返す
        private static bool? _supported;
        private static ComputeShader _compute;
        private static int _prepassKernel;
        private static int _filterKernel;
        private static int[] _mainKernels;

        private RenderTexture _packed;
        private Texture3D _lut;

        /// <summary>
        /// camera の今フレームの深度・深度法線から遮蔽量 (0 = 遮蔽なし) の R8 の一時 RT を作って返す。
        /// 返した RT は呼び出し側が RenderTexture.ReleaseTemporary で返す。
        /// 使えない・失敗したときは null を返す (例外は出さず、理由ごとに 1 回だけログを出す)
        /// </summary>
        public RenderTexture Render(Camera camera, int width, int height, ObscuranceEffect.CortaoQuality quality,
            float radius, float screenRadius, float slopeCompensation, float backfaceBoost, float intensity)
        {
            RenderTexture occlusion = null;
            RenderTexture filtered = null;
            try
            {
                return RenderCore(camera, width, height, quality, radius, screenRadius, slopeCompensation,
                    backfaceBoost, intensity, ref occlusion, ref filtered);
            }
            catch (Exception e)
            {
                _broken = true;
                Report("exception", "CORTAO の描画に失敗したため、以後は Kino で描きます: " + e.Message);
                return null;
            }
            finally
            {
                if (occlusion != null)
                {
                    RenderTexture.ReleaseTemporary(occlusion);
                }
                if (filtered != null)
                {
                    RenderTexture.ReleaseTemporary(filtered);
                }
            }
        }

        /// <summary>
        /// Render の本体。occlusion・filtered は借りた一時 RT の置き場で、成功時は filtered を返して両方を null にする。
        /// 例外で抜けたときに残っている RT は Render が返す
        /// </summary>
        private RenderTexture RenderCore(Camera camera, int width, int height, ObscuranceEffect.CortaoQuality quality,
            float radius, float screenRadius, float slopeCompensation, float backfaceBoost, float intensity,
            ref RenderTexture occlusion, ref RenderTexture filtered)
        {
            if (_broken)
            {
                return null;
            }
            var compute = PrepareCompute();
            if (compute == null)
            {
                return null;
            }
            if (camera.orthographic)
            {
                Report("orthographic", "平行投影のカメラでは CORTAO を使えないため、Kino で描きます");
                return null;
            }
            if (Mathf.Min(width, height) < CortaoParameters.MinScreenSize || Mathf.Max(width, height) > 0xFFFF)
            {
                Report("size", "画面の大きさが CORTAO の対応範囲外のため、Kino で描きます");
                return null;
            }
            var depth = Shader.GetGlobalTexture(DepthTextureName);
            if (depth == null || depth.width != width || depth.height != height)
            {
                Report("depth", "深度テクスチャが画面と同じ大きさで用意されていないため、Kino で描きます");
                return null;
            }

            var parameters = CortaoParameters.Compute(
                camera.projectionMatrix, width, height, camera.nearClipPlane, camera.farClipPlane,
                SystemInfo.usesReversedZBuffer, radius, screenRadius, slopeCompensation, backfaceBoost, intensity);

            EnsurePacked(width, height);
            EnsureLut();
            SetCommonParameters(compute, parameters);

            var prepass = _prepassKernel;
            compute.SetTextureFromGlobal(prepass, DepthTextureName, DepthTextureName);
            compute.SetTextureFromGlobal(prepass, DepthNormalsTextureName, DepthNormalsTextureName);
            for (var i = 0; i < PackedMipIds.Length; i++)
            {
                compute.SetTexture(prepass, PackedMipIds[i], _packed, i);
            }
            compute.SetFloat(DepthScaleId, parameters.depthScale);
            compute.SetFloat(DepthOffsetId, parameters.depthOffset);
            compute.Dispatch(prepass, Groups(width, 8), Groups(height, 8), 1);

            occlusion = GetOcclusionTexture(width, height);
            var main = _mainKernels[(int)CortaoParameters.Normalize(quality)];
            compute.SetTexture(main, PackedDataId, _packed);
            compute.SetTextureFromGlobal(main, DepthNormalsTextureName, DepthNormalsTextureName);
            compute.SetTexture(main, OccluderLutId, _lut);
            compute.SetTexture(main, OcclusionOutputId, occlusion);
            compute.SetFloat(NormalBiasId, parameters.normalBias);
            compute.SetFloat(RadiusId, parameters.radius);
            compute.SetVector(UnprojectParamsId, parameters.unprojectParams);
            compute.SetVector(ProjectionParamsId, parameters.projectionParams);
            compute.SetFloat(MaxApparentCircleRadiusCoefficientId, parameters.maxApparentCircleRadiusCoefficient);
            compute.SetFloat(MipBiasId, parameters.mipBias);
            compute.SetFloat(InverseMaxSlopeCompensationId, parameters.inverseMaxSlopeCompensation);
            compute.SetFloat(BackfaceThresholdId, CortaoParameters.BackfaceThreshold);
            compute.SetFloat(BackfaceBoostId, parameters.backfaceBoost);
            compute.SetFloat(IntensityId, parameters.intensity);
            compute.Dispatch(main, Groups(width, 16), Groups(height, 16), 1);

            filtered = GetOcclusionTexture(width, height);
            var filter = _filterKernel;
            compute.SetTexture(filter, PackedDataId, _packed);
            compute.SetTexture(filter, OcclusionInputId, occlusion);
            compute.SetTexture(filter, FilterOutputId, filtered);
            compute.SetFloat(FilterDepthSensitivityId, CortaoParameters.FilterDepthSensitivity);
            compute.SetFloat(FilterNormalSensitivityId, CortaoParameters.FilterNormalSensitivity);
            compute.Dispatch(filter,
                Groups(Groups(width, FilterPixelsPerThread), FilterGroupSize),
                Groups(Groups(height, FilterPixelsPerThread), FilterGroupSize), 1);

            RenderTexture.ReleaseTemporary(occlusion);
            occlusion = null;
            var result = filtered;
            filtered = null;
            return result;
        }

        public void Dispose()
        {
            if (_packed != null)
            {
                _packed.Release();
                UnityEngine.Object.DestroyImmediate(_packed);
                _packed = null;
            }
            if (_lut != null)
            {
                UnityEngine.Object.DestroyImmediate(_lut);
                _lut = null;
            }
        }

        private static ComputeShader PrepareCompute()
        {
            if (_supported == null)
            {
                _supported = CheckSupport(out _compute);
            }
            return _supported.Value ? _compute : null;
        }

        private static bool CheckSupport(out ComputeShader compute)
        {
            compute = null;
            if (!SystemInfo.supportsComputeShaders ||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.RFloat) ||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.R8) ||
                !SystemInfo.SupportsTextureFormat(TextureFormat.R16))
            {
                Report("support", "この環境は CORTAO に要る compute shader・テクスチャ形式に対応していないため、Kino で描きます");
                return false;
            }
            compute = EffectShaders.GetComputeShader(EffectShaders.CrcPostEffects, ComputeAsset);
            if (compute == null)
            {
                Report("asset", "CORTAO の compute shader が無いため、Kino で描きます");
                return false;
            }
            var qualities = (ObscuranceEffect.CortaoQuality[])Enum.GetValues(typeof(ObscuranceEffect.CortaoQuality));
            var names = new List<string> { "Prepass", "Filter" };
            foreach (var quality in qualities)
            {
                names.Add(CortaoParameters.MainKernelName(quality));
            }
            foreach (var kernel in names)
            {
                if (!compute.HasKernel(kernel))
                {
                    Report("kernel", "CORTAO のカーネル " + kernel + " が無いため、Kino で描きます");
                    compute = null;
                    return false;
                }
            }

            _prepassKernel = compute.FindKernel("Prepass");
            _filterKernel = compute.FindKernel("Filter");
            _mainKernels = new int[qualities.Length];
            foreach (var quality in qualities)
            {
                _mainKernels[(int)quality] = compute.FindKernel(CortaoParameters.MainKernelName(quality));
            }
            return true;
        }

        private static void SetCommonParameters(ComputeShader compute, CortaoParameters parameters)
        {
            compute.SetInt(PackedResolutionId, unchecked((int)parameters.packedResolution));
            // 毎フレーム異なる乱数の種は採らない。時間方向のフィルタが無いので、ノイズがちらつく
            compute.SetInt(RandomSeedId, 0);
            compute.SetInt(MipCountId, CortaoParameters.MipCount);
        }

        private void EnsurePacked(int width, int height)
        {
            if (_packed != null && _packed.IsCreated() && _packed.width == width && _packed.height == height)
            {
                return;
            }
            if (_packed != null)
            {
                _packed.Release();
                UnityEngine.Object.DestroyImmediate(_packed);
            }
            _packed = new RenderTexture(width, height, 0, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear)
            {
                name = "PostEffects_CortaoPacked",
                useMipMap = true,
                autoGenerateMips = false,
                enableRandomWrite = true,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            if (!_packed.Create())
            {
                throw new InvalidOperationException("詰めたデータの RT を作れませんでした");
            }
        }

        private void EnsureLut()
        {
            if (_lut != null)
            {
                return;
            }
            byte[] bytes;
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(LutResource))
            {
                if (stream == null)
                {
                    throw new InvalidOperationException("遮蔽体のテーブルのリソースがありません: " + LutResource);
                }
                bytes = new byte[stream.Length];
                var read = 0;
                while (read < bytes.Length)
                {
                    var n = stream.Read(bytes, read, bytes.Length - read);
                    if (n <= 0)
                    {
                        throw new EndOfStreamException("遮蔽体のテーブルを最後まで読めませんでした");
                    }
                    read += n;
                }
            }
            _lut = new Texture3D(LutWidth, LutHeight, LutDepth, TextureFormat.R16, false)
            {
                name = "PostEffects_CortaoOccluderLut",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            _lut.SetPixelData(bytes, 0);
            _lut.Apply(false, true);
        }

        private static RenderTexture GetOcclusionTexture(int width, int height)
        {
            var desc = new RenderTextureDescriptor(width, height, RenderTextureFormat.R8, 0)
            {
                enableRandomWrite = true,
                sRGB = false,
            };
            var rt = RenderTexture.GetTemporary(desc);
            var previous = RenderTexture.active;
            try
            {
                // 未初期化のまま使う案は採らない。本処理もフィルタも空の画素を書かないので、前の内容が残る
                Graphics.SetRenderTarget(rt);
                GL.Clear(false, true, Color.clear);
            }
            catch
            {
                RenderTexture.ReleaseTemporary(rt);
                throw;
            }
            finally
            {
                RenderTexture.active = previous;
            }
            return rt;
        }

        private static int Groups(int size, int groupSize)
        {
            return (size + groupSize - 1) / groupSize;
        }

        private static int[] BuildPackedMipIds()
        {
            var ids = new int[CortaoParameters.MipCount];
            for (var i = 0; i < ids.Length; i++)
            {
                ids[i] = Shader.PropertyToID("_CortaoPackedMip" + i);
            }
            return ids;
        }

        private static void Report(string kind, string message)
        {
            if (_reportedReasons.Add(kind))
            {
                MTEUtils.LogWarning(message);
            }
        }
    }
}
