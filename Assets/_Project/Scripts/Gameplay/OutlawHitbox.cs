using UnityEngine;

namespace Dustland.Gameplay
{
    /// <summary>
    /// Attached to body and head colliders on enemies to distinguish Headshots from Body shots.
    /// </summary>
    public class OutlawHitbox : MonoBehaviour
    {
        [SerializeField] private OutlawTarget owner;
        [SerializeField] private bool isHead;

        public OutlawTarget Owner => owner != null ? owner : GetComponentInParent<OutlawTarget>();
        public bool IsHead => isHead;

        public void Configure(OutlawTarget target, bool head)
        {
            owner = target;
            isHead = head;
        }
    }
}
