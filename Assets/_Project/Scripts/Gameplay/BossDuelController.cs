using System;
using System.Collections;
using Dustland.Managers;
using TMPro;
using UnityEngine;

namespace Dustland.Gameplay
{
    public enum DuelPhase
    {
        Inactive,
        BossArrival,
        Ready,
        Steady,
        GoWindow,
        Resolved
    }

    /// <summary>
    /// Signature DUSTLAND Western Boss Duel controller (for Level 2+ boss encounters):
    /// 1. Boss arrives in a scripted entrance while player shooting is locked.
    /// 2. Player weapon holsters automatically & hero steps back a few paces into duel stance.
    /// 3. Plays Dusty Frontier Ambience.mp3.
    /// 4. Runs READY -> STEADY -> random [0..4s] -> GO!
    ///    - Firing BEFORE GO = immediate penalty (player loses the duel!).
    ///    - First to fire AFTER GO wins in 1 shot (Boss reacts in configurable [minReactionMs..maxReactionMs], e.g. 800-900ms for Boss 1).
    /// </summary>
    public class BossDuelController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private BossDuelConfigSO duelConfig;

        [Header("References")]
        [SerializeField] private Transform playerRig;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Terrain desertTerrain;
        [SerializeField] private FirstPersonColtController playerWeapon;
        [SerializeField] private Level1GyroAimController gyroAim;
        [SerializeField] private PlayerHealthController playerHealth;
        [SerializeField] private TMP_Text duelSignalText;
        [SerializeField] private AudioClip playerDrawShotClip;

        [Header("Optional Horseback Canyon Arrival (Level 2+)")]
        [SerializeField] private Transform bossMountTransform;
        [SerializeField] private Vector3 bossMountSpawnPos;
        [SerializeField] private Vector3 bossMountEscapePos;
        [SerializeField] private AudioClip horseNeighClip;
        [SerializeField] private AudioClip horseGallopClip;
        [SerializeField] private AudioClip horsePatClip;

        public DuelPhase CurrentPhase { get; private set; } = DuelPhase.Inactive;
        public AudioClip DuelAmbienceClip => duelConfig != null ? duelConfig.duelAmbienceClip : null;
        public event Action<bool> OnDuelCompleted; // true = player won, false = boss won

        private AudioSource _cueAudio;
        private Transform _bossTransform;
        private OutlawTarget _bossTarget;
        private bool _playerFiredDuringDuel;
        private bool _bossFired;
        private Coroutine _duelRoutine;

        private void Awake()
        {
            _cueAudio = gameObject.AddComponent<AudioSource>();
            _cueAudio.playOnAwake = false;
            _cueAudio.spatialBlend = 0f;
            if (duelSignalText != null) duelSignalText.gameObject.SetActive(false);
        }

        public void BeginBossDuel(Transform bossTransform, OutlawTarget bossTarget, Vector3 bossStandPos, BossDuelConfigSO overrideConfig = null)
        {
            if (overrideConfig != null) duelConfig = overrideConfig;
            _bossTransform = bossTransform;
            _bossTarget = bossTarget;
            _playerFiredDuringDuel = false;
            _bossFired = false;

            if (_duelRoutine != null) StopCoroutine(_duelRoutine);
            _duelRoutine = StartCoroutine(DuelSequenceRoutine(bossStandPos));
        }

