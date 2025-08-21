using UnityEngine;

using Raymarcher.Objects.Volumes;

namespace Raymarcher.Utilities
{
    public static class RMVolumeUtils
    {
        public enum CommonVolumeResolution { x8, x16, x32, x64, x128, x256, x512 };

        private static readonly int[] VOLUME_RESOLUTIONS = new int[7] { 8, 16, 32, 64, 128, 256, 512 };

        public static CommonVolumeResolution[] GetAllCommonVolumeResolutions => (CommonVolumeResolution[])System.Enum.GetValues(typeof(CommonVolumeResolution));

        public static int GetCommonVolumeResolution(CommonVolumeResolution commonVolumeResolution)
            => VOLUME_RESOLUTIONS[(int)commonVolumeResolution];

        public static bool TryGetCommonVolumeResolutionFromRT3D(RenderTexture entryRT3D, out CommonVolumeResolution outCommonVolumeResolution)
        {
            outCommonVolumeResolution = CommonVolumeResolution.x8;

            if (entryRT3D.dimension != UnityEngine.Rendering.TextureDimension.Tex3D)
            {
                RMDebug.Debug(typeof(RMVolumeUtils), $"Input RT3D ({entryRT3D.name}-{entryRT3D.dimension}) is not a type of Tex3D!", true);
                return false;
            }

            string strValue = "x" + entryRT3D.width.ToString();
            if (!System.Enum.IsDefined(typeof(CommonVolumeResolution), strValue))
            {
                RMDebug.Debug(typeof(RMVolumeUtils), $"Dimensions of the input RT3D ({entryRT3D.name} {entryRT3D.width}x{entryRT3D.height}x{entryRT3D.volumeDepth}) couldn't be found in the common volume resolutions! " +
                    $"In order to process certain features, the dimensions must be uniform and common in the Raymarcher", true);
                return false;
            }
            return System.Enum.TryParse(strValue, out outCommonVolumeResolution);
        }

        public static bool TryGetCommonVolumeResolutionFromTex3D(Texture3D entryTex3D, out CommonVolumeResolution outCommonVolumeResolution)
        {
            outCommonVolumeResolution = CommonVolumeResolution.x8;
            string strValue = "x" + entryTex3D.width.ToString();
            if (!System.Enum.IsDefined(typeof(CommonVolumeResolution), strValue))
            {
                RMDebug.Debug(typeof(RMVolumeUtils), $"Dimensions of the input Tex3D ({entryTex3D.name} {entryTex3D.width}x{entryTex3D.height}x{entryTex3D.depth}) couldn't be found in the common volume resolutions! " +
                    $"In order to process certain features, the dimensions must be uniform and common in the Raymarcher", true);
                return false;
            }
            return System.Enum.TryParse(strValue, out outCommonVolumeResolution);
        }

        public static float ConvertWorldToVolumeSpace(float worldSpaceValueEntry, int volumeResolution, float volumeSize)
            => Mathf.Lerp(0f, volumeResolution, worldSpaceValueEntry / 2f / (volumeSize * 2));

        public static float ConvertVolumeToWorldSpace(float volumeSpaceValueEntry, int volumeResolution, float volumeSize)
            => volumeSpaceValueEntry / volumeResolution * 2f * volumeSize * 2;

        public static Vector3 ConvertWorldToVolumeSpace(Vector3 worldSpacePosition, RMSdf_VolumeBoxBase targetVolumeBox, int volumeResolution, bool unclampedCoords = false)
        {
            Transform trans = targetVolumeBox.transform;
            return ConvertWorldToVolumeSpace(worldSpacePosition, volumeResolution, trans.position, trans.rotation, trans.localScale, targetVolumeBox.volumeSize, unclampedCoords);
        }

