using System;

using UnityEngine;

using Raymarcher.Objects.Volumes;
using Raymarcher.Utilities;

namespace Raymarcher.Toolkit
{
    using static RMVolumeUtils;
    using static RMTextureUtils;

    public sealed class RMVolumeVoxelPainter : IDisposable
    {
        public bool IsInitialized { get; private set; }
        public bool IsInitializedWithTargetTex3DVolumeBox
        {
            get
            {
                if (!IsInitialized)
                {
                    RMDebug.Debug(this, $"'{nameof(RMVolumeVoxelPainter)}' is not initialized. Call '{nameof(InitializeForTargetTex3DVolumeBox)}' first before painting voxels!", true);
                    return false;
                }
                if (!TargetTex3DVolumeBox)
                {
                    RMDebug.Debug(this, $"Field '{nameof(TargetTex3DVolumeBox)}' is null! In order to use the voxel painter, assign a correct Tex3D Volume Box!", true);
                    return false;
                }
                return true;
            }
        }
        public int TargetVolumeResolution { get; private set; }
        public CommonVolumeResolution TargetCommonVolumeResolution { get; private set; }

        public RMSdf_Tex3DVolumeBox TargetTex3DVolumeBox { get; private set; }
        public RenderTexture TargetWorkingRT3D { get; private set; }
        public Texture3D InitialTex3D { get; private set; }

        private int csKernelID;
        private ComputeShader targetCS;

        private const string COMPUTE_NAME = "RMTex3DVoxelPainterCompute";
        private const string COMPUTE_KERNEL_NAME = "VolumeVoxelPainter";
        private const string COMPUTE_TEX3D = "Tex3DInputOutput";
        private const string COMPUTE_COORDS = "BrushCoords";
        private const string COMPUTE_COORDS_MIN = "BrushCoordsMin";
        private const string COMPUTE_COORDS_MAX = "BrushCoordsMax";
        private const string COMPUTE_RADIUS = "BrushRadius";
        private const string COMPUTE_SMOOTHNESS = "BrushSmoothness";
        private const string COMPUTE_INTENS = "BrushIntensity";
        private const string COMPUTE_MATEXCP = "MaterialException";
        private const string COMPUTE_MATCOUNT = "MaterialCount";
        private const string COMPUTE_MATEXCPINC = "IncludeExcept";
        private const string COMPUTE_MAT = "MaterialValue";
        private const string COMPUTE_EXTRA = "ExtraValue";
        private const string COMPUTE_EXTRAINC = "IncludeExtra";
        private const string COMPUTE_TEXRES = "TexRes";

        private const int THREAD_GROUPS = 8;

        public RMVolumeVoxelPainter(CommonVolumeResolution targetCommonVolumeResolution, RMSdf_Tex3DVolumeBox targetTex3DVolumeBox, Texture3D initialVolumeTexture3D = null)
            => InitializeForTargetTex3DVolumeBox(targetCommonVolumeResolution, targetTex3DVolumeBox, initialVolumeTexture3D);

        public RMVolumeVoxelPainter(RenderTexture targetRT3D)
            => InitializeForTargetRenderTexture3D(targetRT3D);

        public readonly struct MaterialData
        {
            public readonly int materialInstanceIndex;
            public readonly int materialTotalCount;
            public readonly VoxelException voxelException;

            public MaterialData(int materialInstanceIndex, int materialTotalCount, VoxelException voxelException = default)
            {
                this.materialInstanceIndex = materialInstanceIndex;
                this.materialTotalCount = materialTotalCount;
                this.voxelException = voxelException;
            }
        }

        public readonly struct VoxelException
        {
            public readonly int maxMaterialInstanceIndexAllowed;
            public readonly bool useVoxelException;

            public VoxelException(int maxMaterialInstanceIndexAllowed)
            {
                this.maxMaterialInstanceIndexAllowed = maxMaterialInstanceIndexAllowed;
                useVoxelException = maxMaterialInstanceIndexAllowed > 0;
            }
        }

        public void InitializeForTargetTex3DVolumeBox(CommonVolumeResolution targetCommonVolumeResolution, RMSdf_Tex3DVolumeBox targetTex3DVolumeBox, Texture3D initialVolumeTexture3D = null)
        {
            if (IsInitialized)
                Dispose();

            TargetTex3DVolumeBox = targetTex3DVolumeBox;
            if (TargetTex3DVolumeBox == null)
            {
                RMDebug.Debug(this, $"Couldn't initialize the voxel painter. Input parameter '{nameof(targetTex3DVolumeBox)}' is null!", true);
                return;
            }

            TargetCommonVolumeResolution = targetCommonVolumeResolution;
            TargetVolumeResolution = GetCommonVolumeResolution(TargetCommonVolumeResolution);

            RenderTexture workingTex;

            if (initialVolumeTexture3D != null)
            {
                if (!CompareTex3DDimensions(initialVolumeTexture3D, TargetVolumeResolution))
                    return;
                InitialTex3D = initialVolumeTexture3D;
                workingTex = ConvertTexture3DToRenderTexture3D(InitialTex3D);
            }
            else
            {
                workingTex = CreateDynamic3DRenderTexture(TargetVolumeResolution, targetTex3DVolumeBox.name + "_Volume3D");
            }

            InitializeForTargetRenderTexture3D(workingTex);
        }