        /// <summary>
        /// Call from Fire button whenever CurrentPhase != DuelPhase.Inactive.
        /// Enforces early-fire penalty before GO and 1-shot victory after GO!
        /// </summary>
        public void OnPlayerAttemptFire()
        {
            if (CurrentPhase == DuelPhase.Inactive || CurrentPhase == DuelPhase.Resolved) return;
            if (CurrentPhase == DuelPhase.BossArrival) return; // Shooting locked during scripted entrance

            if (CurrentPhase == DuelPhase.Ready || CurrentPhase == DuelPhase.Steady)
            {
                // EARLY-FIRE PENALTY: shooting before GO loses the duel immediately!
                _playerFiredDuringDuel = true;
                CurrentPhase = DuelPhase.Resolved;
                if (duelSignalText != null)
                {
                    duelSignalText.text = "TROP TÔT !";
                    duelSignalText.color = new Color(1f, 0.25f, 0.18f, 1f);
                }
                ExecuteBossWinningShot();
                return;
            }

            if (CurrentPhase == DuelPhase.GoWindow && !_bossFired && !_playerFiredDuringDuel)
            {
                // PLAYER DREW & FIRED FIRST AFTER GO -> INSTANT 1-SHOT DUEL VICTORY!
                _playerFiredDuringDuel = true;
                CurrentPhase = DuelPhase.Resolved;
                playerWeapon?.DrawWeapon();
                playerWeapon?.TryConsumeShot(playerDrawShotClip, null);

                if (_bossTarget != null && !_bossTarget.IsDefeated)
                {
                    _bossTarget.TakeHit(999, isHeadshot: true);
                }
                if (duelSignalText != null)
                {
                    duelSignalText.text = "BOSS VAINCU !";
                    duelSignalText.color = new Color(1.0f, 0.85f, 0.32f, 1f);
                }
                StartCoroutine(DelayedVictoryNotifyRoutine());
            }
        }

        private IEnumerator DelayedVictoryNotifyRoutine()
        {
            yield return new WaitForSeconds(1.65f);
            if (duelSignalText != null) duelSignalText.gameObject.SetActive(false);
            OnDuelCompleted?.Invoke(true);
        }

