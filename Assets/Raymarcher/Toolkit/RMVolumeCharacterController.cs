using UnityEngine;

using Raymarcher.Attributes;
using Raymarcher.Objects.Volumes;
using Raymarcher.Utilities;

namespace Raymarcher.Toolkit
{
    using static RMVolumeUtils;
    using static RMTextureUtils;
    using static RMAttributes;

    public sealed class RMVolumeCharacterController : MonoBehaviour
    {
        [Header("Initialization")]
        [SerializeField, Tooltip("If enabled, the volume character controller will be automatically initialized in 'OnAwake' for target Tex3DVolumeBox")]
        private bool autoInitForTargetVolumeBox = false;
        [SerializeField, ShowIf("autoInitForTargetVolumeBox", 1)] private RMSdf_Tex3DVolumeBox targetTex3DVolumeBox;
        [Tooltip("If enabled, the position of the volume character controller will repeat only within the target volume box even if the controller is outside of the bounds")]
        public bool moduloWrapWithinVolumeBox = false;
        [Header("Player Definition")]
        [Range(0.1f, 32f)] public float playerHeight = 1f;
        [Range(0.1f, 16f)] public float playerRadius = 0.5f;
        [Header("Player Collision")]
        [SerializeField, Range(6, MAX_RESOLUTION)] private int radialColliderResolution = 8;
        [SerializeField, Range(2, 64)] private int heightDepthIterations = 8;
        [SerializeField, Range(2, 16)] private int radialDepthIterations = 2;
        [SerializeField, Range(0f, 1f)] private float groundPixelThreshold = 0.2f;
        [SerializeField, Range(0f, 1f)] private float obstaclePixelThreshold = 0.2f;
        [Header("Player Physical Params")]
        [Range(0.1f, 32f)] public float movementSpeed = 2f;
        [Range(0.01f, 2f)] public float gravityForce = 0.5f;
        [Range(-0.1f, -2f)] public float maxFallingSpeed = -0.3f;
        [Range(0.01f, 32f)] public float jumpForce = 0.25f;
        [Range(4f, 32f)] public float heightSmoothing = 8f;
        public bool useAcceleration = false;
        [ShowIf("useAcceleration", 1), Range(0.1f, 32f)] public float accelerationSpeed = 6f;

        public bool IsInitialized { get; private set; }
        public bool IsHeadTipCollidingWithVoxel { get; private set; }
        public bool IsGrounded { get; private set; }
        public bool IsCollidingWithVoxel { get; private set; }
        public Vector3 CurrentAccelerationVelocity { get; private set; }
        public float CurrentMoveVelocity { get; private set; }
        public float CurrentHeightVelocity => playerHeightVelocity.y;
        public RMSdf_Tex3DVolumeBox TargetTex3DVolumeBox { get; private set; }

        private RMVolumeDepthSampler depthSamplerHeight;
        private RMVolumeDepthSampler depthSamplerRadialCollision;
        private Vector3 playerHeightVelocity;
        private Vector3 lastPos;

        private float PlayerHeightHalf => playerHeight / 2f;
        private float PlayerHeightThird => playerHeight / 3f;

        private const int MAX_RESOLUTION = 32;

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            Gizmos.color = Color.green;

            const int capResolution = 8;
            const float capAngleIncrement = 90f / capResolution;

            Vector3 pos = transform.position;
            for (int i = 0; i < radialColliderResolution; i++)
            {
                Vector3 circlePoint = pos + (transform.position - GetPointOnCircle(i, radialColliderResolution)).normalized * playerRadius;
                Vector3 top = Vector3.up * PlayerHeightHalf;
                Vector3 bot = Vector3.down * PlayerHeightHalf;
                Gizmos.DrawLine(circlePoint + bot, circlePoint + top);

                float a = i * CalculateAngle(radialColliderResolution);
                for (int x = 0; x < capResolution; x++)
                {
                    Gizmos.DrawLine(pos + top + CapPoint(x, a + 90), pos + top + CapPoint(x + 1, a + 90));
                    Gizmos.DrawLine(pos + bot - CapPoint(x, a - 90), pos + bot - CapPoint(x + 1, a - 90));
                }
            }

            Vector3 CapPoint(int x, float a)
            {
                float rad = Mathf.Deg2Rad * (x * capAngleIncrement);

                Vector3 point = Vector3.zero;
                point.y = playerRadius * Mathf.Cos(rad);
                point.z = playerRadius * Mathf.Sin(rad);
                float cosTh = Mathf.Cos(Mathf.Deg2Rad * a);
                float sinTh = Mathf.Sin(Mathf.Deg2Rad * a);

                Vector2 mat2 = new Vector2(
                    cosTh * point.x - sinTh * point.z,
                    sinTh * point.x + cosTh * point.z);

                return new Vector3(mat2.x, point.y, mat2.y);
            }
        }