        public void InitializeForTargetRenderTexture3D(RenderTexture targetRT3D)
        {
            if (targetRT3D == null)
                return;

            if (IsInitialized)
                Dispose();

            ComputeShader shaderResource = Resources.Load<ComputeShader>(COMPUTE_NAME);
            if (shaderResource == null)
            {
                RMDebug.Debug(this, $"Couldn't find a compute shader for modifying a 3D render texture while initializing the volume voxel painter. Requred compute shader in resources: {COMPUTE_NAME}", true);
                return;
            }

            targetCS = UnityEngine.Object.Instantiate(shaderResource);
            targetCS.name = COMPUTE_NAME;

            csKernelID = targetCS.FindKernel(COMPUTE_KERNEL_NAME);

            IsInitialized = true;

            UpdateNewTargetRT3D(targetRT3D, true);
        }

        public bool UpdateNewTargetRT3D(RenderTexture newTargetRT3D, bool updateTargetTex3DVolumeBoxIfExists = true)
        {
            if(!IsInitialized)
            {
                RMDebug.Debug(this, $"'{nameof(RMVolumeVoxelPainter)}' is not initialized. Call '{nameof(InitializeForTargetTex3DVolumeBox)}' or '{nameof(InitializeForTargetRenderTexture3D)}' first before using the Voxel Painter!", true);
                return false;
            }

            if (newTargetRT3D == null)
                return false;

            if (!TryGetCommonVolumeResolutionFromRT3D(newTargetRT3D, out CommonVolumeResolution volumeRes))
                return false;

            TargetCommonVolumeResolution = volumeRes;
            TargetVolumeResolution = GetCommonVolumeResolution(TargetCommonVolumeResolution);
            TargetWorkingRT3D = newTargetRT3D;

            targetCS.SetTexture(csKernelID, COMPUTE_TEX3D, TargetWorkingRT3D);
            targetCS.SetInt(COMPUTE_TEXRES, TargetVolumeResolution);

            if (updateTargetTex3DVolumeBoxIfExists && TargetTex3DVolumeBox != null)
                TargetTex3DVolumeBox.VolumeTexture = TargetWorkingRT3D;

            return true;
        }

        public void AttachNewTargetTex3DVolumeBox(RMSdf_Tex3DVolumeBox newTargetTex3DVolumeBox)
        {
            TargetTex3DVolumeBox = newTargetTex3DVolumeBox;
        }

        public void DetachResources()
        {
            TargetWorkingRT3D = null;
            TargetTex3DVolumeBox = null;
        }

        public void Dispose()
        {
            if (TargetWorkingRT3D != null)
            {
                TargetWorkingRT3D.Release();
                TargetWorkingRT3D = null;
            }

            if (targetCS != null)
            {
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(targetCS);
                else
                    UnityEngine.Object.DestroyImmediate(targetCS);
                targetCS = null;
            }

            TargetTex3DVolumeBox = null;
            InitialTex3D = null;

            IsInitialized = false;
        }

        public void PaintFullVoxel(
            Vector3 worldSpaceCoordinates, 
            float worldSpaceRadius, 
            float brushIntensity01 = 0.5f, 
            float brushSmoothness01 = 1, 
            bool erase = false,
            MaterialData materialData = default,
            bool moduloWrap = false)
        {
            if (!IsInitializedWithTargetTex3DVolumeBox)
                return;

            targetCS.SetFloat(COMPUTE_EXTRAINC, 0);
            ConvertInputsAndDispatch(worldSpaceCoordinates, worldSpaceRadius, brushIntensity01, brushSmoothness01, erase, materialData, moduloWrap);
        }

        public void PaintFullVoxelNative(
            Vector3 volumeSpaceCoordinates,
            float volumeSpaceRadius,
            float brushIntensity01 = 0.5f,
            float brushSmoothness01 = 1,
            bool erase = false,
            MaterialData materialData = default)
        {
            if (!IsInitialized)
                return;

            targetCS.SetFloat(COMPUTE_EXTRAINC, 0);
            DispatchCommon(volumeSpaceCoordinates, volumeSpaceRadius, brushIntensity01, brushSmoothness01, erase, materialData);
        }

        public void PaintMaterialOnly(
            Vector3 worldSpaceCoordinates,
            MaterialData materialData,
            float worldSpaceRadius,
            float brushSmoothness01 = 1,
            bool moduloWrap = false)
        {
            if (!IsInitializedWithTargetTex3DVolumeBox)
                return;

            targetCS.SetFloat(COMPUTE_EXTRAINC, 0);
            ConvertInputsAndDispatch(worldSpaceCoordinates, worldSpaceRadius, 0, brushSmoothness01, false, materialData, moduloWrap);
        }

