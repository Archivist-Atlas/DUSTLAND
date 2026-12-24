using System;
using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Drives a single pooled tumbleweed rolling naturally across the Western desert floor
    /// with wind gusts, physically matched rolling rotation, subtle uneven-terrain hops,
    /// and ground height sampling.
    /// </summary>
    public class TumbleweedController : MonoBehaviour
    {
        [Header("Geometry")]
        [SerializeField] private Transform visualMeshRoot;
        [SerializeField] private float baseRadius = 0.42f;
        [SerializeField] private LayerMask groundMask = ~0;

        private Vector3 _startPos;
        private Vector3 _controlPos;
        private Vector3 _endPos;
        private float _baseSpeed;
        private float _radius;
        private float _distanceEstimate;
        private float _progress;
        private float _windPhase;
        private float _hopPhase;
        private float _hopFrequency;
        private float _hopAmplitude;
        private Vector3 _prevPos;
        private Terrain _activeTerrain;
        private Action<TumbleweedController> _onFinished;
        private bool _isRunning;

        public void Launch(
            Vector3 startPos,
            Vector3 controlPos,
            Vector3 endPos,
            float speed,
            float scale,
            Terrain terrain,
            Action<TumbleweedController> onFinished)
        {
            _startPos = startPos;
            _controlPos = controlPos;
            _endPos = endPos;
            _baseSpeed = Mathf.Max(0.8f, speed);
            _radius = baseRadius * scale;
            _activeTerrain = terrain;
            _onFinished = onFinished;

            transform.localScale = Vector3.one * scale;
            _distanceEstimate = Mathf.Max(
                1f,
                Vector3.Distance(startPos, controlPos) + Vector3.Distance(controlPos, endPos)
            );

            _progress = 0f;
            _windPhase = UnityEngine.Random.Range(0f, 100f);
            _hopPhase = UnityEngine.Random.Range(0f, 100f);
            _hopFrequency = UnityEngine.Random.Range(3.2f, 5.4f);
            _hopAmplitude = UnityEngine.Random.Range(0.06f, 0.18f) * scale;

            Vector3 initial = EvaluateGroundPosition(startPos);
            transform.position = initial;
            _prevPos = initial;

            if (visualMeshRoot == null) visualMeshRoot = transform;
            visualMeshRoot.localRotation = UnityEngine.Random.rotation;

            gameObject.SetActive(true);
            _isRunning = true;
        }

        private void Update()
        {
            if (!_isRunning) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            // Natural wind gust modulation (occasional acceleration and brief lulls)
            _windPhase += dt * 1.15f;
            float gust = 0.72f + 0.45f * Mathf.PerlinNoise(_windPhase, 0.37f) + 0.22f * Mathf.Sin(_windPhase * 2.1f);
            float currentSpeed = _baseSpeed * Mathf.Clamp(gust, 0.45f, 1.65f);

            _progress += (currentSpeed * dt) / _distanceEstimate;
            if (_progress >= 1f)
            {
                Finish();
                return;
            }

            // Quadratic Bezier curved path across the desert floor
            Vector3 flatPos = EvaluateBezier(_startPos, _controlPos, _endPos, _progress);
            Vector3 grounded = EvaluateGroundPosition(flatPos);

            // Subtle organic wind-bounce hops over uneven pebbles and ruts
            _hopPhase += dt * _hopFrequency * Mathf.Clamp(gust, 0.6f, 1.5f);
            float rawBounce = Mathf.Abs(Mathf.Sin(_hopPhase));
            float hopOffset = Mathf.Pow(rawBounce, 1.6f) * _hopAmplitude * Mathf.Clamp01(gust);

            Vector3 nextPos = grounded + Vector3.up * (_radius * 0.88f + hopOffset);
            Vector3 delta = nextPos - _prevPos;
            float stepDist = delta.magnitude;

            transform.position = nextPos;

            // Physically coherent rolling rotation matched to travel vector + slight wind wobble
            if (stepDist > 0.0001f && visualMeshRoot != null)
            {
                Vector3 horizontalDir = new Vector3(delta.x, 0f, delta.z);
                if (horizontalDir.sqrMagnitude > 0.00001f)
                {
                    Vector3 rollAxis = Vector3.Cross(Vector3.up, horizontalDir.normalized);
                    float rollAngleDeg = (stepDist / Mathf.Max(0.08f, _radius)) * Mathf.Rad2Deg;
                    visualMeshRoot.Rotate(rollAxis, rollAngleDeg, Space.World);

                    // Subtle organic lateral tumble wobble
                    float wobble = Mathf.Sin(_windPhase * 2.7f) * 18f * dt;
                    visualMeshRoot.Rotate(horizontalDir.normalized, wobble, Space.World);
                }
            }

            _prevPos = nextPos;
        }

        private Vector3 EvaluateGroundPosition(Vector3 pos)
        {
            if (_activeTerrain != null)
            {
                float y = _activeTerrain.SampleHeight(pos) + _activeTerrain.transform.position.y;
                return new Vector3(pos.x, y, pos.z);
            }

            Vector3 rayOrigin = new Vector3(pos.x, pos.y + 15f, pos.z);
            if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, 40f, groundMask))
            {
                return hit.point;
            }
            return new Vector3(pos.x, 0f, pos.z);
        }

        private static Vector3 EvaluateBezier(Vector3 p0, Vector3 p1, Vector3 p2, float t)
        {
            float u = 1f - t;
            return (u * u) * p0 + (2f * u * t) * p1 + (t * t) * p2;
        }

        private void Finish()
        {
            _isRunning = false;
            gameObject.SetActive(false);
            _onFinished?.Invoke(this);
        }
    }
}
