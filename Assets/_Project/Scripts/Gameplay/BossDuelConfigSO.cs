using UnityEngine;

namespace Dustland.Gameplay
{
    /// <summary>
    /// Configurable Boss Duel parameters per level.
    /// Boss 1 defaults to 800-900 ms reaction time; later bosses can be tuned progressively faster.
    /// </summary>
    [CreateAssetMenu(fileName = "BossDuelConfig", menuName = "Dustland/Gameplay/Boss Duel Config")]
    public class BossDuelConfigSO : ScriptableObject
    {
        public string bossName = "BLACK JACK";

        [Header("READY - STEADY - GO Timing")]
        public float readyDurationSeconds = 1.35f;
        public float steadyMinWaitSeconds = 0.0f;
        public float steadyMaxWaitSeconds = 4.0f;

        [Header("Boss Reaction Window After GO (milliseconds)")]
        [Min(150)] public int minReactionMs = 800;
        [Min(150)] public int maxReactionMs = 900;

        [Header("Audio")]
        public AudioClip duelAmbienceClip; // Dusty Frontier Ambience.mp3
        public AudioClip readyCueClip;
        public AudioClip steadyCueClip;
        public AudioClip goCueClip;
        public AudioClip bossShotClip;
    }
}
