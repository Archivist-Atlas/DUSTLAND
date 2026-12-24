using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Animates the Western horse in the Main Menu using GPU neck/head vertex rotation:
    /// - Alternates naturally between alert idle and lowering its head to graze on the nearby grass tuft
    ///   (making the grass tuft sway slightly without ever disappearing).
    /// - Performs a realistic fly-swatting head shake at random intervals every 30 to 45 seconds.
    /// </summary>
    public class WesternHorseAmbientController : MonoBehaviour, IAmbientWorldEvent
    {
        private static readonly int PropHeadPitchRad = Shader.PropertyToID("_HeadPitchRad");
        private static readonly int PropHeadYawRad = Shader.PropertyToID("_HeadYawRad");
        private static readonly int PropHeadRollRad = Shader.PropertyToID("_HeadRollRad");

        [Header("References")]
        [SerializeField] private Renderer[] horseRenderers;

        [Header("Fly-Swatting Head Shake (30s - 45s random)")]
        [SerializeField] private float minShakeIntervalSeconds = 30f;
        [SerializeField] private float maxShakeIntervalSeconds = 45f;
        [SerializeField] private float shakeDurationSeconds = 0.72f;
        [SerializeField] private float shakeYawDegrees = 20f;
        [SerializeField] private float shakeRollDegrees = 9f;

        private MaterialPropertyBlock _mpb;

        private bool _enabled = true;
        private float _shakeCountdown;
        private bool _isShaking;
        private float _shakeElapsed;

        public string EventName => "Western Horse Idle & Fly Shake";
        public bool IsActive => _enabled;

        private void Awake()
        {
            _mpb = new MaterialPropertyBlock();
            if (horseRenderers == null || horseRenderers.Length == 0)
            {
                horseRenderers = GetComponentsInChildren<Renderer>();
            }
            ScheduleNextShake();
        }

        public void EnableEvent() => _enabled = true;
        public void DisableEvent() => _enabled = false;

        public void TriggerNow()
        {
            _isShaking = true;
            _shakeElapsed = 0f;
        }

        private void ScheduleNextShake()
        {
            float low = Mathf.Max(5f, minShakeIntervalSeconds);
            float high = Mathf.Max(low + 1f, maxShakeIntervalSeconds);
            _shakeCountdown = Random.Range(low, high);
        }

        private void Update()
        {
            if (!_enabled) return;

            float dt = Time.deltaTime;
            float t = Time.time;

            float shakeYaw = 0f;
            float shakeRoll = 0f;
            float shakePitchKick = 0f;

            if (_isShaking)
            {
                _shakeElapsed += dt;
                float u = Mathf.Clamp01(_shakeElapsed / Mathf.Max(0.15f, shakeDurationSeconds));
                float env = Mathf.Sin(u * Mathf.PI) * (1f - 0.25f * u);
                float osc = Mathf.Sin(u * Mathf.PI * 6f);
                shakeYaw = osc * shakeYawDegrees * env;
                shakeRoll = Mathf.Cos(u * Mathf.PI * 6f) * shakeRollDegrees * env;
                shakePitchKick = -6f * Mathf.Sin(u * Mathf.PI);

                if (_shakeElapsed >= shakeDurationSeconds)
                {
                    _isShaking = false;
                    ScheduleNextShake();
                }
            }
            else
            {
                _shakeCountdown -= dt;
                if (_shakeCountdown <= 0f)
                {
                    TriggerNow();
                }
            }

            // Upright alert head movements only (subtle look-around, breathing, and 30-45s fly shake)
            float idleLookYaw = Mathf.Sin(t * 0.45f) * 5.5f;
            float idleBreathPitch = Mathf.Sin(t * 1.15f) * 2.2f;

            float totalPitchDeg = idleBreathPitch + shakePitchKick;
            float totalYawDeg = idleLookYaw + shakeYaw;
            float totalRollDeg = shakeRoll;

            ApplyHeadPose(totalPitchDeg * Mathf.Deg2Rad, totalYawDeg * Mathf.Deg2Rad, totalRollDeg * Mathf.Deg2Rad);
        }

        private void ApplyHeadPose(float pitchRad, float yawRad, float rollRad)
        {
            if (horseRenderers == null) return;
            for (int i = 0; i < horseRenderers.Length; i++)
            {
                Renderer r = horseRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(_mpb);
                _mpb.SetFloat(PropHeadPitchRad, pitchRad);
                _mpb.SetFloat(PropHeadYawRad, yawRad);
                _mpb.SetFloat(PropHeadRollRad, rollRad);
                r.SetPropertyBlock(_mpb);
            }
        }
    }
}
