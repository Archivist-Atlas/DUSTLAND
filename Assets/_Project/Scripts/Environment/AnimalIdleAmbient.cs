using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Adds gentle, natural idle breathing and occasional slow looking/rooting motion
    /// to ambient frontier ranch animals (pigs, dog, donkey).
    /// </summary>
    public class AnimalIdleAmbient : MonoBehaviour
    {
        [SerializeField] private float breathAmplitude = 0.015f;
        [SerializeField] private float swayYawDegrees = 6f;
        [SerializeField] private float swaySpeed = 0.55f;

        private Vector3 _baseScale;
        private Quaternion _baseRot;
        private float _phase;

        private void Start()
        {
            _baseScale = transform.localScale;
            _baseRot = transform.localRotation;
            _phase = Random.Range(0f, 100f);
        }

        private void Update()
        {
            float t = Time.time * swaySpeed + _phase;
            float breath = 1f + Mathf.Sin(t * 2.4f) * breathAmplitude;
            transform.localScale = new Vector3(_baseScale.x, _baseScale.y * breath, _baseScale.z);

            float yaw = Mathf.Sin(t * 0.7f) * swayYawDegrees;
            transform.localRotation = _baseRot * Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