        [UnityEditor.MenuItem(Constants.RMConstants.RM_EDITOR_OBJECT_TOOLKIT_PATH + "Volume Character Controller")]
        private static void CreateObjectInEditor()
        {
            GameObject go = new GameObject(nameof(RMVolumeCharacterController));
            go.AddComponent<RMVolumeCharacterController>();
            UnityEditor.Selection.activeObject = go;
        }
#endif

        private void Awake()
        {
            if (autoInitForTargetVolumeBox && targetTex3DVolumeBox != null)
                InitializeCharacter(targetTex3DVolumeBox);
        }

        public void InitializeCharacter(RMSdf_Tex3DVolumeBox targetTex3DVolumeBox, Texture3D targetTex3D)
        {
            if (targetTex3DVolumeBox == null || targetTex3D == null)
                return;

            if (!TryGetCommonVolumeResolutionFromTex3D(targetTex3D, out _))
                return;

            RenderTexture rt = ConvertTexture3DToRenderTexture3D(targetTex3D);
            if (rt == null)
                return;

            targetTex3DVolumeBox.VolumeTexture = rt;

            IsInitialized = true;

            UpdateCharacter(targetTex3DVolumeBox);
        }

        public void InitializeCharacter(RMSdf_Tex3DVolumeBox targetTex3DVolumeBox)
        {
            if (targetTex3DVolumeBox == null)
                return;

            if (IsInitialized)
            {
                RMDebug.Debug(this, $"Volume Character Controller '{name}' is already initialized. Call '{nameof(UpdateCharacter)}' to update the character with new target volume box", true);
                return;
            }

            if(targetTex3DVolumeBox.VolumeTexture == null)
            {
                RMDebug.Debug(this, $"Volume Character Controller '{name}' couldn't be initialized with '{targetTex3DVolumeBox.name}'. The target volume box doesn't have any 3D texture");
                return;
            }

            if(targetTex3DVolumeBox.VolumeTexture is RenderTexture rt3D)
            {
                if(!TryGetCommonVolumeResolutionFromRT3D(rt3D, out _))
                    return;

                IsInitialized = true;
                UpdateCharacter(targetTex3DVolumeBox);
            }
            else if(targetTex3DVolumeBox.VolumeTexture is Texture3D tex3D)
            {
                InitializeCharacter(targetTex3DVolumeBox, tex3D);
            }
            else
            {
                RMDebug.Debug(this, $"Volume Character Controller '{name}' couldn't be initialized with '{targetTex3DVolumeBox.name}'. The target volume box volume texture is not a Render Texture 3D nor Texture 3D", true);
                return;
            }
        }

        public void UpdateCharacter(RMSdf_Tex3DVolumeBox targetTex3DVolumeBox)
        {
            if (!IsInitialized)
            {
                RMDebug.Debug(this, $"Volume Character Controller '{name}' is not initialized. Call '{nameof(InitializeCharacter)}' first", false);
                return;
            }

            if (targetTex3DVolumeBox.VolumeTexture == null)
                return;

            if (targetTex3DVolumeBox.VolumeTexture is RenderTexture rt)
            {
                if (!TryGetCommonVolumeResolutionFromRT3D(rt, out _))
                    return;
            }
            else
            {
                RMDebug.Debug(this, $"Volume Character Controller '{name}' could not be updated with target Tex3D Volume Box. The volume's texture is not a 3D Render Texture!", true);
                return;
            }

            if (depthSamplerHeight != null)
                depthSamplerHeight.Update(rt, new RMVolumeDepthSampler.RayTraceData(groundPixelThreshold, heightDepthIterations));
            else
                depthSamplerHeight = new RMVolumeDepthSampler(rt, new RMVolumeDepthSampler.RayTraceData(groundPixelThreshold, heightDepthIterations));

            if(depthSamplerRadialCollision != null)
                depthSamplerRadialCollision.Update(rt, new RMVolumeDepthSampler.RayTraceData(obstaclePixelThreshold, radialDepthIterations));
            else
                depthSamplerRadialCollision = new RMVolumeDepthSampler(rt, new RMVolumeDepthSampler.RayTraceData(obstaclePixelThreshold, radialDepthIterations));

            TargetTex3DVolumeBox = targetTex3DVolumeBox;
        }

