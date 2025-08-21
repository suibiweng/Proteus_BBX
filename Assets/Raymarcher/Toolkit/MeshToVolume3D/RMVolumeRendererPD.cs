using UnityEngine;

using Raymarcher.Utilities;

namespace Raymarcher.Toolkit
{
    using static RMVolumeUtils;
    using static RMTextureUtils;

    public sealed class RMVolumeRendererPD : MonoBehaviour
    {
        [Space]
        [SerializeField] private float volumeSize = 1;
        [SerializeField] private float nearClipOffset = 0;
        [SerializeField] private LayerMask renderingLayerMask = ~0;
        [Space]
        [SerializeField] private Camera topCameraRender;
        [SerializeField] private Camera rightCameraRender;
        [SerializeField] private Camera frontCameraRender;

        [SerializeField, HideInInspector] private bool useCommonVolumeResolution = true;

        public float VolumeSize { get => volumeSize; set { volumeSize = value; RefreshVolumeRenderer(); } }
        public float NearClipOffset { get => nearClipOffset; set { nearClipOffset = value; RefreshVolumeRenderer(); } }
        public LayerMask RenderingLayerMask { get => renderingLayerMask; set { renderingLayerMask = value; RefreshVolumeRenderer(); } }
        public int VolumeResolution => volumeResolution;
        public bool VolumeFilteringBilinear => volumeFilteringBilinear;
        public CommonVolumeResolution CurrentCommonVolumeResolution => commonVolumeResolution;
        public bool UseCommonVolumeResolution => useCommonVolumeResolution;

        public RenderTexture RTTop => topRT;
        public RenderTexture RTRight => rightRT;
        public RenderTexture RTFront => frontRT;    

        [SerializeField, HideInInspector] private RenderTexture topRT;
        [SerializeField, HideInInspector] private RenderTexture rightRT;
        [SerializeField, HideInInspector] private RenderTexture frontRT;

        [SerializeField, HideInInspector] private int volumeResolution = 64;
        [SerializeField, HideInInspector] private CommonVolumeResolution commonVolumeResolution = CommonVolumeResolution.x32;
        [SerializeField, HideInInspector] private bool volumeFilteringBilinear = true;

        private const string COMPUTE_NAME = "RMTex3DVolumeRendererPDSnapshotCompute";
        private const string COMPUTE_KERNEL_NAME = "VolumeRendererPDSnapshot";
        private const string COMPUTE_TEX3D = "Tex3DInput";
        private const string COMPUTE_TEXRES = "TexRes";
        private const string COMPUTE_TEX2D_TOP = "TexTopInput";
        private const string COMPUTE_TEX2D_FWD = "TexFwdInput";
        private const string COMPUTE_TEX2D_RIG = "TexRigInput";

        private const int THREAD_GROUPS = 8;

        private int csKernelID;
        private int csThreadGroupWorker;
        private ComputeShader targetCS;

#if UNITY_EDITOR
        [UnityEditor.MenuItem(Constants.RMConstants.RM_EDITOR_OBJECT_TOOLKIT_PATH + "Perspective Driven (PD) Volume Renderer")]
        private static void CreateObjectInEditor()
        {
            GameObject go = new GameObject(nameof(RMVolumeRendererPD));
            var vo = go.AddComponent<RMVolumeRendererPD>();
            vo.SetupPDVolumeRenderer();
            UnityEditor.Selection.activeObject = go;
        }

        private void OnValidate()
        {
            RefreshVolumeRenderer();
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(transform.position, Vector3.one * (volumeSize * 2f));
        }
#endif

        public void SetupPDVolumeRenderer()
        {
            if(topCameraRender != null)
                DestroyTarget(topCameraRender.gameObject);
            if (rightCameraRender != null)
                DestroyTarget(rightCameraRender.gameObject);
            if (frontCameraRender != null)
                DestroyTarget(frontCameraRender.gameObject);
           
            topCameraRender = rightCameraRender = frontCameraRender = null;

            if (RTTop)
                RTTop.Release();
            if(RTRight)
                RTRight.Release();
            if(RTFront)
                RTFront.Release();

            topRT = rightRT = frontRT = null;

            CreateRT(ref topRT, "RT_TOP");
            CreateRT(ref rightRT, "RT_RIGHT");
            CreateRT(ref frontRT, "RT_FRONT");

            RefreshCamera(ref topCameraRender, topRT, "VOLUME_CAM_TOP");
            RefreshCamera(ref rightCameraRender, rightRT, "VOLUME_CAM_RIGHT");
            RefreshCamera(ref frontCameraRender, frontRT, "VOLUME_CAM_FRONT");

            RefreshVolumeRenderer();

            void CreateRT(ref RenderTexture rt, string rtName)
            {
                rt = new RenderTexture(volumeResolution, volumeResolution, 0, UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm);
                rt.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.D16_UNorm;
                rt.name = rtName;
            }

            void DestroyTarget(GameObject gm)
            {
                if (Application.isPlaying)
                    Destroy(gm);
                else
                    DestroyImmediate(gm);
            }

            void RefreshCamera(ref Camera container, RenderTexture targetRT, string trgName)
            {
                container = new GameObject(trgName).AddComponent<Camera>();

                container.clearFlags = CameraClearFlags.SolidColor;
                container.backgroundColor = Color.black;
                container.orthographic = true;
                container.depth = 0;
                container.useOcclusionCulling = false;
                container.targetTexture = targetRT;

                container.transform.parent = transform;
            }
        }

