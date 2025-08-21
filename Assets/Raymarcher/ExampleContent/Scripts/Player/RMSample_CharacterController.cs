using UnityEngine;

namespace Raymarcher.ExampleContent
{
    public sealed class RMSample_CharacterController : MonoBehaviour
    {
        [SerializeField] private CharacterController characterController;
        [SerializeField] private float moveSpeed = 2f;
        [SerializeField] private float gravity = 20f;
        [SerializeField] private float jump = 0.5f;

        private Vector3 velocity;

        private const string AXIS_VERTICAL = "Vertical";
        private const string AXIS_HORIZONTAL = "Horizontal";

#if UNITY_EDITOR
        private void Reset()
        {
            characterController = GetComponent<CharacterController>();
            if (!characterController)
                characterController = gameObject.AddComponent<CharacterController>();
        }
#endif

        private void Update()
        {
            if (!characterController)
                return;

            bool groundedPlayer = characterController.isGrounded;
            if (groundedPlayer && velocity.y < 0)
                velocity.y = 0f;

            Vector3 pos = new Vector3(Input.GetAxis(AXIS_HORIZONTAL), 0, Input.GetAxis(AXIS_VERTICAL));
            pos = transform.TransformDirection(pos);
            characterController.Move(Time.deltaTime * moveSpeed * pos);

            if (Input.GetKeyDown(KeyCode.Space) && groundedPlayer)
                velocity.y += Mathf.Sqrt(jump * -3.0f * (-gravity));

            velocity.y += -gravity * Time.deltaTime;
            characterController.Move(velocity * Time.deltaTime);
        }
    }
}