using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Animates pigs wandering naturally inside their fenced pigsty (EnclosCochons):
    /// alternates between trotting gently to a random point inside the pen, pausing to root in the dirt,
    /// and subtle breathing/head-nodding so the pigsty feels genuinely alive.
    /// </summary>
    public class PigWanderAmbient : MonoBehaviour
    {
        [Header("Pen Bounds (World Space Center & Half-Extents)")]
        [SerializeField] private Vector3 penCenter;
        [SerializeField] private Vector2 penHalfSize = new Vector2(2.6f, 2.6f);
        [SerializeField] private float trotSpeed = 0.85f;
        [SerializeField] private Terrain terrain;

        private Vector3 _targetPos;
        private float _pauseTimer;
        private bool _isWalking;
        private float _phase;
        private Vector3 _baseScale;

        public void Configure(Vector3 center, Vector2 halfSize, Terrain activeTerrain)
        {
            penCenter = center;
            penHalfSize = halfSize;
            terrain = activeTerrain;
        }

        private void Start()
        {
            _baseScale = transform.localScale;
            _phase = Random.Range(0f, 100f);
            if (penCenter == Vector3.zero) penCenter = transform.position;
            _pauseTimer = Random.Range(0.5f, 3.5f);
            _isWalking = false;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _phase += dt * (_isWalking ? 9.5f : 2.2f);

            if (!_isWalking)
            {
                // Root/snuffle gently in place
                float breath = 1f + Mathf.Sin(_phase * 1.4f) * 0.018f;
                transform.localScale = new Vector3(_baseScale.x, _baseScale.y * breath, _baseScale.z);

                _pauseTimer -= dt;
                if (_pauseTimer <= 0f)
                {
                    PickNextPoint();
                    _isWalking = true;
                }
                return;
            }

            Vector3 cur = transform.position;
            Vector3 toTarget = new Vector3(_targetPos.x - cur.x, 0f, _targetPos.z - cur.z);
            float dist = toTarget.magnitude;

            if (dist < 0.22f)
            {
                _isWalking = false;
                _pauseTimer = Random.Range(2.0f, 5.2f);
                return;
            }

            Vector3 dir = toTarget / dist;
            Vector3 next = cur + dir * (trotSpeed * dt);
            float groundY = terrain != null ? terrain.SampleHeight(next) + terrain.transform.position.y : cur.y;
            float trotBob = Mathf.Abs(Mathf.Sin(_phase)) * 0.035f;
            transform.position = new Vector3(next.x, groundY - 0.01f + trotBob, next.z);

            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            float waddleRoll = Mathf.Sin(_phase) * 3.5f;
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot * Quaternion.Euler(0f, 0f, waddleRoll), dt * 4.5f);
        }

        private void PickNextPoint()
        {
            float rx = Random.Range(-penHalfSize.x, penHalfSize.x);
            float rz = Random.Range(-penHalfSize.y, penHalfSize.y);
            _targetPos = new Vector3(penCenter.x + rx, penCenter.y, penCenter.z + rz);
        }
    }
}
