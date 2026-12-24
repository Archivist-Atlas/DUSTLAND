using UnityEngine;

namespace Dustland.Environment
{
    /// <summary>
    /// Gently drifts 3D sky cloud layers across the golden-hour Western sky dome.
    /// </summary>
    public class CloudLayerDrifter : MonoBehaviour
    {
        [SerializeField] private float driftSpeed = 0.45f;
        [SerializeField] private float wrapHalfWidth = 260f;

        private void Update()
        {
            Vector3 pos = transform.localPosition;
            pos.x += driftSpeed * Time.deltaTime;
            if (pos.x > wrapHalfWidth)
            {
                pos.x = -wrapHalfWidth;
            }
            transform.localPosition = pos;
        }
    }
}
