using UnityEngine;

using Raymarcher.Toolkit;
using Raymarcher.Attributes;
using Raymarcher.Utilities;
using Raymarcher.Objects.Volumes;

namespace Raymarcher.ExampleContent
{
    using static RMAttributes;
    using static RMVolumeUtils;

    public sealed class RMSample_VolumeBrushLocator : MonoBehaviour
    {
        [Space]
        [SerializeField] private bool autoInitialize = false;
        [SerializeField, ShowIf("autoInitialize", 1)] private RMSdf_Tex3DVolumeBox targetVolumeBox;
        [Header("Locator Settings")]
        [SerializeField, Required] private Transform rayOriginTransform;
        [SerializeField, Required] private Transform targetBrush;
        [SerializeField, Min(1f)] private float targetBrushSmoothFollow = 8f;
        [Header("Depth Sampler Settings")]
        public bool moduloWrap = false;
        public float rayLength = 3;
        [SerializeField, Range(0, 1)] private float pixelThreshold = 0.05f;
        [SerializeField, Range(8, 128)] private int depthIterations = 64;
        [SerializeField] private float debugDepthIterationsRadius = 0.5f;

        private RMVolumeDepthSampler volumeDepthSampler;
        private float lastDepth = 2;

        private void OnDrawGizmos()
        {
            if (rayOriginTransform == null)
                return;

            Gizmos.color = Color.green;
            Vector3 pA = rayOriginTransform.position;
            Vector3 pB = pA + rayOriginTransform.forward * rayLength;
            Gizmos.DrawLine(pA, pB);
            for (int i = 0; i < depthIterations; i++)
                Gizmos.DrawWireSphere(Vector3.Lerp(pA, pB, (float)(i + 1) / depthIterations), debugDepthIterationsRadius);
        }

        private void Start()
        {
            // Automatic initialization for target volume box

            if (autoInitialize)
                InitializeForExistingTex3DVolumeBox(targetVolumeBox, depthIterations, pixelThreshold);
        }

        public void InitializeForExistingVoxelPainter(RMVolumeVoxelPainter existingVoxelPainter)
        {
            // Manual/external initialization based on an existing volume voxel painter

            var targetVolumePainter = existingVoxelPainter;
            if (targetVolumePainter == null)
            {
                Debug.LogError("Target volume painter is null!");
                return;
            }
            if(!targetVolumePainter.IsInitializedWithTargetTex3DVolumeBox)
            {
                Debug.LogError("Target Volume Voxel Painter is not initialized!");
                return;
            }
            if (volumeDepthSampler != null && volumeDepthSampler.IsInitialized)
                volumeDepthSampler.Dispose();

            targetVolumeBox = targetVolumePainter.TargetTex3DVolumeBox;
            volumeDepthSampler = new RMVolumeDepthSampler(targetVolumePainter.TargetWorkingRT3D, new RMVolumeDepthSampler.RayTraceData(pixelThreshold, depthIterations));
        }

        public void InitializeForExistingTex3DVolumeBox(RMSdf_Tex3DVolumeBox targetVolumeBox, int depthIterations, float pixelThreshold01)
        {
            if (!targetVolumeBox)
            {
                Debug.LogError("Target volume box is null!");
                return;
            }

            if (targetVolumeBox.VolumeTexture == null)
            {
                Debug.LogError("Target volume box has no 3D texture!");
                return;
            }

            RenderTexture rt;
            if (targetVolumeBox.VolumeTexture is RenderTexture rtrt)
                rt = rtrt;
            else
                rt = RMTextureUtils.ConvertTexture3DToRenderTexture3D((Texture3D)targetVolumeBox.VolumeTexture);

            if (!TryGetCommonVolumeResolutionFromRT3D(rt, out var commonRes))
                return;

            this.targetVolumeBox = targetVolumeBox;
            if (volumeDepthSampler != null && volumeDepthSampler.IsInitialized)
                volumeDepthSampler.Dispose();

            this.depthIterations = depthIterations;
            pixelThreshold = pixelThreshold01;

            volumeDepthSampler = new RMVolumeDepthSampler(rt, new RMVolumeDepthSampler.RayTraceData(pixelThreshold01, depthIterations));
        }

        private void OnDestroy()
        {
            // It is required to call this to avoid leaks!
            volumeDepthSampler?.Dispose();
        }

        private void Update()
        {
            if (rayOriginTransform == null || targetBrush == null || !volumeDepthSampler.IsInitialized || targetVolumeBox == null)
                return;

            if (!volumeDepthSampler.SampleVolumeDepth(out Vector3 pos, rayOriginTransform.position, rayOriginTransform.forward, targetVolumeBox, rayLength, moduloWrap))
                pos = rayOriginTransform.position + rayOriginTransform.forward * lastDepth;
            else
                lastDepth = Vector3.Distance(rayOriginTransform.position, pos);
            targetBrush.position = Vector3.Lerp(targetBrush.position, pos, Time.deltaTime * targetBrushSmoothFollow);
        }

        /// <summary>
        /// Returns true whether the depth sampler hits a voxel. Outputs the hit position in world space
        /// </summary>
        public bool SampleVolumeDepthPoint(out Vector3 hitWorldSpacePosition, Vector3 rayOriginWorldSpace, Vector3 rayDirectionNormalized, float rayLengthWorldSpace, bool moduloWrap)
        {
            hitWorldSpacePosition = Vector3.zero;
            if (!volumeDepthSampler.IsInitialized || targetVolumeBox == null)
                return false;
            return volumeDepthSampler.SampleVolumeDepth(out hitWorldSpacePosition, rayOriginWorldSpace, rayDirectionNormalized, targetVolumeBox, rayLengthWorldSpace, moduloWrap);
        }
        
        /// <summary>
        /// Returns a voxel value (x), a voxel material value (y) and a voxel extra value (z)
        /// </summary>
        public Vector3 SampleVolumePixel(Vector3 worldSpacePosition, bool moduloWrap)
        {
            if (!volumeDepthSampler.IsInitialized || targetVolumeBox == null)
                return Vector2.zero;
            volumeDepthSampler.SampleVolumePixel(out Vector3 pixel, worldSpacePosition, targetVolumeBox, moduloWrap);
            return pixel;
        }
    }
}