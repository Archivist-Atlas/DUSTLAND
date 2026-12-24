using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Smoothly circles a desert vulture in a wide thermal glide high above the Western canyon & plains.
    /// </summary>
    public class VultureOrbitAmbient : MonoBehaviour
    {
        [SerializeField] private Vector3 orbitCenter;
        [SerializeField] private float orbitRadius = 24f;
        [SerializeField] private float angularSpeedRad = 0.28f;
        [SerializeField] private float baseAltitude = 24f;
        [SerializeField] private float bobAmplitude = 1.8f;
        [SerializeField] private float phaseOffset;
        [SerializeField] private float bankAngleDeg = 18f;

        private float _angle;

        public void Configure(Vector3 center, float radius, float speedRad, float altitude, float phase)
        {
            orbitCenter = center;
            orbitRadius = Mathf.Max(6f, radius);
            angularSpeedRad = speedRad;
            baseAltitude = altitude;
            phaseOffset = phase;
            _angle = phase;
        }

        private void Start()
        {
            _angle = phaseOffset;
        }

        private void Update()
        {
            _angle += angularSpeedRad * Time.deltaTime;
            float x = orbitCenter.x + Mathf.Cos(_angle) * orbitRadius;
            float z = orbitCenter.z + Mathf.Sin(_angle) * orbitRadius;
            float y = baseAltitude + Mathf.Sin(_angle * 1.7f + phaseOffset) * bobAmplitude;

            Vector3 nextPos = new Vector3(x, y, z);
            Vector3 vel = nextPos - transform.position;
            transform.position = nextPos;

            vel.y = 0f;
            if (vel.sqrMagnitude > 0.0001f)
            {
                Quaternion look = Quaternion.LookRotation(vel.normalized, Vector3.up);
                float bank = (angularSpeedRad >= 0f ? 1f : -1f) * bankAngleDeg;
                transform.rotation = look * Quaternion.Euler(0f, 0f, bank);
            }
        }
    }
}
