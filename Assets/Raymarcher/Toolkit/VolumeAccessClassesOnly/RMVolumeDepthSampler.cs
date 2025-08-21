using System;

using UnityEngine;

using Raymarcher.Objects.Volumes;
using Raymarcher.Utilities;

namespace Raymarcher.Toolkit
{
    using static RMVolumeUtils;

    public sealed class RMVolumeDepthSampler : IDisposable
    {
        public bool IsInitialized { get; private set; }
        public RayTraceData CurrentRaytraceData { get; private set; }
        public RenderTexture TargetWorkingRT3D { get; private set; }
        public int TargetVolumeResolution { get; private set; }
        public CommonVolumeResolution TargetCommonVolumeResolution { get; private set; }

        public readonly struct RayTraceData
        {
            public readonly int iterations;
            public readonly float pixelThreshold01;

            public RayTraceData(float pixelThreshold01 = 0.1f, int iterations = 64)
            {
                this.iterations = iterations;
                this.pixelThreshold01 = pixelThreshold01;
            }
        }

        private ComputeShader targetCS;
        private ComputeBuffer resultBuffer;
        private int csKernelIDRayTracer;
        private int csKernelIDSamplePixel;
        private int threadGroupWorker;

        private Vector4[] result;

        private const string COMPUTE_RAY_NAME = "RMTex3DDepthRayTraceCompute";
        private const string COMPUTE_RAY_KERNEL_NAME = "DepthRayTrace";
        private const string COMPUTE_PIXEL_KERNEL_NAME = "DepthSamplePixel";

        private const string COMPUTE_TEX3D = "Tex3DInput";
        private const string COMPUTE_TEXRES = "TexRes";
        private const string COMPUTE_RAY_START = "RayStart";
        private const string COMPUTE_RAY_END = "RayEnd";
        private const string COMPUTE_ITERS = "Iterations";
        private const string COMPUTE_THRESH = "Threshold";
        private const string COMPUTE_RESULT = "Result";

        private const int THREAD_GROUPS = 1;

        public RMVolumeDepthSampler(RenderTexture targetRT3D, RayTraceData raytraceData)
            => Initialize(targetRT3D, raytraceData);

        public void Initialize(RenderTexture targetRT3D, RayTraceData raytraceData)
        {
            if (targetRT3D == null)
                return;

            if (IsInitialized)
                Dispose();

            var shaderSource = Resources.Load<ComputeShader>(COMPUTE_RAY_NAME);
            if (shaderSource == null)
            {
                RMDebug.Debug(typeof(RMVolumeDepthSampler), $"Couldn't find a compute shader for modifying a 3D render texture while initializing the depth sampler. Required compute shader in resources: {COMPUTE_RAY_NAME}", true);
                return;
            }

            targetCS = UnityEngine.Object.Instantiate(shaderSource);
            targetCS.name = COMPUTE_RAY_NAME;

            threadGroupWorker = THREAD_GROUPS;

            csKernelIDRayTracer = targetCS.FindKernel(COMPUTE_RAY_KERNEL_NAME);
            csKernelIDSamplePixel = targetCS.FindKernel(COMPUTE_PIXEL_KERNEL_NAME);

            IsInitialized = true;

            Update(targetRT3D, raytraceData);
        }

        public void Update(RenderTexture targetRT3D, RayTraceData raytraceData)
        {
            if (!IsInitialized)
            {
                RMDebug.Debug(typeof(RMVolumeDepthSampler), $"Volume Depth Sampler is not initialized! Call '{nameof(Initialize)}' first.", false);
                return;
            }

            if (!TryGetCommonVolumeResolutionFromRT3D(targetRT3D, out CommonVolumeResolution volumeRes))
                return;

            TargetVolumeResolution = GetCommonVolumeResolution(volumeRes);
            TargetCommonVolumeResolution = volumeRes;

            CurrentRaytraceData = raytraceData;

            TargetWorkingRT3D = targetRT3D;

            targetCS.SetInt(COMPUTE_TEXRES, TargetVolumeResolution);
            targetCS.SetInt(COMPUTE_ITERS, Mathf.Clamp(CurrentRaytraceData.iterations, 8, 512));
            targetCS.SetFloat(COMPUTE_THRESH, Mathf.Clamp01(CurrentRaytraceData.pixelThreshold01));

            result = new Vector4[1];
            if (resultBuffer != null)
                resultBuffer.Release();
            resultBuffer = new ComputeBuffer(result.Length, sizeof(float) * 4);

            targetCS.SetTexture(csKernelIDRayTracer, COMPUTE_TEX3D, TargetWorkingRT3D);
            targetCS.SetTexture(csKernelIDSamplePixel, COMPUTE_TEX3D, TargetWorkingRT3D);
        }

        public void Dispose()
        {
            TargetWorkingRT3D = null;
            if (targetCS != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(targetCS);
                else
                    UnityEngine.Object.DestroyImmediate(targetCS);
            }
            targetCS = null;
            resultBuffer?.Release();
            resultBuffer = null;
            result = null;
            IsInitialized = false;
        }

