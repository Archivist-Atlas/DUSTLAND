using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Animates a Western crow soaring and flapping coherently across the desert/canyon sky,
    /// banking smoothly into turns and playing periodic raspy crow caws when near the player.
    /// </summary>
    public class FlyingCrowController : MonoBehaviour
    {
        [Header("Flight Path")]
        [SerializeField] private Vector3 orbitCenter = new Vector3(0f, 18f, 75f);
        [SerializeField] private float radiusX = 28f;
        [SerializeField] private float radiusZ = 22f;
        [SerializeField] private float figureEightFactor = 0.35f;
        [SerializeField] private float angularSpeed = 0.28f;
        [SerializeField] private float phaseOffset = 0f;
        [SerializeField] private float altitudeBobAmplitude = 2.2f;
        [SerializeField] private float modelYawOffset = 0f;

        [Header("Flap & Glide")]
        [SerializeField] private float flapFrequency = 5.5f;
        [SerializeField] private float bankMultiplier = 28f;

        [Header("Audio")]
        [SerializeField] private AudioClip crowCawClip;
        [SerializeField] private float minCawInterval = 7f;
        [SerializeField] private float maxCawInterval = 16f;
        [SerializeField] private float maxAudibleDistance = 85f;
        [SerializeField] private float baseVolume = 0.34f;

        private AudioSource _audioSource;
        private Vector3 _baseScale;
        private float _angle;
        private float _cawTimer;
        private float _flapCycleTime;
        private Camera _cachedCam;

        private void Awake()
        {
            _baseScale = transform.localScale;
            _angle = phaseOffset;
            _flapCycleTime = phaseOffset * 3.1f;
            _cawTimer = Random.Range(2.5f, maxCawInterval * 0.75f);

            if (crowCawClip != null)
            {
                _audioSource = gameObject.AddComponent<AudioSource>();
                _audioSource.playOnAwake = false;
                _audioSource.loop = false;
                _audioSource.spatialBlend = 0f; // Gentle distance-scaled 2D so caws are clearly heard overhead!
                _audioSource.volume = baseVolume;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _angle += angularSpeed * dt;
            _flapCycleTime += dt;

            Vector3 curPos = EvaluateOrbit(_angle);
            Vector3 nextPos = EvaluateOrbit(_angle + 0.04f);
            Vector3 prevPos = EvaluateOrbit(_angle - 0.04f);

            // Alternate naturally between active wing-flapping (~2.2s) and smooth thermal gliding (~3.2s)
            float cyclePos = Mathf.Repeat(_flapCycleTime, 5.4f);
            bool isFlapping = cyclePos < 2.2f;
            float flapWave = isFlapping ? Mathf.Sin(cyclePos * flapFrequency * Mathf.PI * 2f) : 0f;
            float flapBob = isFlapping ? flapWave * 0.22f : 0f;

            curPos.y += flapBob;
            transform.position = curPos;

            // Smooth forward orientation + natural banking into turns
            Vector3 fwd = (nextPos - curPos);
            if (fwd.sqrMagnitude > 0.0001f)
            {
                fwd.Normalize();
                Vector3 prevFwd = (curPos - prevPos).normalized;
                float turnCrossY = Vector3.Cross(prevFwd, fwd).y;
                float bankRoll = Mathf.Clamp(-turnCrossY * bankMultiplier * 16f, -34f, 34f);
                float flapPitch = isFlapping ? flapWave * 4.5f : -2.5f;

                Quaternion lookRot = Quaternion.LookRotation(fwd, Vector3.up);
                Quaternion localOffset = Quaternion.Euler(flapPitch, modelYawOffset, bankRoll);
                transform.rotation = Quaternion.Slerp(transform.rotation, lookRot * localOffset, dt * 6f);
            }

            // Subtle elastic wing-beat flex on Y/X scale during flapping so the silhouette beats visibly in the sky
            if (isFlapping)
            {
                float sy = 1f + flapWave * 0.14f;
                float sx = 1f - Mathf.Abs(flapWave) * 0.06f;
                transform.localScale = new Vector3(_baseScale.x * sx, _baseScale.y * sy, _baseScale.z);
            }
            else
            {
                transform.localScale = Vector3.Lerp(transform.localScale, _baseScale, dt * 8f);
            }

            // Periodic crow caw scaled by proximity to player camera
            if (_audioSource != null && crowCawClip != null)
            {
                _cawTimer -= dt;
                if (_cawTimer <= 0f)
                {
                    _cawTimer = Random.Range(minCawInterval, maxCawInterval);
                    if (_cachedCam == null) _cachedCam = Camera.main;
                    if (_cachedCam != null)
                    {
                        float dist = Vector3.Distance(transform.position, _cachedCam.transform.position);
                        if (dist < maxAudibleDistance)
                        {
                            float atten = 1f - Mathf.SmoothStep(18f, maxAudibleDistance, dist);
                            _audioSource.pitch = Random.Range(0.88f, 1.14f);
                            _audioSource.PlayOneShot(crowCawClip, baseVolume * atten);
                        }
                    }
                }
            }
        }

        private Vector3 EvaluateOrbit(float a)
        {
            float x = orbitCenter.x + Mathf.Cos(a) * radiusX;
            float z = orbitCenter.z + Mathf.Sin(a) * radiusZ + Mathf.Sin(a * 2f) * (radiusZ * figureEightFactor);
            float y = orbitCenter.y + Mathf.Sin(a * 1.5f + phaseOffset) * altitudeBobAmplitude;
            return new Vector3(x, y, z);
        }
    }
}
