using System;

using UnityEngine;

using Raymarcher.Objects.Volumes;
using Raymarcher.Utilities;
using Raymarcher.Attributes;

namespace Raymarcher.Toolkit
{
    using static RMVolumeUtils;
    using static RMTextureUtils;

    public sealed class RMVolumeFractal : MonoBehaviour, IDisposable
    {
        [Space]
        public bool autoInitialize = true;
        [SerializeField, RMAttributes.ShowIf("autoInitialize", 1)] private RMSdf_Tex3DVolumeBox targetTex3DVolumeBox;
        [Header("Voxel Settings")]
        public bool updateEveryFrame = false;
        [RMAttributes.ShowIf("updateEveryFrame", 1, setFieldToOppositeValueIfConditionNotMet: true)] public bool rebuildOverTime = false;
        [RMAttributes.ShowIf("rebuildOverTime", 1), Range(0.0002f, 0.03f)] public float rebuildOverTimeIntensity = 0.0005f;
        [RMAttributes.ShowIf("rebuildOverTime", 1), Range(0.1f, 16f)] public float rebuildOverTimeNoiseIntensity = 8f;
        [SerializeField] private CommonVolumeResolution defaultVolumeResolution = CommonVolumeResolution.x128;
        [Range(0f, 1f)] public float pointSmoothness = 0.5f;
        [Header("Fractal Settings")]
        [Range(1f, 0.0025f)] public float fractalScale = 0.5f;
        [Range(0.001f, 3)] public float fractalProgression = 1.5f;
        [Range(0, 5)] public float fractalSpread = 1.2f;
        public Vector3 fractalCenterOffset = Vector3.zero;

#if UNITY_EDITOR
        [Space, SerializeField, RMAttributes.Button("Generate Temporarly In Editor", "GenerateInEditor")]
        private bool tempButton;

        public void GenerateInEditor()
        {
            if (Application.isPlaying || targetTex3DVolumeBox == null)
                return;

            InitializeForTargetTex3DVolumeBox(targetTex3DVolumeBox, defaultVolumeResolution, false);
            DispatchWithCurrentSettings();
        }

        private void OnValidate()
        {
            if (UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isFocused == false)
                return;
            GenerateInEditor();
        }
#endif

        public bool IsInitialized { get; private set; }
        public RMSdf_Tex3DVolumeBox CurrentTargetTex3DVolumeBox => targetTex3DVolumeBox;
        public RenderTexture WorkingRT3D { get; private set; }
        public int CurrentVolumeResolution { get; private set; }

        private const string COMPUTE_SHADER_NAME = "RMTex3DVolumeFractalCompute";
        private const string COMPUTE_SHADER_KERNEL = "VolumeFractal";
        private const string COMPUTE_SHADER_TEXRES = "TexRes";
        private const string COMPUTE_SHADER_TEXINOUT = "Tex3DInputOutput";
        private const string COMPUTE_SHADER_FRACTSCALE = "FractalScale";
        private const string COMPUTE_SHADER_FRACTPROG = "FractalProgression";
        private const string COMPUTE_SHADER_FRACTSPREAD = "FractalSpread";
        private const string COMPUTE_SHADER_FRACTCENTER = "FractalCenter";
        private const string COMPUTE_SHADER_SMOOTH = "Smoothness";
        private const string COMPUTE_SHADER_REBUILD = "RebuildIntens";
        private const string COMPUTE_SHADER_REBUILD_NOISE = "RebuildNoiseIntens";
        private const string COMPUTE_SHADER_TIME = "Time";

        private ComputeShader targetCS;
        private int targetCSKernelID;
        private int threadGroups;
        private ComputeBuffer buffer;
        private bool firstFrame = false;

        private void Start()
        {
            if (autoInitialize)
                InitializeForTargetTex3DVolumeBox(CurrentTargetTex3DVolumeBox, defaultVolumeResolution, false);
        }

        private void OnDestroy()
        {
            Dispose();
        }

        public void InitializeForTargetTex3DVolumeBox(RMSdf_Tex3DVolumeBox targetTex3DVolumeBox, CommonVolumeResolution volumeResolution, bool passWorkingRTToVolumeBox = true)
        {
            if(targetTex3DVolumeBox == null)
            {
                RMDebug.Debug(this, "Target Tex3D Volume Box cannot be null!", true);
                return;
            }

            Dispose();

            if (WorkingRT3D != null)
                WorkingRT3D.Release();
            WorkingRT3D = CreateDynamic3DRenderTexture(GetCommonVolumeResolution(volumeResolution), targetTex3DVolumeBox.name + "_NewFractalVolume");

            this.targetTex3DVolumeBox = targetTex3DVolumeBox;

            InitializeForTargetRT3D(WorkingRT3D);

            if (passWorkingRTToVolumeBox && this.targetTex3DVolumeBox != null)
                this.targetTex3DVolumeBox.VolumeTexture = WorkingRT3D;
        }