        public static Vector3 ConvertWorldToVolumeSpace(Vector3 worldSpacePosition, int volumeResolution, Vector3 volumeWorldPosition, Quaternion volumeWorldRotation, Vector3 volumeLocalScale, float volumeSize, bool unclampedCoords = false)
        {
            Vector3 volumeLocalPos = Quaternion.Inverse(volumeWorldRotation) * (worldSpacePosition - volumeWorldPosition);
            Vector3 volumeScale = volumeLocalScale * volumeSize;
            Vector3 volumeScaleShifted = volumeScale + volumeScale;
            Vector3 volumeLocalPosShifted = volumeLocalPos + volumeScale;

            Vector3 uvCoords = Vector3.zero;
            if (unclampedCoords)
            {
                uvCoords.x = Mathf.LerpUnclamped(0f, volumeResolution, volumeLocalPosShifted.x / volumeScaleShifted.x);
                uvCoords.y = Mathf.LerpUnclamped(0f, volumeResolution, volumeLocalPosShifted.y / volumeScaleShifted.y);
                uvCoords.z = Mathf.LerpUnclamped(0f, volumeResolution, volumeLocalPosShifted.z / volumeScaleShifted.z);
            }
            else
            {
                uvCoords.x = Mathf.Lerp(0f, volumeResolution, volumeLocalPosShifted.x / volumeScaleShifted.x);
                uvCoords.y = Mathf.Lerp(0f, volumeResolution, volumeLocalPosShifted.y / volumeScaleShifted.y);
                uvCoords.z = Mathf.Lerp(0f, volumeResolution, volumeLocalPosShifted.z / volumeScaleShifted.z);
            }

            return uvCoords;
        }

        public static Vector3 ConvertVolumeToWorldSpace(Vector3 volumeSpaceCoords, int volumeResolution, Vector3 volumeWorldPosition, Quaternion volumeWorldRotation, Vector3 volumeLocalScale, float volumeSize)
        {
            Vector3 volumeScale = volumeLocalScale * volumeSize;

            Vector3 volumeLocalPos = Vector3.zero;
            volumeLocalPos.x = Mathf.Lerp(-volumeScale.x, volumeScale.x, volumeSpaceCoords.x / volumeResolution);
            volumeLocalPos.y = Mathf.Lerp(-volumeScale.y, volumeScale.y, volumeSpaceCoords.y / volumeResolution);
            volumeLocalPos.z = Mathf.Lerp(-volumeScale.z, volumeScale.z, volumeSpaceCoords.z / volumeResolution);

            return volumeWorldRotation * volumeLocalPos + volumeWorldPosition;
        }

        public static Vector3 ConvertWorldToVolumeSpaceModuloWrap(Vector3 worldSpacePosition, RMSdf_VolumeBoxBase targetVolumeBox, int volumeResolution, bool mirrored = true)
        {
            Vector3 wrappedPos = Vector3.zero;
            Vector3 volumePosUnclamped = ConvertWorldToVolumeSpace(worldSpacePosition, targetVolumeBox, volumeResolution, true);
            float volres = volumeResolution;

            bool evenX = (volumePosUnclamped.x > volumeResolution || volumePosUnclamped.x < 0)
                && Mathf.Floor(Mathf.Abs(volumePosUnclamped.x) / volumeResolution) % 2 != 0;
            bool evenY = (volumePosUnclamped.y > volumeResolution || volumePosUnclamped.y < 0)
                && Mathf.Floor(Mathf.Abs(volumePosUnclamped.y) / volumeResolution) % 2 != 0;
            bool evenZ = (volumePosUnclamped.z > volumeResolution || volumePosUnclamped.z < 0)
                && Mathf.Floor(Mathf.Abs(volumePosUnclamped.z) / volumeResolution) % 2 != 0;

            wrappedPos.x = Mathf.Abs((Mathf.Abs(volumePosUnclamped.x) % volres) - (evenX && mirrored ? volres : 0));
            wrappedPos.y = Mathf.Abs((Mathf.Abs(volumePosUnclamped.y) % volres) - (evenY && mirrored ? volres : 0));
            wrappedPos.z = Mathf.Abs((Mathf.Abs(volumePosUnclamped.z) % volres) - (evenZ && mirrored ? volres : 0));

            return wrappedPos;
        }
    }
}