        public void MoveCharacter(Vector3 rawMoveInputDirection)
        {
            if (!IsInitialized)
            {
                RMDebug.Debug(this, $"Volume Character Controller '{name}' is not initialized. Call '{nameof(InitializeCharacter)}' first");
                return;
            }

            if(!useAcceleration)
                rawMoveInputDirection *= Time.deltaTime * movementSpeed;
            else
            {
                CurrentAccelerationVelocity = Vector3.Lerp(CurrentAccelerationVelocity, 
                    rawMoveInputDirection * (movementSpeed * Time.deltaTime), Time.deltaTime * accelerationSpeed);
                rawMoveInputDirection = CurrentAccelerationVelocity;
            }

            HandleHeight();
            HandleRadialCollision(ref rawMoveInputDirection);

            lastPos = transform.position;
            transform.position += rawMoveInputDirection + playerHeightVelocity;
        }

        public void JumpCharacter()
        {
            if (!IsInitialized)
            {
                RMDebug.Debug(this, $"Volume Character Controller '{name}' is not initialized. Call '{nameof(InitializeCharacter)}' first");
                return;
            }

            if (IsGrounded)
                playerHeightVelocity.y += Mathf.Sqrt(jumpForce / 10f * gravityForce);
        }

        public Vector3[] SampleRadialCollision(int iterations, float addRayLengthWorldspace = 0)
        {
            if (!IsInitialized)
            {
                RMDebug.Debug(this, $"Volume Character Controller '{name}' is not initialized. Call '{nameof(InitializeCharacter)}' first");
                return null;
            }

            iterations = Mathf.Max(iterations, 3);

            Vector3[] radialResults = new Vector3[iterations];
            for (int i = 0; i < iterations; i++)
            {
                Vector3 dir = (transform.position - GetPointOnCircle(i, iterations)).normalized;
                if (depthSamplerRadialCollision.SampleVolumeDepth(out Vector3 _, transform.position + (Vector3.up * PlayerHeightThird), dir, TargetTex3DVolumeBox, playerRadius + addRayLengthWorldspace, moduloWrapWithinVolumeBox))
                    radialResults[i] = dir;
            }

            return null;
        }

        private void LateUpdate()
        {
            CurrentMoveVelocity = (transform.position - lastPos).magnitude;
        }

        private Vector3 GetPointOnCircle(int index, int resolution)
        {
            float radians = Mathf.Deg2Rad * (index * CalculateAngle(resolution));
            Vector3 point = transform.position;
            point.x += playerRadius * Mathf.Cos(radians);
            point.z += playerRadius * Mathf.Sin(radians);
            return point;
        }

        private float CalculateAngle(int resolution)
            => 360f / resolution;

        private void HandleRadialCollision(ref Vector3 moveDir)
        {
            Vector3 accumVec = Vector3.zero;
            for (int i = 0; i < radialColliderResolution; i++)
            {
                Vector3 dir = (transform.position - GetPointOnCircle(i, radialColliderResolution)).normalized;
                if (depthSamplerRadialCollision.SampleVolumeDepth(out Vector3 _, transform.position + (Vector3.up * PlayerHeightThird), dir, TargetTex3DVolumeBox, playerRadius, moduloWrapWithinVolumeBox))
                    accumVec += movementSpeed * Time.deltaTime * (-dir);
            }

            IsCollidingWithVoxel = accumVec.sqrMagnitude != 0;

            if (IsCollidingWithVoxel)
                moveDir = Vector3.Lerp(moveDir, accumVec, Time.deltaTime * (MAX_RESOLUTION - radialColliderResolution));
        }

        private void HandleHeight()
        {
            playerHeightVelocity.y = Mathf.Clamp(playerHeightVelocity.y, maxFallingSpeed, 5);

            if (depthSamplerHeight.SampleVolumeDepth(out Vector3 _, transform.position + (Vector3.up * PlayerHeightHalf), Vector3.up, TargetTex3DVolumeBox, 0.1f, moduloWrapWithinVolumeBox))
            {
                IsHeadTipCollidingWithVoxel = true;
                playerHeightVelocity.y = 0;
            }
            else
                IsHeadTipCollidingWithVoxel = false;

            bool hit = depthSamplerHeight.SampleVolumeDepth(out Vector3 surfaceHit, transform.position, Vector3.down, TargetTex3DVolumeBox, playerHeight, moduloWrapWithinVolumeBox);

            if (hit)
            {
                Vector3 p = transform.position;
                p.y = Mathf.Lerp(p.y, surfaceHit.y + PlayerHeightHalf, Time.deltaTime * heightSmoothing);
                transform.position = p;
                if (IsGrounded != hit)
                    playerHeightVelocity.y = 0;
            }
            else
                playerHeightVelocity.y += -gravityForce * Time.deltaTime;

            IsGrounded = hit;
        }

        private void OnDestroy()
        {
            depthSamplerHeight?.Dispose();
            depthSamplerHeight = null;
            depthSamplerRadialCollision?.Dispose();
            depthSamplerRadialCollision = null;
            TargetTex3DVolumeBox = null;
        }
    }
}