        public void PaintMaterialOnlyNative(
            Vector3 volumeSpaceCoordinates,
            MaterialData materialData,
            float volumeSpaceRadius,
            float brushSmoothness01 = 1)
        {
            if (!IsInitialized)
                return;

            targetCS.SetFloat(COMPUTE_EXTRAINC, 0);
            DispatchCommon(volumeSpaceCoordinates, volumeSpaceRadius, 0, brushSmoothness01, false, materialData);
        }

        public void PaintToExtraChannelOnly(
            Vector3 worldSpaceCoordinates,
            float worldSpaceRadius,
            float channelValue01,
            float brushSmoothness01,
            MaterialData materialData = default,
            bool moduloWrap = false)
        {
            if (!IsInitializedWithTargetTex3DVolumeBox)
                return;

            targetCS.SetFloat(COMPUTE_EXTRAINC, 1);
            targetCS.SetFloat(COMPUTE_EXTRA, channelValue01);
            ConvertInputsAndDispatch(worldSpaceCoordinates, worldSpaceRadius, 0, brushSmoothness01, false, materialData, moduloWrap);
        }

        public void PaintToExtraChannelOnlyNative(
            Vector3 volumeSpaceCoordinates,
            float volumeSpaceRadius,
            float channelValue01,
            float brushSmoothness01,
            MaterialData materialData = default)
        {
            if (!IsInitialized)
                return;

            targetCS.SetFloat(COMPUTE_EXTRAINC, 1);
            targetCS.SetFloat(COMPUTE_EXTRA, channelValue01);
            DispatchCommon(volumeSpaceCoordinates, volumeSpaceRadius, 0, brushSmoothness01, false, materialData);
        }

        private void ConvertInputsAndDispatch(Vector3 worldSpaceCoordinates, float worldSpaceRadius, float brushIntensity01, float brushSmoothness01, bool erase, MaterialData materialData, bool moduloWrap)
        {
            DispatchCommon(
                moduloWrap ? ConvertWorldToVolumeSpaceModuloWrap(worldSpaceCoordinates, TargetTex3DVolumeBox, TargetVolumeResolution) : ConvertWorldToVolumeSpace(worldSpaceCoordinates, TargetTex3DVolumeBox, TargetVolumeResolution),
                Mathf.Abs(ConvertWorldToVolumeSpace(worldSpaceRadius, TargetVolumeResolution, TargetTex3DVolumeBox.volumeSize)),
                brushIntensity01, brushSmoothness01, erase, materialData);
        }

        private void DispatchCommon(Vector3 volumeSpaceCoords, float volumeSpaceRadius, float brushIntensity01, float brushSmoothness01, bool erase, MaterialData materialData)
        {
            targetCS.SetVector(COMPUTE_COORDS, volumeSpaceCoords);
            targetCS.SetFloat(COMPUTE_RADIUS, volumeSpaceRadius);
            targetCS.SetFloat(COMPUTE_SMOOTHNESS, 1 - Mathf.Clamp01(brushSmoothness01));
            targetCS.SetFloat(COMPUTE_INTENS, Mathf.Clamp(erase ? -brushIntensity01 : brushIntensity01, -1, 1));
            float matCount = Mathf.Clamp(materialData.materialTotalCount, 0f, 99f);
            targetCS.SetFloat(COMPUTE_MAT, Mathf.Clamp01((float)Mathf.Clamp(materialData.materialInstanceIndex, 0f, 99f) / matCount));

            targetCS.SetFloat(COMPUTE_MATEXCPINC, materialData.voxelException.useVoxelException ? 1f : 0f);
            targetCS.SetFloat(COMPUTE_MATEXCP, Mathf.Clamp01(materialData.voxelException.maxMaterialInstanceIndexAllowed / (float)matCount));

            float minX = Mathf.Max(0, volumeSpaceCoords.x - volumeSpaceRadius);
            float maxX = Mathf.Min(TargetVolumeResolution - 1, volumeSpaceCoords.x + volumeSpaceRadius);
            float minY = Mathf.Max(0, volumeSpaceCoords.y - volumeSpaceRadius);
            float maxY = Mathf.Min(TargetVolumeResolution - 1, volumeSpaceCoords.y + volumeSpaceRadius);
            float minZ = Mathf.Max(0, volumeSpaceCoords.z - volumeSpaceRadius);
            float maxZ = Mathf.Min(TargetVolumeResolution - 1, volumeSpaceCoords.z + volumeSpaceRadius);

            float regionWidth = maxX - minX + 1;
            float regionHeight = maxY - minY + 1;
            float regionDepth = maxZ - minZ + 1;

            targetCS.SetVector(COMPUTE_COORDS_MIN, new Vector4(minX, minY, minZ));
            targetCS.SetVector(COMPUTE_COORDS_MAX, new Vector4(maxX, maxY, maxZ));

            targetCS.Dispatch(csKernelID,
                Mathf.CeilToInt(regionWidth / THREAD_GROUPS),
                Mathf.CeilToInt(regionHeight / THREAD_GROUPS),
                Mathf.CeilToInt(regionDepth / THREAD_GROUPS));
        }
    }
}