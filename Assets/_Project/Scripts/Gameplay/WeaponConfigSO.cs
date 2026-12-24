using UnityEngine;

namespace Dustland.Gameplay
{
    /// <summary>
    /// Modular weapon definition ScriptableObject (Colt 6-shot revolver now;
    /// lever-action rifle, coach shotgun, golden Colt, etc. in future levels).
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponConfig", menuName = "Dustland/Gameplay/Weapon Config")]
    public class WeaponConfigSO : ScriptableObject
    {
        public string weaponId = "colt_1";
        public string displayName = "Colt .45";
        [Min(1)] public int magazineCapacity = 6;
        [Min(0.1f)] public float reloadDurationSeconds = 1.55f;
        [Min(0.05f)] public float fireCooldownSeconds = 0.28f;
        [Min(1)] public int damagePerShot = 1;
        public AudioClip fireClip;
        public AudioClip reloadClip;
    }
}