        public bool SampleVolumeDepth(out Vector3 hitWorldSpacePosition, Vector3 rayOriginWorldSpace, Vector3 rayDirectionNormalized, RMSdf_VolumeBoxBase targetVolume, float rayLengthWorldSpace = 1, bool moduloWrap = false)
        {
            hitWorldSpacePosition = Vector3.zero;
            if (!IsInitialized)
            {
                RMDebug.Debug(typeof(RMVolumeDepthSampler), $"Volume Depth Sampler is not initialized. Call '{nameof(Initialize)}' first.", true);
                return false;
            }

            Vector3 rayEnd = rayOriginWorldSpace + rayLengthWorldSpace * rayDirectionNormalized;

            if (SampleVolumeDepthNative(out hitWorldSpacePosition,
                    moduloWrap 
                    ? ConvertWorldToVolumeSpaceModuloWrap(rayOriginWorldSpace, targetVolume, TargetVolumeResolution) 
                    : ConvertWorldToVolumeSpace(rayOriginWorldSpace, targetVolume, TargetVolumeResolution, true),
                    moduloWrap 
                    ? ConvertWorldToVolumeSpaceModuloWrap(rayEnd, targetVolume, TargetVolumeResolution)
                    : ConvertWorldToVolumeSpace(rayEnd, targetVolume, TargetVolumeResolution, true)))
            {
                Transform volumeTrans = targetVolume.transform;
                hitWorldSpacePosition = ConvertVolumeToWorldSpace(hitWorldSpacePosition,
                    TargetVolumeResolution,
                    volumeTrans.position,
                    volumeTrans.rotation,
                    volumeTrans.localScale,
                    targetVolume.volumeSize);

                if(moduloWrap)
                {
                    float size = targetVolume.volumeSize;
                    float size2x = size * 2;
                    hitWorldSpacePosition.x = ConvertModuloWrapValueToWorldSpace(rayEnd.x, hitWorldSpacePosition.x, size, size2x);
                    hitWorldSpacePosition.y = ConvertModuloWrapValueToWorldSpace(rayEnd.y, hitWorldSpacePosition.y, size, size2x);
                    hitWorldSpacePosition.z = ConvertModuloWrapValueToWorldSpace(rayEnd.z, hitWorldSpacePosition.z, size, size2x);
                }
                return true;
            }
            else
                return false;
        }

        public bool SampleVolumeDepthNative(out Vector3 hitVolumeSpacePosition, Vector3 rayOriginVolumeSpace, Vector3 rayEndVolumeSpace)
        {
            hitVolumeSpacePosition = Vector3.zero;
            if (!IsInitialized)
            {
                RMDebug.Debug(typeof(RMVolumeDepthSampler), $"Volume Depth Sampler is not initialized. Call '{nameof(Initialize)}' first.", true);
                return false;
            }

            targetCS.SetVector(COMPUTE_RAY_START, rayOriginVolumeSpace);
            targetCS.SetVector(COMPUTE_RAY_END, rayEndVolumeSpace);
            result = new Vector4[1];
            resultBuffer.SetData(result);
            targetCS.SetBuffer(csKernelIDRayTracer, COMPUTE_RESULT, resultBuffer);
            targetCS.Dispatch(csKernelIDRayTracer, threadGroupWorker, threadGroupWorker, threadGroupWorker);
            resultBuffer.GetData(result);

            if (result[0].w != 0)
            {
                hitVolumeSpacePosition = result[0];
                return true;
            }
            else
                return false;
        }

        public void SampleVolumePixel(out Vector3 sampledPixelResult, Vector3 pointWorldSpace, RMSdf_VolumeBoxBase targetVolume, bool moduloWrap = false)
            => SampleVolumePixelNative(out sampledPixelResult, moduloWrap
                ? ConvertWorldToVolumeSpaceModuloWrap(pointWorldSpace, targetVolume, TargetVolumeResolution)
                : ConvertWorldToVolumeSpace(pointWorldSpace, targetVolume, TargetVolumeResolution));

        public void SampleVolumePixelNative(out Vector3 sampledPixelResult, Vector3 pointVolumeSpace)
        {
            sampledPixelResult = Vector2.zero;
            if (!IsInitialized)
            {
                RMDebug.Debug(typeof(RMVolumeDepthSampler), $"Volume Depth Sampler is not initialized. Call '{nameof(Initialize)}' first.", true);
                return;
            }

            targetCS.SetVector(COMPUTE_RAY_START, pointVolumeSpace);
            result = new Vector4[1];
            resultBuffer.SetData(result);
            targetCS.SetBuffer(csKernelIDSamplePixel, COMPUTE_RESULT, resultBuffer);
            targetCS.Dispatch(csKernelIDSamplePixel, threadGroupWorker, threadGroupWorker, threadGroupWorker);
            resultBuffer.GetData(result);

            sampledPixelResult = new Vector3(result[0].x, result[0].y, result[0].z);
        }

        private static float ConvertModuloWrapValueToWorldSpace(float originalValue, float moduloWrapValue, float size, float size2x)
        {
            // In worldspace - the target volumebox must be at position 0,0,0!
            if (Mathf.Abs(originalValue) > size)
            {
                float multiplier = Mathf.Floor((Mathf.Abs(originalValue) + size) / size2x);
                float peak = Mathf.Sign(originalValue) * (size2x * multiplier);
                float diff = (originalValue < 0 ? originalValue > peak : originalValue < peak)
                    ? Mathf.Abs(peak) - Mathf.Abs(moduloWrapValue) : Mathf.Abs(peak) + Mathf.Abs(moduloWrapValue);
                moduloWrapValue = Mathf.Sign(originalValue) * diff;
            }
            return moduloWrapValue;
        }
    }
}