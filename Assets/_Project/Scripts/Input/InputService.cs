using Dustland.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;

namespace Dustland.Input
{
    /// <summary>
    /// Central Input System service abstracting platform controllers (Android/iOS Gyroscope + Touch,
    /// Windows Mouse + Keyboard + Gamepad). Phase 1 initializes the New Input System and prepares
    /// the 180° aiming providers without activating shooting gameplay yet.
    /// </summary>
    public class InputService : MonoBehaviour
    {
        [SerializeField] private AimInputConfigSO aimConfig;

        public IAimInputProvider ActiveAimProvider { get; private set; }
        public bool IsGyroActive => ActiveAimProvider is IGyroAimController;

        public void Initialize()
        {
            EnhancedTouchSupport.Enable();

            if (PlatformService.SupportsGyroscope)
            {
                ActiveAimProvider = new Gyro180AimProvider(aimConfig);
            }
            else
            {
                ActiveAimProvider = new DesktopAimProvider(aimConfig);
            }
        }

        public Vector2 GetMenuParallaxNormalized()
        {
            // Subtle menu camera parallax: uses mouse position on desktop or gentle attitude tilt on mobile
            if (PlatformService.IsMobile && AttitudeSensor.current != null)
            {
                if (!AttitudeSensor.current.enabled)
                {
                    InputSystem.EnableDevice(AttitudeSensor.current);
                }
                Quaternion q = AttitudeSensor.current.attitude.ReadValue();
                return new Vector2(Mathf.Clamp(q.y * 1.5f, -1f, 1f), Mathf.Clamp(q.x * 1.5f, -1f, 1f));
            }

            if (Mouse.current != null && Screen.width > 0 && Screen.height > 0)
            {
                Vector2 pos = Mouse.current.position.ReadValue();
                float nx = (pos.x / Screen.width - 0.5f) * 2f;
                float ny = (pos.y / Screen.height - 0.5f) * 2f;
                return new Vector2(Mathf.Clamp(nx, -1f, 1f), Mathf.Clamp(ny, -1f, 1f));
            }

            return Vector2.zero;
        }
    }

    /// <summary>
    /// Phase 2-ready 180-degree gyroscope aiming provider (Android & iOS landscape).
    /// </summary>
    public class Gyro180AimProvider : IGyroAimController
    {
        private readonly AimInputConfigSO _config;
        private bool _enabled;

        public string ProviderName => "Mobile Gyroscope 180°";
        public bool IsAvailable => SystemInfo.supportsGyroscope || AttitudeSensor.current != null;
        public float AimYawDegrees { get; private set; }
        public float AimPitchDegrees { get; private set; }
        public bool IsCalibrated { get; private set; }
        public ScreenOrientation ActiveLandscapeOrientation => Screen.orientation;

        public Gyro180AimProvider(AimInputConfigSO config)
        {
            _config = config;
        }

        public void Enable()
        {
            _enabled = true;
            if (AttitudeSensor.current != null && !AttitudeSensor.current.enabled)
                InputSystem.EnableDevice(AttitudeSensor.current);
            if (UnityEngine.InputSystem.Gyroscope.current != null && !UnityEngine.InputSystem.Gyroscope.current.enabled)
                InputSystem.EnableDevice(UnityEngine.InputSystem.Gyroscope.current);
        }

        public void Disable()
        {
            _enabled = false;
        }

        public void Tick(float deltaTime)
        {
            if (!_enabled) return;
            // Phase 2: delta-integrated 180° yaw/pitch clamped by _config.maxYawDegrees / minPitchDegrees / maxPitchDegrees.
        }

        public void Recenter()
        {
            AimYawDegrees = 0f;
            CalibrateNeutralHorizon();
        }

        public void CalibrateNeutralHorizon()
        {
            IsCalibrated = true;
        }
    }

    /// <summary>
    /// Phase 2-ready Windows PC mouse/gamepad 180-degree aiming provider.
    /// </summary>
    public class DesktopAimProvider : IAimInputProvider
    {
        private readonly AimInputConfigSO _config;
        private bool _enabled;

        public string ProviderName => "Desktop Mouse/Gamepad 180°";
        public bool IsAvailable => Mouse.current != null || Gamepad.current != null;
        public float AimYawDegrees { get; private set; }
        public float AimPitchDegrees { get; private set; }

        public DesktopAimProvider(AimInputConfigSO config)
        {
            _config = config;
        }

        public void Enable() => _enabled = true;
        public void Disable() => _enabled = false;
        public void Tick(float deltaTime) { if (!_enabled) return; }
        public void Recenter() { AimYawDegrees = 0f; AimPitchDegrees = 0f; }
    }
}
