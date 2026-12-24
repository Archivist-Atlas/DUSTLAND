using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Drives the background Western steam locomotive along the dressed railway embankment:
    /// - Passes smoothly across the valley at scenic intervals with billowing chimney smoke
    ///   and a soft distant Western train whistle.
    /// </summary>
    public class SteamTrainController : MonoBehaviour, IAmbientWorldEvent
    {
        [Header("Track & Motion")]
        [SerializeField] private Transform trainRoot;
        [SerializeField] private Vector3 startPoint = new Vector3(-115f, 0f, 94f);
        [SerializeField] private Vector3 endPoint = new Vector3(135f, 0f, 76f);
        [SerializeField] private float speedMetersPerSec = 13.5f;
        [SerializeField] private float initialDelaySeconds = 14f;
        [SerializeField] private float minRepeatInterval = 42f;
        [SerializeField] private float maxRepeatInterval = 64f;

        [Header("VFX & Audio")]
        [SerializeField] private ParticleSystem smokeParticles;
        [SerializeField] private AudioClip distantWhistleClip;

        public string EventName => "Western Steam Train";
        public bool IsActive => _enabled;

        private AudioSource _audioSource;
        private bool _enabled = true;
        private bool _isPassing;
        private bool _whistlePlayed;
        private float _waitTimer;
        private float _progress;
        private float _trackLength;

        private void Awake()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;

            _trackLength = Mathf.Max(1f, Vector3.Distance(startPoint, endPoint));
            if (trainRoot != null)
            {
                trainRoot.position = startPoint;
                Vector3 dir = (endPoint - startPoint).normalized;
                if (dir.sqrMagnitude > 0.001f)
                    trainRoot.rotation = Quaternion.LookRotation(dir, Vector3.up);
                trainRoot.gameObject.SetActive(false);
            }
            _waitTimer = Mathf.Max(2f, initialDelaySeconds);
        }

        public void EnableEvent() => _enabled = true;
        public void DisableEvent() => _enabled = false;

        public void TriggerNow()
        {
            if (trainRoot == null) return;
            _isPassing = true;
            _whistlePlayed = false;
            _progress = 0f;
            trainRoot.position = startPoint;
            Vector3 dir = (endPoint - startPoint).normalized;
            if (dir.sqrMagnitude > 0.001f)
                trainRoot.rotation = Quaternion.LookRotation(dir, Vector3.up);
            trainRoot.gameObject.SetActive(true);
            if (smokeParticles != null) smokeParticles.Play();
        }

        private void Update()
        {
            if (!_enabled || trainRoot == null) return;

            float dt = Time.deltaTime;
            if (!_isPassing)
            {
                _waitTimer -= dt;
                if (_waitTimer <= 0f)
                {
                    TriggerNow();
                }
                return;
            }

            _progress += (speedMetersPerSec * dt) / _trackLength;
            if (!_whistlePlayed && _progress >= 0.22f)
            {
                _whistlePlayed = true;
                if (distantWhistleClip != null && _audioSource != null)
                {
                    _audioSource.PlayOneShot(distantWhistleClip, 0.28f);
                }
            }

            if (_progress >= 1f)
            {
                _isPassing = false;
                if (smokeParticles != null) smokeParticles.Stop();
                trainRoot.gameObject.SetActive(false);
                _waitTimer = Random.Range(minRepeatInterval, maxRepeatInterval);
                return;
            }

            // Subtle track rumble vibration
            float rumble = Mathf.Sin(Time.time * 28f) * 0.025f;
            trainRoot.position = Vector3.Lerp(startPoint, endPoint, _progress) + new Vector3(0f, rumble, 0f);
        }
    }
}
