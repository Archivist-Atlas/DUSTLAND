using System.Collections.Generic;
using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Dramatic fleeing Western horse:
    /// 1. Stands peacefully behind its fence/post until spooked by gunshots or close player approach.
    /// 2. Plays startled horse neigh SFX and REARS UP high on its two hind legs (-38° pitch!).
    /// 3. Smoothly drops front hooves, pivots around away from the fence, and GALLOPS away
    ///    with rhythmic galloping hoofbeats SFX along an obstacle-free open escape route!
    /// </summary>
    public class FleeingHorseController : MonoBehaviour
    {
        private static readonly List<FleeingHorseController> ActiveHorses = new List<FleeingHorseController>();

        private enum HorseState { Idle, RearingUp, TurningAround, Galloping, Gone }

        [Header("Spook & Escape Route (Obstacle-Free Waypoints)")]
        [SerializeField] private float spookGunshotRadius = 26f;
        [SerializeField] private float spookPlayerDistance = 12.5f;
        [SerializeField] private float gallopSpeed = 9.2f;
        [SerializeField] private Vector3[] escapeWaypoints;
        [SerializeField] private Terrain terrain;
        [SerializeField] private Transform playerTransform;

        [Header("Audio")]
        [SerializeField] private AudioClip horseNeighClip;
        [SerializeField] private AudioClip horseGallopClip;

        private HorseState _state = HorseState.Idle;
        private AudioSource _neighSource;
        private AudioSource _gallopSource;
        private float _stateTimer;
        private int _wpIndex;
        private float _gallopPhase;
        private Vector3 _basePos;
        private Vector3 _baseScale;
        private Quaternion _baseRot;
        private Quaternion _turnTargetRot;

        public void Configure(
            Vector3[] safeEscapeWaypoints,
            Terrain activeTerrain,
            Transform player,
            AudioClip neighClip,
            AudioClip gallopClip,
            float gunshotRadius = 26f,
            float playerDist = 12.5f)
        {
            escapeWaypoints = safeEscapeWaypoints;
            terrain = activeTerrain;
            playerTransform = player;
            horseNeighClip = neighClip;
            horseGallopClip = gallopClip;
            spookGunshotRadius = gunshotRadius;
            spookPlayerDistance = playerDist;
        }

        private void OnEnable()
        {
            if (!ActiveHorses.Contains(this)) ActiveHorses.Add(this);
        }

        private void OnDisable()
        {
            ActiveHorses.Remove(this);
        }

        private void Awake()
        {
            _neighSource = gameObject.AddComponent<AudioSource>();
            _neighSource.playOnAwake = false;
            _neighSource.spatialBlend = 0.55f;
            _neighSource.maxDistance = 75f;

            _gallopSource = gameObject.AddComponent<AudioSource>();
            _gallopSource.playOnAwake = false;
            _gallopSource.loop = true;
            _gallopSource.spatialBlend = 0.70f;
            _gallopSource.maxDistance = 65f;
        }

        private void Start()
        {
            _basePos = transform.position;
            _baseScale = transform.localScale;
            _baseRot = transform.rotation;
            _gallopPhase = Random.Range(0f, 50f);
        }

        public static void NotifyGunshotNear(Vector3 shotOrigin)
        {
            for (int i = 0; i < ActiveHorses.Count; i++)
            {
                FleeingHorseController h = ActiveHorses[i];
                if (h == null || h._state != HorseState.Idle) continue;
                if (Vector3.Distance(h.transform.position, shotOrigin) <= h.spookGunshotRadius)
                {
                    h.TriggerFlee();
                }
            }
        }

        public void TriggerFlee()
        {
            if (_state != HorseState.Idle || escapeWaypoints == null || escapeWaypoints.Length == 0) return;
            _state = HorseState.RearingUp;
            _stateTimer = 0f;
            _wpIndex = 0;
            _basePos = transform.position;
            _baseRot = transform.rotation;

            if (horseNeighClip != null && _neighSource != null)
            {
                _neighSource.pitch = Random.Range(0.95f, 1.07f);
                _neighSource.PlayOneShot(horseNeighClip, 0.85f);
            }
        }

        private void Update()
        {
            if (_state == HorseState.Gone) return;
            float dt = Time.deltaTime;

            switch (_state)
            {
                case HorseState.Idle:
                    _gallopPhase += dt * 1.4f;
                    float breath = 1f + Mathf.Sin(_gallopPhase) * 0.012f;
                    transform.localScale = new Vector3(_baseScale.x, _baseScale.y * breath, _baseScale.z);
                    if (playerTransform != null && Vector3.Distance(transform.position, playerTransform.position) <= spookPlayerDistance)
                    {
                        TriggerFlee();
                    }
                    break;

                case HorseState.RearingUp:
                    // Dramatic rear-up onto the 2 hind legs (~0.95s)
                    _stateTimer += dt;
                    float ru = Mathf.Clamp01(_stateTimer / 0.95f);
                    float rearCurve = Mathf.Sin(ru * Mathf.PI); // Smooth rise to peak and drop back down
                    float rearPitch = -38f * Mathf.Pow(rearCurve, 0.82f);
                    float rearLift = 0.52f * rearCurve;
                    transform.rotation = _baseRot * Quaternion.Euler(rearPitch, 0f, 0f);
                    transform.position = _basePos + new Vector3(0f, rearLift, 0f);

                    if (ru >= 1f)
                    {
                        transform.position = _basePos;
                        Vector3 firstDir = escapeWaypoints[0] - transform.position;
                        firstDir.y = 0f;
                        _turnTargetRot = firstDir.sqrMagnitude > 0.01f
                            ? Quaternion.LookRotation(firstDir.normalized, Vector3.up)
                            : _baseRot * Quaternion.Euler(0f, 180f, 0f);
                        _state = HorseState.TurningAround;
                        _stateTimer = 0f;
                    }
                    break;

                case HorseState.TurningAround:
                    // Quick 180° pivot away from the fence before bolting
                    _stateTimer += dt;
                    float tu = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_stateTimer / 0.45f));
                    transform.rotation = Quaternion.Slerp(_baseRot, _turnTargetRot, tu);
                    if (tu >= 1f)
                    {
                        _state = HorseState.Galloping;
                        if (horseGallopClip != null && _gallopSource != null)
                        {
                            _gallopSource.clip = horseGallopClip;
                            _gallopSource.volume = 0.72f;
                            _gallopSource.Play();
                        }
                    }
                    break;

                case HorseState.Galloping:
                    if (_wpIndex >= escapeWaypoints.Length)
                    {
                        _state = HorseState.Gone;
                        if (_gallopSource != null) _gallopSource.Stop();
                        gameObject.SetActive(false);
                        return;
                    }

                    Vector3 target = escapeWaypoints[_wpIndex];
                    Vector3 cur = transform.position;
                    Vector3 toWp = new Vector3(target.x - cur.x, 0f, target.z - cur.z);
                    float dist = toWp.magnitude;
                    if (dist < 0.85f)
                    {
                        _wpIndex++;
                        return;
                    }

                    Vector3 dir = toWp / dist;
                    Vector3 next = cur + dir * (gallopSpeed * dt);
                    float groundY = terrain != null ? terrain.SampleHeight(next) + terrain.transform.position.y : cur.y;

                    _gallopPhase += dt * 14.5f;
                    float boundY = Mathf.Abs(Mathf.Sin(_gallopPhase)) * 0.16f;
                    float pitchRock = Mathf.Sin(_gallopPhase) * 8.5f;

                    transform.position = new Vector3(next.x, groundY - 0.02f + boundY, next.z);
                    Quaternion lookRot = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(pitchRock, 0f, 0f);
                    transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, dt * 8f);
                    break;
            }
        }
    }
}
