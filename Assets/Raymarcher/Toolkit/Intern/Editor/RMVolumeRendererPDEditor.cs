using UnityEditor;
using UnityEngine;

using Raymarcher.Toolkit;
using Raymarcher.Utilities;

namespace Raymarcher.UEditor
{
    [CanEditMultipleObjects]
    [CustomEditor(typeof(RMVolumeRendererPD))]
    public sealed class RMVolumeRendererPDEditor : RMEditorUtilities
    {
        private RMVolumeRendererPD volumeRenderer;

        private int volumeResolution;
        private bool volumeFilteringBilinear;
        private bool useCommonVolRes;
        private RMVolumeUtils.CommonVolumeResolution commonVolRes;
        private Texture3D snapshotMerge;

        private void OnEnable()
        {
            volumeRenderer = (RMVolumeRendererPD)target;
            volumeResolution = volumeRenderer.VolumeResolution;
            volumeFilteringBilinear = volumeRenderer.VolumeFilteringBilinear;
            commonVolRes = volumeRenderer.CurrentCommonVolumeResolution;
            useCommonVolRes = volumeRenderer.UseCommonVolumeResolution;
        }

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();

            RMs();
            RMbv();
            RMproperty("useCommonVolumeResolution", "Use Common Volume Resolution", "If enabled, you will be able to modify this volume texture at runtime with Raymarcher's toolkit");

            if (!volumeRenderer.UseCommonVolumeResolution)
            {
                volumeResolution = EditorGUILayout.IntSlider("Volume Resolution", volumeResolution, 10, 2048);
                if (RMb("Change Resolution") || useCommonVolRes != volumeRenderer.UseCommonVolumeResolution)
                {
                    if (volumeResolution > 1024 && EditorUtility.DisplayDialog("Warning", "The volume resolution you have set is over the recommended limit (1k). Would you like to set this volume resolution?", "Yes", "No") == false)
                    {
                        volumeResolution = volumeRenderer.VolumeResolution;
                        return;
                    }
                    volumeRenderer.SetCustomVolumeResolution(volumeResolution);
                }
            }
            else
            {
                RMproperty("commonVolumeResolution", "Common Volume Resolution");
                if (volumeRenderer.CurrentCommonVolumeResolution != commonVolRes || useCommonVolRes != volumeRenderer.UseCommonVolumeResolution)
                {
                    commonVolRes = volumeRenderer.CurrentCommonVolumeResolution;
                    volumeRenderer.SetCommonVolumeResolution(commonVolRes);
                }

                if (RMb("Create New Volume Snapshot", tooltip:"Create a volume snapshot and save the volume to the assets as new Texture3D"))
                    RMTextureUtils.SaveRenderTexture3DToEditorAssets(volumeRenderer.CreatePDVolumeSnapshot());
                snapshotMerge = (Texture3D)EditorGUILayout.ObjectField("Existing Volume Texture", snapshotMerge, typeof(Texture3D), false);

                GUI.enabled = snapshotMerge;
                if (RMb("Merge Snapshot To Existing Volume", tooltip: "Create a volume snapshot to an existing Tex3D Volume and save the volume to the assets as new Texture3D"))
                    RMTextureUtils.SaveRenderTexture3DToEditorAssets(volumeRenderer.CreatePDVolumeSnapshot(RMTextureUtils.ConvertTexture3DToRenderTexture3D(snapshotMerge)));
                GUI.enabled = true;

                RMs();
            }
            useCommonVolRes = volumeRenderer.UseCommonVolumeResolution;

            RMs(5);
            if (RMb("Change Filtering To " + (volumeFilteringBilinear ? "Point" : "Bilinear")))
            {
                volumeFilteringBilinear = !volumeFilteringBilinear;
                volumeRenderer.SetVolumeFiltering(volumeFilteringBilinear);
            }
            if (RMb("Setup New Volume Renderer") && EditorUtility.DisplayDialog("Double Check", "Are you sure to setup a new PD volume renderer?", "Yes", "No"))
            {
                volumeRenderer.SetupPDVolumeRenderer();
            }
            RMbve();

            RMl("Top, Front & Right View", true);
            RMbh();
            if (volumeRenderer.RTTop != null)
                RMimage(volumeRenderer.RTTop, 128, 128);
            if (volumeRenderer.RTFront != null)
                RMimage(volumeRenderer.RTFront, 128, 128);
            if (volumeRenderer.RTRight != null)
                RMimage(volumeRenderer.RTRight, 128, 128);
            RMbhe();

            serializedObject.ApplyModifiedProperties();
        }
    }
}