        public void InitializeForTargetRT3D(RenderTexture targetRenderTexture3D)
        {
            if (targetRenderTexture3D == null)
            {
                RMDebug.Debug(this, "Target RT3D cannot be null!", true);
                return;
            }

            if (!TryGetCommonVolumeResolutionFromRT3D(targetRenderTexture3D, out var commonRes))
            {
                Dispose();
                return;
            }

            CurrentVolumeResolution = GetCommonVolumeResolution(commonRes);
            if(WorkingRT3D != targetRenderTexture3D)
            {
                if(WorkingRT3D != null)
                    WorkingRT3D.Release();
                WorkingRT3D = targetRenderTexture3D;
                firstFrame = false;
            }

            ComputeShader shaderResource = Resources.Load<ComputeShader>(COMPUTE_SHADER_NAME);
            if (shaderResource == null)
            {
                RMDebug.Debug(this, $"Couldn't find a compute shader for modifying a 3D render texture while initializing the volume fractal. " +
                    $"Requred compute shader in resources: {COMPUTE_SHADER_NAME}", true);
                Dispose();
                return;
            }

            targetCS = Instantiate(shaderResource);
            targetCS.name = COMPUTE_SHADER_NAME;

            targetCSKernelID = targetCS.FindKernel(COMPUTE_SHADER_KERNEL);

            targetCS.SetTexture(targetCSKernelID, COMPUTE_SHADER_TEXINOUT, WorkingRT3D);
            targetCS.SetInt(COMPUTE_SHADER_TEXRES, CurrentVolumeResolution);

            threadGroups = Mathf.CeilToInt(CurrentVolumeResolution / 8);

            if (targetTex3DVolumeBox != null && autoInitialize)
                targetTex3DVolumeBox.VolumeTexture = WorkingRT3D;
            else if(!Application.isPlaying && targetTex3DVolumeBox != null)
                targetTex3DVolumeBox.VolumeTexture = WorkingRT3D;

            IsInitialized = true;

            DispatchWithCurrentSettings();
        }

        public void Dispose()
        {
            if (!IsInitialized)
                return;
            
            if (targetCS != null)
            {
                if (Application.isPlaying)
                    Destroy(targetCS);
                else
                    DestroyImmediate(targetCS);
                targetCS = null;
            }

            if(buffer != null)
            {
                buffer.Dispose();
                buffer = null;
            }

            firstFrame = false;
            IsInitialized = false;
        }

        public void DispatchWithCurrentSettings()
        {
            if (!IsInitialized)
            {
                RMDebug.Debug(this, $"Couldn't dispatch volume fractal shader. Call '{nameof(InitializeForTargetTex3DVolumeBox)}' or '{nameof(InitializeForTargetRT3D)}' first!", true);
                return;
            }

            targetCS.SetFloat(COMPUTE_SHADER_SMOOTH, pointSmoothness);
            targetCS.SetFloat(COMPUTE_SHADER_FRACTSCALE, fractalScale);
            targetCS.SetFloat(COMPUTE_SHADER_FRACTPROG, fractalProgression);
            targetCS.SetFloat(COMPUTE_SHADER_FRACTSPREAD, fractalSpread);
            targetCS.SetVector(COMPUTE_SHADER_FRACTCENTER, fractalCenterOffset);
            targetCS.SetFloat(COMPUTE_SHADER_TIME, Time.time);

            if (!Application.isPlaying)
            {
                targetCS.SetFloat(COMPUTE_SHADER_REBUILD, 1f);
                targetCS.SetFloat(COMPUTE_SHADER_REBUILD_NOISE, 0f);
            }
            else
            {
                targetCS.SetFloat(COMPUTE_SHADER_REBUILD, rebuildOverTime && firstFrame ? rebuildOverTimeIntensity : 1f);
                targetCS.SetFloat(COMPUTE_SHADER_REBUILD_NOISE, rebuildOverTime && firstFrame ? rebuildOverTimeNoiseIntensity : 0f);
                firstFrame = true;
            }

            targetCS.Dispatch(targetCSKernelID, threadGroups, threadGroups, threadGroups);
        }

        private void Update()
        {
            if (updateEveryFrame && IsInitialized)
                DispatchWithCurrentSettings();
        }
    }
}