using System;
using UnityEngine;

namespace Dustland.Gameplay
{
    /// <summary>
    /// Data definition for a future Western rail-shooter level.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelDefinition", menuName = "Dustland/Gameplay/Level Definition")]
    public class LevelDefinitionSO : ScriptableObject
    {
        public int levelIndex;
        public string levelId;
        public string localizationTitleKey;
        public string sceneName;
        public float defaultWalkSpeed = 2.4f;
    }

    /// <summary>
    /// Controls automatic forward character movement along a Western trail/town path.
    /// </summary>
    public interface IAutoMovementController
    {
        bool IsMoving { get; }
        float NormalizedProgress { get; }
        void StartMovement();
        void PauseForZone(string stopZoneId);
        void ResumeMovement();
    }

    /// <summary>
    /// Represents a scripted encounter or interaction zone where automatic progression pauses
    /// until targets are cleared or an event completes.
    /// </summary>
    public interface IStopZoneController
    {
        string ZoneId { get; }
        bool IsCleared { get; }
        event Action<IStopZoneController> OnZoneEntered;
        event Action<IStopZoneController> OnZoneCleared;
        void ActivateZone();
    }

    /// <summary>
    /// Abstraction for future Western weapons (revolver, lever-action rifle, coach gun).
    /// </summary>
    public interface IWeaponController
    {
        string WeaponId { get; }
        int CurrentAmmo { get; }
        int MagazineCapacity { get; }
        bool CanFire { get; }
        void TryFire(Ray aimRay);
        void Reload();
    }

    /// <summary>
    /// Coordinates level loading, stop-zone sequencing, and end-of-level code emission.
    /// </summary>
    public interface ILevelSystem
    {
        LevelDefinitionSO ActiveLevel { get; }
        void LoadLevel(int levelIndex);
        void CompleteActiveLevel();
    }
}
