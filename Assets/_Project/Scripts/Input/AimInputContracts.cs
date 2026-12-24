using System;
using UnityEngine;

namespace Dustland.Input
{
    /// <summary>
    /// Configuration for the future 180-degree panoramic aiming system (inspired by AR_gun Duck Hunt 180°).
    /// </summary>
    [CreateAssetMenu(fileName = "AimInputConfig", menuName = "Dustland/Config/Aim Input Config")]
    public class AimInputConfigSO : ScriptableObject
    {
        [Header("180° Panoramic Limits")]
        [Range(30f, 90f)] public float maxYawDegrees = 85f;
        [Range(-45f, 0f)] public float minPitchDegrees = -22f;
        [Range(15f, 65f)] public float maxPitchDegrees = 42f;

        [Header("Sensitivity")]
        [Range(0.3f, 2.5f)] public float gyroSensitivity = 1.25f;
        [Range(0.05f, 0.4f)] public float touchDragSensitivity = 0.14f;
        [Range(0.05f, 1.0f)] public float mouseSensitivity = 0.22f;
    }

    /// <summary>
    /// Platform-agnostic aiming input contract (Android/iOS Gyroscope, Windows Mouse/Gamepad).
    /// </summary>
    public interface IAimInputProvider
    {
        string ProviderName { get; }
        bool IsAvailable { get; }
        float AimYawDegrees { get; }
        float AimPitchDegrees { get; }

        void Enable();
        void Disable();
        void Tick(float deltaTime);
        void Recenter();
    }

    /// <summary>
    /// Extended contract for mobile gyroscope + landscape orientation calibration.
    /// </summary>
    public interface IGyroAimController : IAimInputProvider
    {
        bool IsCalibrated { get; }
        ScreenOrientation ActiveLandscapeOrientation { get; }
        void CalibrateNeutralHorizon();
    }

    /// <summary>
    /// Contract for firing / reload / interaction triggers across touch and desktop inputs.
    /// </summary>
    public interface IActionInputProvider
    {
        event Action OnFirePressed;
        event Action OnReloadPressed;
        event Action OnPausePressed;
        event Action OnRecenterPressed;
    }
}