        private IEnumerator DuelSequenceRoutine(Vector3 bossStandPos)
        {
            CurrentPhase = DuelPhase.BossArrival;

            // 1. Holster player weapon & lock aiming during scripted boss entrance
            playerWeapon?.SetHolsteredImmediate();
            gyroAim?.SetAimEnabled(false);
            if (mainCamera != null) mainCamera.transform.localRotation = Quaternion.identity;

            // 2. Switch soundtrack to Dusty Frontier Ambience.mp3
            if (duelConfig != null && duelConfig.duelAmbienceClip != null)
            {
                GameManager.Instance?.Audio?.PlayMusic(duelConfig.duelAmbienceClip, 0.9f);
            }

            // 3. Step hero back a few paces along current facing while Boss walks in with natural stride!
            Vector3 startPlayerPos = playerRig != null ? playerRig.position : Vector3.zero;
            Vector3 playerFwd = playerRig != null ? new Vector3(playerRig.forward.x, 0f, playerRig.forward.z).normalized : Vector3.forward;
            if (playerFwd.sqrMagnitude < 0.01f) playerFwd = Vector3.forward;
            Vector3 duelPlayerPos = startPlayerPos - playerFwd * 3.4f;
            if (desertTerrain != null)
            {
                duelPlayerPos.y = desertTerrain.SampleHeight(duelPlayerPos) + desertTerrain.transform.position.y + 1.75f;
            }

            Vector3 startBossPos = _bossTransform != null ? _bossTransform.position : bossStandPos + Vector3.right * 6f;
            if (desertTerrain != null)
            {
                startBossPos.y = desertTerrain.SampleHeight(startBossPos) + desertTerrain.transform.position.y - 0.02f;
                bossStandPos.y = desertTerrain.SampleHeight(bossStandPos) + desertTerrain.transform.position.y - 0.02f;
            }

            if (_bossTarget != null)
            {
                _bossTarget.SetDuelControlled(true, desertTerrain);
            }

            ShowSignal(duelConfig != null ? $"DUEL — {duelConfig.bossName}" : "DUEL DE FIN", new Color(0.98f, 0.84f, 0.50f, 1f), null);

            if (bossMountTransform != null)
            {
                yield return StartCoroutine(HorsebackBossArrivalRoutine(startPlayerPos, duelPlayerPos, bossStandPos));
            }
            else
            {
                // Slow, dramatic menacing Boss walk-in (4.2s) so tension builds before READY-STEADY-GO!
                float e = 0f;
                float arrivalDur = 4.2f;
                float bossWalkPhase = 0f;
                Vector3 prevBossPos = startBossPos;

                while (e < arrivalDur)
                {
                    float dt = Time.deltaTime;
                    e += dt;
                    float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / arrivalDur));

                    if (_bossTransform != null)
                    {
                        Vector3 bp = Vector3.Lerp(startBossPos, bossStandPos, u);
                        if (desertTerrain != null)
                        {
                            bp.y = desertTerrain.SampleHeight(bp) + desertTerrain.transform.position.y - 0.02f;
                        }
                        float stepDist = Vector3.Distance(bp, prevBossPos);
                        prevBossPos = bp;
                        bossWalkPhase += stepDist * 3.4f;

                        _bossTransform.position = bp;
                        Vector3 moveFace = (u < 0.85f)
                            ? (bossStandPos - startBossPos)
                            : (duelPlayerPos - bp);
                        moveFace.y = 0f;
                        if (moveFace.sqrMagnitude > 0.001f)
                        {
                            _bossTransform.rotation = Quaternion.Slerp(_bossTransform.rotation, Quaternion.LookRotation(moveFace.normalized, Vector3.up), dt * 6f);
                        }
                        float amp = Mathf.Lerp(0.42f, 0f, Mathf.InverseLerp(0.80f, 1f, u));
                        _bossTarget?.SetDuelPose(bossWalkPhase, amp, 0f);
                    }

                    if (playerRig != null)
                    {
                        Vector3 pp = Vector3.Lerp(startPlayerPos, duelPlayerPos, Mathf.Clamp01(u * 1.15f));
                        if (desertTerrain != null)
                        {
                            pp.y = desertTerrain.SampleHeight(pp) + desertTerrain.transform.position.y + 1.75f;
                        }
                        playerRig.position = pp;
                        if (_bossTransform != null)
                        {
                            Vector3 lookDir = (_bossTransform.position + Vector3.up * 1.35f - pp);
                            lookDir.y = 0f;
                            if (lookDir.sqrMagnitude > 0.001f)
                            {
                                playerRig.rotation = Quaternion.Slerp(playerRig.rotation, Quaternion.LookRotation(lookDir.normalized, Vector3.up), dt * 5f);
                            }
                        }
                    }
                    yield return null;
                }
            }

            // Boss stands squarely facing the player, hand hovering ready for the draw
            if (_bossTransform != null && playerRig != null)
            {
                Vector3 facePlayer = playerRig.position - _bossTransform.position;
                facePlayer.y = 0f;
                if (facePlayer.sqrMagnitude > 0.001f)
                {
                    _bossTransform.rotation = Quaternion.LookRotation(facePlayer.normalized, Vector3.up);
                }
                _bossTarget?.SetDuelPose(0f, 0f, 0.15f);
            }
            yield return new WaitForSeconds(0.45f);

            // 4. READY
            CurrentPhase = DuelPhase.Ready;
            ShowSignal("READY", new Color(0.98f, 0.86f, 0.56f, 1f), duelConfig != null ? duelConfig.readyCueClip : null);
            yield return new WaitForSeconds(duelConfig != null ? duelConfig.readyDurationSeconds : 1.35f);
            if (CurrentPhase == DuelPhase.Resolved) yield break;

            // 5. STEADY + random delay [0..4s]
            CurrentPhase = DuelPhase.Steady;
            ShowSignal("STEADY", new Color(1.0f, 0.62f, 0.24f, 1f), duelConfig != null ? duelConfig.steadyCueClip : null);
            float minWait = duelConfig != null ? duelConfig.steadyMinWaitSeconds : 0.0f;
            float maxWait = duelConfig != null ? duelConfig.steadyMaxWaitSeconds : 4.0f;
            float waitTime = UnityEngine.Random.Range(Mathf.Max(0.25f, minWait), Mathf.Max(0.35f, maxWait));
            float w = 0f;
            while (w < waitTime)
            {
                if (CurrentPhase == DuelPhase.Resolved) yield break;
                w += Time.deltaTime;
                yield return null;
            }

            // 6. GO!
            CurrentPhase = DuelPhase.GoWindow;
            ShowSignal("GO!", new Color(0.32f, 0.96f, 0.36f, 1f), duelConfig != null ? duelConfig.goCueClip : null);

            int minMs = duelConfig != null ? duelConfig.minReactionMs : 800;
            int maxMs = duelConfig != null ? duelConfig.maxReactionMs : 900;
            float bossReactionSec = UnityEngine.Random.Range(minMs, Mathf.Max(minMs, maxMs)) / 1000f;

            float r = 0f;
            while (r < bossReactionSec)
            {
                if (CurrentPhase == DuelPhase.Resolved) yield break;
                r += Time.deltaTime;
                yield return null;
            }

            // Boss reacted first -> 1-shot kill on player!
            if (CurrentPhase == DuelPhase.GoWindow && !_playerFiredDuringDuel)
            {
                CurrentPhase = DuelPhase.Resolved;
                ExecuteBossWinningShot();
            }
        }

        private IEnumerator HorsebackBossArrivalRoutine(Vector3 startPlayerPos, Vector3 duelPlayerPos, Vector3 bossStandPos)
        {
            bossMountTransform.gameObject.SetActive(true);

            Vector3 mountStart = bossMountSpawnPos;
            Vector3 mountStop = bossStandPos + new Vector3(1.55f, 0f, 0.55f);
            if (desertTerrain != null)
            {
                mountStart.y = desertTerrain.SampleHeight(mountStart) + desertTerrain.transform.position.y - 0.02f;
                mountStop.y = desertTerrain.SampleHeight(mountStop) + desertTerrain.transform.position.y - 0.02f;
                bossStandPos.y = desertTerrain.SampleHeight(bossStandPos) + desertTerrain.transform.position.y - 0.02f;
            }

            if (horseGallopClip != null && _cueAudio != null)
            {
                _cueAudio.PlayOneShot(horseGallopClip, 0.65f);
            }

            // 1. Boss rides in on horseback from the depths of the canyon (3.8s slow dramatic gallop) while hero steps back!
            float rideDur = 3.8f;
            float e = 0f;
            while (e < rideDur)
            {
                float dt = Time.deltaTime;
                e += dt;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / rideDur));
                Vector3 hp = Vector3.Lerp(mountStart, mountStop, u);
                float gallopBounce = Mathf.Abs(Mathf.Sin(e * 13.5f)) * 0.14f * (1f - u * 0.7f);
                if (desertTerrain != null)
                {
                    hp.y = desertTerrain.SampleHeight(hp) + desertTerrain.transform.position.y - 0.02f + gallopBounce;
                }
                bossMountTransform.position = hp;

                Vector3 rideDir = (mountStop - mountStart);
                rideDir.y = 0f;
                if (rideDir.sqrMagnitude > 0.001f)
                {
                    float pitch = Mathf.Sin(e * 13.5f) * 5.5f * (1f - u * 0.7f);
                    bossMountTransform.rotation = Quaternion.LookRotation(rideDir.normalized, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);
                }

                if (_bossTransform != null)
                {
                    _bossTransform.position = hp + Vector3.up * 1.18f;
                    _bossTransform.rotation = bossMountTransform.rotation;
                    _bossTarget?.SetDuelPose(0f, 0f, 0.05f);
                }

                if (playerRig != null)
                {
                    Vector3 pp = Vector3.Lerp(startPlayerPos, duelPlayerPos, u);
                    if (desertTerrain != null)
                    {
                        pp.y = desertTerrain.SampleHeight(pp) + desertTerrain.transform.position.y + 1.75f;
                    }
                    playerRig.position = pp;
                    Vector3 lookDir = (hp + Vector3.up * 1.5f - pp);
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.001f)
                    {
                        playerRig.rotation = Quaternion.Slerp(playerRig.rotation, Quaternion.LookRotation(lookDir.normalized, Vector3.up), dt * 6f);
                    }
                }
                yield return null;
            }

            // 2. Boss leaps off the horse in a clean parabolic dismount onto the canyon floor (0.58s)!
            Vector3 saddlePos = _bossTransform != null ? _bossTransform.position : mountStop + Vector3.up * 1.18f;
            e = 0f;
            float dismountDur = 0.58f;
            while (e < dismountDur)
            {
                e += Time.deltaTime;
                float u = Mathf.Clamp01(e / dismountDur);
                if (_bossTransform != null)
                {
                    Vector3 bp = Vector3.Lerp(saddlePos, bossStandPos, u);
                    bp.y += Mathf.Sin(u * Mathf.PI) * 0.48f; // Athletic jump off the saddle
                    _bossTransform.position = bp;
                    Vector3 faceHorse = mountStop - bp;
                    faceHorse.y = 0f;
                    if (faceHorse.sqrMagnitude > 0.001f)
                    {
                        _bossTransform.rotation = Quaternion.Slerp(_bossTransform.rotation, Quaternion.LookRotation(faceHorse.normalized, Vector3.up), Time.deltaTime * 10f);
                    }
                    _bossTarget?.SetDuelPose(0f, 0f, 0.1f);
                }
                yield return null;
            }
            if (_bossTransform != null) _bossTransform.position = bossStandPos;

            // 3. Boss pats/slaps the horse's flank -> horse neighs & bolts rapidly away!
            e = 0f;
            while (e < 0.36f)
            {
                e += Time.deltaTime;
                float patArm = Mathf.Sin(Mathf.Clamp01(e / 0.36f) * Mathf.PI) * 0.72f;
                _bossTarget?.SetDuelPose(0f, 0f, patArm);
                yield return null;
            }
            if (horsePatClip != null && _cueAudio != null) _cueAudio.PlayOneShot(horsePatClip, 0.55f);
            if (horseNeighClip != null && _cueAudio != null) _cueAudio.PlayOneShot(horseNeighClip, 0.75f);
            if (horseGallopClip != null && _cueAudio != null) _cueAudio.PlayOneShot(horseGallopClip, 0.70f);

            StartCoroutine(HorseBoltAwayRoutine(mountStop));
            yield return new WaitForSeconds(0.55f);
        }

        private IEnumerator HorseBoltAwayRoutine(Vector3 fromPos)
        {
            Vector3 toPos = bossMountEscapePos;
            if (desertTerrain != null)
            {
                toPos.y = desertTerrain.SampleHeight(toPos) + desertTerrain.transform.position.y - 0.02f;
            }

            Vector3 fleeDir = (toPos - fromPos);
            fleeDir.y = 0f;
            Quaternion fleeRot = fleeDir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(fleeDir.normalized, Vector3.up) : bossMountTransform.rotation;

            float e = 0f;
            float fleeDur = 3.2f;
            while (e < fleeDur && bossMountTransform != null)
            {
                float dt = Time.deltaTime;
                e += dt;
                float u = Mathf.Clamp01(e / fleeDur);
                float accel = u * u * 0.65f + u * 0.35f;
                Vector3 hp = Vector3.Lerp(fromPos, toPos, accel);
                float bounce = Mathf.Abs(Mathf.Sin(e * 16f)) * 0.18f;
                if (desertTerrain != null)
                {
                    hp.y = desertTerrain.SampleHeight(hp) + desertTerrain.transform.position.y - 0.02f + bounce;
                }
                bossMountTransform.position = hp;
                bossMountTransform.rotation = Quaternion.Slerp(bossMountTransform.rotation, fleeRot * Quaternion.Euler(Mathf.Sin(e * 16f) * 6f, 0f, 0f), dt * 8f);
                yield return null;
            }
            if (bossMountTransform != null) bossMountTransform.gameObject.SetActive(false);
        }

        private void ExecuteBossWinningShot()
        {
            _bossFired = true;
            _bossTarget?.SetDuelPose(0f, 0f, 1.0f);
            _bossTarget?.TriggerDuelMuzzleFlash();
            if (duelConfig != null && duelConfig.bossShotClip != null && _cueAudio != null)
            {
                _cueAudio.PlayOneShot(duelConfig.bossShotClip, 1.0f);
            }
            if (duelSignalText != null) duelSignalText.gameObject.SetActive(false);
            playerHealth?.ApplyDamage(9999);
            OnDuelCompleted?.Invoke(false);
        }

        private void ShowSignal(string label, Color color, AudioClip cue)
        {
            if (duelSignalText != null)
            {
                duelSignalText.gameObject.SetActive(true);
                duelSignalText.text = label;
                duelSignalText.color = color;
            }
            if (cue != null && _cueAudio != null)
            {
                _cueAudio.PlayOneShot(cue, 0.9f);
            }
        }
    }
}
