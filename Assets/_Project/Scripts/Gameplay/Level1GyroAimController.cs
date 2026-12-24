using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Dustland.Gameplay
{
    /// <summary>
    /// 180-degree panoramic gyroscope + touch-drag + desktop mouse aiming controller for Level 1,
    /// inspired by AR_gun's Duck Hunt 180° solo mode.
    /// Holds the phone horizontally in landscape and clamps yaw strictly to [-82°, +82°].
    /// </summary>
    public class Level1GyroAimController : MonoBehaviour
    {
        [Header("Camera")]
        [SerializeField] private Transform cameraTransform;

        [Header("180° Horizontal & 180° Vertical Limits (Ground to Sky)")]
        [SerializeField] private float maxYawDegrees = 90f;
        [SerializeField] private float minPitchDegrees = -85f;
        [SerializeField] private float maxPitchDegrees = 85f;

        [Header("Sensitivity")]
        [SerializeField] private float gyroSensitivity = 1.25f;
        [SerializeField] private float touchDragSensitivity = 0.14f;
        [SerializeField] private float mouseSensitivity = 0.16f;

        public bool AimEnabled { get; private set; }
        public float AimYaw => _aimYaw;
        public float AimPitch => _aimPitch;

        private float _aimYaw;
        private float _aimPitch;
        private bool _hasPrevAttitude;
        private Quaternion _prevAttitude;
        private int _dragFingerId = -1;
        private Vector2 _lastTouchPos;

        private void OnEnable()
        {
            EnhancedTouchSupport.Enable();
            EnableMotionSensors();
        }

        public void SetAimEnabled(bool enabled)
        {
            AimEnabled = enabled;
            _hasPrevAttitude = false;
            _dragFingerId = -1;
            if (enabled)
            {
                EnableMotionSensors();
                Recenter();
            }
        }

        public void Recenter()
        {
            _aimYaw = 0f;
            _aimPitch = 0f;
            _hasPrevAttitude = false;
        }

        private static void EnableMotionSensors()
        {
            if (AttitudeSensor.current != null && !AttitudeSensor.current.enabled)
                InputSystem.EnableDevice(AttitudeSensor.current);
            if (UnityEngine.InputSystem.Gyroscope.current != null && !UnityEngine.InputSystem.Gyroscope.current.enabled)
                InputSystem.EnableDevice(UnityEngine.InputSystem.Gyroscope.current);
        }

        private void Update()
        {
            if (!AimEnabled || cameraTransform == null || Time.timeScale <= 0.01f)
            {
                _hasPrevAttitude = false;
                return;
            }

            bool usedSensor = TryApplyAttitudeDelta();
            ApplyTouchDrag();

            if (!usedSensor && Mouse.current != null && Mouse.current.rightButton.isPressed)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                _aimYaw = Mathf.Clamp(_aimYaw + delta.x * mouseSensitivity, -maxYawDegrees, maxYawDegrees);
                _aimPitch = Mathf.Clamp(_aimPitch - delta.y * mouseSensitivity, minPitchDegrees, maxPitchDegrees);
            }

            cameraTransform.localRotation = Quaternion.Euler(_aimPitch, _aimYaw, 0f);
        }

        private bool TryApplyAttitudeDelta()
        {
            if (AttitudeSensor.current != null && AttitudeSensor.current.enabled)
            {
                Quaternion raw = AttitudeSensor.current.attitude.ReadValue();
                if (raw.x != 0f || raw.y != 0f || raw.z != 0f || raw.w != 0f)
                {
                    // Convert right-handed sensor quaternion to Unity landscape camera space
                    Quaternion unityQ = new Quaternion(raw.x, raw.y, -raw.z, -raw.w);
                    if (_hasPrevAttitude)
                    {
                        Quaternion delta = Quaternion.Inverse(_prevAttitude) * unityQ;
                        Vector3 e = delta.eulerAngles;
                        float dPitch = NormalizeAngle(e.x);
                        float dYaw = NormalizeAngle(e.y);
                        // Guard against sensor spikes
                        if (Mathf.Abs(dYaw) < 35f && Mathf.Abs(dPitch) < 35f)
                        {
                            _aimYaw = Mathf.Clamp(_aimYaw + dYaw * gyroSensitivity, -maxYawDegrees, maxYawDegrees);
                            _aimPitch = Mathf.Clamp(_aimPitch + dPitch * gyroSensitivity, minPitchDegrees, maxPitchDegrees);
                        }
                    }
                    _prevAttitude = unityQ;
                    _hasPrevAttitude = true;
                    return true;
                }
            }

            if (UnityEngine.InputSystem.Gyroscope.current != null && UnityEngine.InputSystem.Gyroscope.current.enabled)
            {
                Vector3 omega = UnityEngine.InputSystem.Gyroscope.current.angularVelocity.ReadValue();
                if (omega.sqrMagnitude > 0.00001f)
                {
                    float dYaw = -omega.y * Mathf.Rad2Deg * Time.deltaTime * gyroSensitivity;
                    float dPitch = -omega.x * Mathf.Rad2Deg * Time.deltaTime * gyroSensitivity;
                    _aimYaw = Mathf.Clamp(_aimYaw + dYaw, -maxYawDegrees, maxYawDegrees);
                    _aimPitch = Mathf.Clamp(_aimPitch + dPitch, minPitchDegrees, maxPitchDegrees);
                    return true;
                }
            }

            return false;
        }

        private void ApplyTouchDrag()
        {
            foreach (Touch touch in Touch.activeTouches)
            {
                if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    if (_dragFingerId == -1 && !IsPointerOverUi(touch.touchId))
                    {
                        _dragFingerId = touch.touchId;
                        _lastTouchPos = touch.screenPosition;
                    }
                }
                else if (touch.touchId == _dragFingerId)
                {
                    if (touch.phase == UnityEngine.InputSystem.TouchPhase.Moved)
                    {
                        Vector2 delta = touch.screenPosition - _lastTouchPos;
                        _lastTouchPos = touch.screenPosition;
                        _aimYaw = Mathf.Clamp(_aimYaw + delta.x * touchDragSensitivity, -maxYawDegrees, maxYawDegrees);
                        _aimPitch = Mathf.Clamp(_aimPitch - delta.y * touchDragSensitivity, minPitchDegrees, maxPitchDegrees);
                    }
                    else if (touch.phase == UnityEngine.InputSystem.TouchPhase.Ended ||
                             touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled)
                    {
                        _dragFingerId = -1;
                    }
                }
            }
        }

        private static bool IsPointerOverUi(int pointerId)
        {
            return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(pointerId);
        }

        private static float NormalizeAngle(float deg)
        {
            while (deg > 180f) deg -= 360f;
            while (deg < -180f) deg += 360f;
            return deg;
        }
    }
}