        public void SetCustomVolumeResolution(int resolution)
        {
            useCommonVolumeResolution = false;
            volumeResolution = Mathf.Clamp(resolution, 10, 2048);
            RecreatePDTextures();
        }

        public void SetCommonVolumeResolution(CommonVolumeResolution commonVolumeRes)
        {
            useCommonVolumeResolution = true;
            commonVolumeResolution = commonVolumeRes;
            volumeResolution = GetCommonVolumeResolution(commonVolumeResolution);
            RecreatePDTextures();
        }

        private void RecreatePDTextures()
        {
            SetSize(RTTop);
            SetSize(RTRight);
            SetSize(RTFront);

            void SetSize(RenderTexture rt)
            {
                rt.Release();
                rt.width = rt.height = volumeResolution;
                rt.Create();
            }
        }

        public void SetVolumeFiltering(bool bilinear)
        {
            volumeFilteringBilinear = bilinear;

            SetSize(RTTop);
            SetSize(RTRight);
            SetSize(RTFront);

            void SetSize(RenderTexture rt)
            {
                rt.Release();
                rt.filterMode = bilinear ? FilterMode.Bilinear : FilterMode.Point;
                rt.Create();
            }
        }

        public void RefreshVolumeRenderer()
        {
            if (topCameraRender == null || rightCameraRender == null || frontCameraRender == null)
                return;

            transform.rotation = Quaternion.identity;
            float doubleVolume = volumeSize * 2f;

            Transform tempTrans = topCameraRender.transform;
            Vector3 tempPos = Vector3.zero;
            tempPos.y = volumeSize;
            tempTrans.localPosition = tempPos;
            tempTrans.localRotation = Quaternion.Euler(90, 0, 0);
            topCameraRender.farClipPlane = doubleVolume;
            topCameraRender.orthographicSize = volumeSize;
            topCameraRender.nearClipPlane = -volumeSize + nearClipOffset;

            tempTrans = frontCameraRender.transform;
            tempPos = Vector3.zero;
            tempPos.z = -volumeSize;
            tempTrans.localPosition = tempPos;
            tempTrans.localRotation = Quaternion.identity;
            frontCameraRender.farClipPlane = doubleVolume;
            frontCameraRender.orthographicSize = volumeSize;
            frontCameraRender.nearClipPlane = -volumeSize + nearClipOffset;

            tempTrans = rightCameraRender.transform;
            tempPos = Vector3.zero;
            tempPos.x = volumeSize;
            tempTrans.localPosition = tempPos;
            tempTrans.localRotation = Quaternion.Euler(0, -90, 0);
            rightCameraRender.farClipPlane = doubleVolume;
            rightCameraRender.orthographicSize = volumeSize;
            rightCameraRender.nearClipPlane = -volumeSize + nearClipOffset;

            topCameraRender.cullingMask = frontCameraRender.cullingMask = rightCameraRender.cullingMask = renderingLayerMask;
        }

        public RenderTexture CreatePDVolumeSnapshot(RenderTexture optionalExistingRT3DToMergeWith = null)
        {
            RenderTexture rt = null;
            if(optionalExistingRT3DToMergeWith == null)
                rt = CreateDynamic3DRenderTexture(volumeResolution, gameObject.name + "_Volume3D");
            else
            {
                if(!CompareRT3DDimensions(optionalExistingRT3DToMergeWith, volumeResolution))
                {
#if UNITY_EDITOR
                    UnityEditor.EditorUtility.DisplayDialog("Error", $"Couldn't create a PD volume snapshot and use the existing RT3D, because the given RT3D (x{optionalExistingRT3DToMergeWith.width}) doesn't match the current PD volume resolution (x{volumeResolution})", "OK");
#endif
                    RMDebug.Debug(this, $"Couldn't create a PD volume snapshot and use the existing RT3D, because the given RT3D (x{optionalExistingRT3DToMergeWith.width}) doesn't match the current PD volume resolution (x{volumeResolution})", true);
                    return null;
                }
                rt = optionalExistingRT3DToMergeWith;
            }

            ComputeShader shaderResource = Resources.Load<ComputeShader>(COMPUTE_NAME);
            if (shaderResource == null)
            {
                RMDebug.Debug(this, "Couldn't find a compute shader for modifying a 3D render texture while creating a PD Volume Renderer snapshot", true);
                return null;
            }

            targetCS = shaderResource;

            csKernelID = targetCS.FindKernel(COMPUTE_KERNEL_NAME);
            csThreadGroupWorker = volumeResolution / THREAD_GROUPS;

            targetCS.SetTexture(csKernelID, COMPUTE_TEX3D, rt);
            targetCS.SetInt(COMPUTE_TEXRES, volumeResolution);

            targetCS.SetTexture(csKernelID, COMPUTE_TEX2D_TOP, topRT);
            targetCS.SetTexture(csKernelID, COMPUTE_TEX2D_FWD, frontRT);
            targetCS.SetTexture(csKernelID, COMPUTE_TEX2D_RIG, rightRT);

            targetCS.Dispatch(csKernelID, csThreadGroupWorker, csThreadGroupWorker, csThreadGroupWorker);

            return rt;
        }
    }
}