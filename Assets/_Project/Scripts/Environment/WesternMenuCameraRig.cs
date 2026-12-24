using Dustland.Managers;
using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Adds a subtle, cinematic Western camera breathing motion and gentle parallax
    /// (mouse on Windows, subtle tilt on mobile) in the Main Menu scene.
    /// </summary>
    public class WesternMenuCameraRig : MonoBehaviour
    {
        [Header("Cinematic Breathing")]
        [SerializeField] private float swayYawDegrees = 1.4f;
        [SerializeField] private float swayPitchDegrees = 0.45f;
        [SerializeField] private float swaySpeed = 0.22f;
        [SerializeField] private float driftAmplitudeX = 0.22f;
        [SerializeField] private float driftAmplitudeY = 0.06f;

        [Header("Subtle Interactive Parallax")]
        [SerializeField] private float parallaxYawDegrees = 2.6f;
        [SerializeField] private float parallaxPitchDegrees = 1.1f;
        [SerializeField] private float parallaxSmoothing = 2.5f;

        private Vector3 _basePosition;
        private Quaternion _baseRotation;
        private Vector2 _smoothedParallax;

        private void Start()
        {
            _basePosition = transform.localPosition;
            _baseRotation = transform.localRotation;
        }

        private void LateUpdate()
        {
            float t = Time.time * swaySpeed;
            float breathYaw = Mathf.Sin(t) * swayYawDegrees;
            float breathPitch = Mathf.Cos(t * 0.73f) * swayPitchDegrees;
            float posX = Mathf.Sin(t * 0.65f) * driftAmplitudeX;
            float posY = Mathf.Sin(t * 1.1f) * driftAmplitudeY;

            Vector2 targetParallax = Vector2.zero;
            if (GameManager.Instance != null && GameManager.Instance.Input != null)
            {
                targetParallax = GameManager.Instance.Input.GetMenuParallaxNormalized();
            }

            _smoothedParallax = Vector2.Lerp(
                _smoothedParallax,
                targetParallax,
                1f - Mathf.Exp(-parallaxSmoothing * Time.deltaTime)
            );

            float totalYaw = breathYaw + _smoothedParallax.x * parallaxYawDegrees;
            float totalPitch = breathPitch - _smoothedParallax.y * parallaxPitchDegrees;

            transform.localPosition = _basePosition + new Vector3(posX, posY, 0f);
            transform.localRotation = _baseRotation * Quaternion.Euler(totalPitch, totalYaw, 0f);
        }
    }
}
