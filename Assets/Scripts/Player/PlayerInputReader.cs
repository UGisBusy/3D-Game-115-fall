using UnityEngine;
using UnityEngine.InputSystem;

namespace PlayerSystem
{
    /// <summary>
    /// Reads raw input and converts it to camera-relative world directions. No game rules here.
    /// </summary>
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField]
        private Transform cameraTransform;

        [Header("Actions")]
        [SerializeField]
        private InputActionReference moveAction; // Vector2 (WASD)

        [SerializeField]
        private InputActionReference jumpAction; // Button (Space)

        [SerializeField]
        private InputActionReference dashAction; // Button (Right Click)

        [SerializeField]
        private InputActionReference attackAction; // Button (Left Click)

        /// Raw WASD vector
        public Vector2 MoveRaw => moveAction.action.ReadValue<Vector2>();

        /// WASD converted to a flat world direction relative to the camera (length 0..1).
        public Vector3 MoveDirection
        {
            get
            {
                Vector2 raw = MoveRaw;
                Vector3 dir = CameraForwardFlat * raw.y + CameraRightFlat * raw.x;
                return Vector3.ClampMagnitude(dir, 1f);
            }
        }

        public Vector3 CameraForward => cameraTransform.forward; // includes pitch
        public Vector3 CameraForwardFlat => Flatten(cameraTransform.forward);
        public Vector3 CameraRightFlat => Flatten(cameraTransform.right);

        public bool JumpPressed => jumpAction.action.WasPressedThisFrame();
        public bool DashPressed => dashAction.action.WasPressedThisFrame();
        public bool AttackHeld => attackAction.action.IsPressed();
        public bool AttackReleased => attackAction.action.WasReleasedThisFrame();

        private void OnEnable()
        {
            GameSettings.LoadBindings(moveAction.asset); // the keys rebound in Settings
            moveAction.action.Enable();
            jumpAction.action.Enable();
            dashAction.action.Enable();
            attackAction.action.Enable();
            CursorControl.SetLocked(true);
        }

        private void OnDisable()
        {
            moveAction.action.Disable();
            jumpAction.action.Disable();
            dashAction.action.Disable();
            attackAction.action.Disable();
            CursorControl.SetLocked(false); // e.g. level unloaded, back to the menu
        }

        // The Unity Editor frees the cursor on every ESC press, also the one that closes Pause or Settings,
        // after the game locked it again. So while the Player can play, lock it back.
        private void Update()
        {
            if (moveAction.action.enabled && Cursor.lockState != CursorLockMode.Locked)
                CursorControl.SetLocked(true);
        }

        // Turns the whole Player action map (move, jump, dash, attack, camera) on or off, e.g. while paused.
        // The cursor follows: locked while the Player can play, shown while input is off.
        public void SetEnabled(bool enabled)
        {
            InputActionMap map = moveAction.action.actionMap;
            if (enabled)
                map.Enable();
            else
                map.Disable();
            CursorControl.SetLocked(enabled);
        }

        private static Vector3 Flatten(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
        }
    }
}
