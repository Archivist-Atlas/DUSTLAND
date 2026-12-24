using System;
using System.Collections;
using System.Collections.Generic;
using Dustland.Managers;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Dustland.Gameplay
{
    /// <summary>
    /// Orchestrates Level 1 combat & wave progression:
    /// - Plays WantedIntroController (3D Hero approaching MurWanted + right-hand tap).
    /// - Advances automatically along Main Street with subtle 10% dirt footsteps.
    /// - Triggers successive enemy waves ONLY when the player reaches each Stop Zone
    ///   (enemies sprint out from behind buildings to dedicated cover spots and return fire!).
    /// - Connects PlayerHealthController + PlayerDeathSequence (immersive fall + pull-back).
    /// </summary>
    public class Level1RailController : MonoBehaviour, IAutoMovementController
    {
        [Serializable]
        public class StopZoneConfig
        {
            public string zoneId;
            public float stopZ;
            public int stopWaypointIndex = -1;
            public OutlawTarget[] targets;
        }

        [Header("Level Identity & Random Wave Settings")]
        [SerializeField] private int currentLevelNumber = 1;
        [SerializeField] private string levelDisplayTitle = "LEVEL 1 — DUSTLAND";
        [SerializeField] private AudioClip levelMusicClip;
        [SerializeField] private bool randomizeWaveEnemyCount;
        [SerializeField] private int minRandomEnemiesPerWave = 2;
        [SerializeField] private int maxRandomEnemiesPerWave = 4;

        [Header("Core References")]
        [SerializeField] private WantedIntroController wantedIntro;
        [SerializeField] private Level1GyroAimController gyroAim;
        [SerializeField] private FirstPersonColtController firstPersonColt;
        [SerializeField] private PlayerHealthController playerHealth;
        [SerializeField] private PlayerDeathSequence deathSequence;
        [SerializeField] private BossDuelController bossDuelController;
        [SerializeField] private CampfireRestController campfireRest;
        [SerializeField] private OutlawTarget levelBossTarget;
        [SerializeField] private Vector3 bossDuelStandPosition;
        [SerializeField] private Transform playerRig;
        [SerializeField] private Camera mainCamera;
        [SerializeField] private Terrain desertTerrain;

        [Header("Movement & Curved Frontier Path")]
        [SerializeField] private float walkSpeed = 2.8f;
        [SerializeField] private float turnSmoothSpeed = 3.2f;
        [SerializeField] private float stepInterval = 0.48f;
        [SerializeField] private float footstepVolume = 0.015f;
        [SerializeField] private Vector3[] railWaypoints;
        [SerializeField] private StopZoneConfig[] stopZones;

        [Header("HUD")]
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private RectTransform crosshairRect;
        [SerializeField] private Button fireButton;
        [SerializeField] private Button reloadButton;
        [SerializeField] private Button recenterButton;
        [SerializeField] private Button chewTobaccoButton;
        [SerializeField] private TMP_Text chewTobaccoLabel;
        [SerializeField] private TMP_Text chewFeedbackText;
        [SerializeField] private Button campButton;
        [SerializeField] private TMP_Text campButtonLabel;
        [SerializeField] private int campMaxUses = 2;
        [SerializeField] private Button backToMenuButton;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private TMP_Text ammoText;
        [SerializeField] private GameObject hitMarkerObject;
        [SerializeField] private TMP_Text headshotBannerText;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private TMP_Text victoryCodeText;
        [SerializeField] private Button victoryNextLevelButton;
        [SerializeField] private Button victoryMenuButton;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button gameOverMenuButton;

        [Header("Consumables — Chewing Tobacco")]
        [SerializeField] private int chewTobaccoMaxCharges = 3;
        [SerializeField] private int chewTobaccoHealAmount = 30;
        [SerializeField] private AudioClip chewTobaccoClip;

        [Header("Audio")]
        [SerializeField] private AudioClip footstepA;
        [SerializeField] private AudioClip footstepB;
        [SerializeField] private AudioClip revolverShotClip;
        [SerializeField] private AudioClip revolverReloadClip;
        [SerializeField] private AudioClip enemyShotClip;
        [SerializeField] private AudioClip hitConfirmClip;
        [SerializeField] private AudioClip headshotClip;
        [SerializeField] private AudioClip[] enemyHurtGruntClips;

        public bool IsMoving { get; private set; }
        public float NormalizedProgress { get; private set; }

        private AudioSource _sfxSource;
        private int _currentZoneIndex;
        private bool _inStopZone;
        private bool _levelCompleted;
        private bool _inBossDuel;
        private bool _isCamping;
        private bool _isDead;
        private float _stepTimer;
        private bool _useStepA = true;
        private float _startZ;
        private float _endZ;
        private int _chewTobaccoRemaining;
        private int _campUsesRemaining;
        private int _currentWaypointIndex;
        private int _lastGruntIndex = -1;
        private readonly HashSet<OutlawTarget> _activeWaveTargets = new HashSet<OutlawTarget>();
        private Coroutine _hitMarkerRoutine;
        private Coroutine _headshotBannerRoutine;
        private Coroutine _chewFeedbackRoutine;

        private void Awake()
        {
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            if (fireButton != null) fireButton.onClick.AddListener(FireWeapon);
            if (reloadButton != null) reloadButton.onClick.AddListener(ManualReload);
            if (recenterButton != null) recenterButton.onClick.AddListener(() => gyroAim?.Recenter());
            if (chewTobaccoButton != null) chewTobaccoButton.onClick.AddListener(UseChewTobacco);
            if (campButton != null) campButton.onClick.AddListener(TrySetupCamp);
            if (backToMenuButton != null) backToMenuButton.onClick.AddListener(ReturnToMenu);

            _chewTobaccoRemaining = Mathf.Max(0, chewTobaccoMaxCharges);
            _campUsesRemaining = Mathf.Max(0, campMaxUses);
            RefreshChewTobaccoUI();
            RefreshCampUI();
            if (victoryNextLevelButton != null) victoryNextLevelButton.onClick.AddListener(GoToNextLevel);
            if (victoryMenuButton != null) victoryMenuButton.onClick.AddListener(ReturnToMenu);
            if (retryButton != null) retryButton.onClick.AddListener(RetryLevel);
            if (gameOverMenuButton != null) gameOverMenuButton.onClick.AddListener(ReturnToMenu);

            if (firstPersonColt != null) firstPersonColt.OnAmmoChanged += HandleAmmoChanged;
            if (playerHealth != null) playerHealth.OnPlayerDied += HandlePlayerDied;
            if (bossDuelController != null) bossDuelController.OnDuelCompleted += HandleBossDuelCompleted;

            if (hitMarkerObject != null) hitMarkerObject.SetActive(false);
            if (headshotBannerText != null) headshotBannerText.gameObject.SetActive(false);
            if (chewFeedbackText != null) chewFeedbackText.gameObject.SetActive(false);
            if (crosshairRect != null) crosshairRect.gameObject.SetActive(false);
            if (hudRoot != null) hudRoot.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
        }

        private void Start()
        {
            if (stopZones != null && stopZones.Length > 0)
            {
                _endZ = stopZones[stopZones.Length - 1].stopZ;
                for (int i = 0; i < stopZones.Length; i++)
                {
                    if (stopZones[i].targets == null) continue;
                    foreach (OutlawTarget t in stopZones[i].targets)
                    {
                        if (t != null) t.OnDefeated += HandleTargetDefeated;
                    }
                }
            }

            if (wantedIntro != null)
            {
                wantedIntro.OnWantedIntroFinished += HandleIntroFinished;
                wantedIntro.PlayIntro();
            }
            else
            {
                HandleIntroFinished();
            }
        }

        private void OnDestroy()
        {
            if (firstPersonColt != null) firstPersonColt.OnAmmoChanged -= HandleAmmoChanged;
            if (playerHealth != null) playerHealth.OnPlayerDied -= HandlePlayerDied;
            if (bossDuelController != null) bossDuelController.OnDuelCompleted -= HandleBossDuelCompleted;
        }

        private void HandleBossDuelCompleted(bool playerWon)
        {
            _inBossDuel = false;
            if (playerWon && !_isDead)
            {
                ShowVictoryWithNextLevelCode();
            }
        }

        private void ShowVictoryWithNextLevelCode()
        {
            _levelCompleted = true;
            IsMoving = false;
            _inStopZone = false;
            firstPersonColt?.SetWalking(false);
            gyroAim?.SetAimEnabled(false);

            int nextLevel = currentLevelNumber + 1;
            string nextCode = GameManager.Instance?.LevelCodeService != null
                ? GameManager.Instance.LevelCodeService.GenerateCodeForLevel(nextLevel)
                : $"DUST-{nextLevel:00}";

            if (GameManager.Instance?.SaveService != null)
            {
                var save = GameManager.Instance.SaveService.Load();
                if (nextLevel > save.highestUnlockedLevelIndex) save.highestUnlockedLevelIndex = nextLevel;
                save.lastLevelCode = nextCode;
                GameManager.Instance.SaveService.Save(save);
            }

            if (victoryCodeText != null)
            {
                victoryCodeText.text = $"CODE NIVEAU {nextLevel} :  <color=#FFD966><b>{nextCode}</b></color>";
            }
            if (victoryNextLevelButton != null)
            {
                victoryNextLevelButton.gameObject.SetActive(nextLevel <= 3);
            }
            if (victoryPanel != null) victoryPanel.SetActive(true);
        }

        private void HandleIntroFinished()
        {
            if (wantedIntro == null && levelMusicClip != null)
            {
                GameManager.Instance?.Audio?.PlayMusic(levelMusicClip, 0.8f);
            }
            if (playerRig != null) _startZ = playerRig.position.z;
            _currentWaypointIndex = 0;
            if (hudRoot != null) hudRoot.SetActive(true);
            if (crosshairRect != null) crosshairRect.gameObject.SetActive(true);
            firstPersonColt?.DrawWeapon();
            gyroAim?.SetAimEnabled(true);
            StartMovement();
        }

        private void HandlePlayerDied()
        {
            if (_isDead || _levelCompleted) return;
            _isDead = true;
            IsMoving = false;
            _inStopZone = false;
            if (crosshairRect != null) crosshairRect.gameObject.SetActive(false);
            firstPersonColt?.SetHolsteredImmediate();
            gyroAim?.SetAimEnabled(false);
            deathSequence?.TriggerDeathSequence();
        }

        private void HandleAmmoChanged(int current, int max, bool reloading)
        {
            if (ammoText == null) return;
            ammoText.text = reloading ? "RECHARGEMENT..." : $"{current} / {max}";
            ammoText.color = reloading
                ? new Color(1.0f, 0.72f, 0.30f, 1f)
                : (current <= 1 ? new Color(1.0f, 0.38f, 0.28f, 1f) : new Color(0.99f, 0.92f, 0.76f, 1f));
        }

        public void StartMovement()
        {
            if (_levelCompleted || _isDead) return;
            IsMoving = true;
            _inStopZone = false;
            firstPersonColt?.SetWalking(true);
            UpdateStatusText();
        }

        public void PauseForZone(string stopZoneId)
        {
            IsMoving = false;
            _inStopZone = true;
            firstPersonColt?.SetWalking(false);
            RefreshCampUI();
            UpdateStatusText();
        }

        public void ResumeMovement()
        {
            if (_levelCompleted || _isDead || _isCamping) return;
            _inStopZone = false;
            IsMoving = true;
            firstPersonColt?.SetWalking(true);
            RefreshCampUI();
            UpdateStatusText();
        }

        private void Update()
        {
            if (!IsMoving || _levelCompleted || _isDead || playerRig == null) return;

            float dt = Time.deltaTime;
            Vector3 pos = playerRig.position;

            bool useWaypoints = railWaypoints != null && railWaypoints.Length > 0;
            if (useWaypoints)
            {
                if (_currentWaypointIndex >= railWaypoints.Length)
                {
                    IsMoving = false;
                    return;
                }

                Vector3 targetWp = railWaypoints[_currentWaypointIndex];
                Vector3 toWp = new Vector3(targetWp.x - pos.x, 0f, targetWp.z - pos.z);
                float dist = toWp.magnitude;
                float step = walkSpeed * dt;

                if (dist > 0.02f)
                {
                    Vector3 moveDir = toWp / dist;
                    pos.x += moveDir.x * Mathf.Min(step, dist);
                    pos.z += moveDir.z * Mathf.Min(step, dist);

                    // Smoothly rotate playerRig along the curved frontier road so 180° gyro follows the turn!
                    Quaternion targetRot = Quaternion.LookRotation(moveDir, Vector3.up);
                    playerRig.rotation = Quaternion.Slerp(playerRig.rotation, targetRot, 1f - Mathf.Exp(-turnSmoothSpeed * dt));
                }

                _stepTimer += dt;
                float bob = Mathf.Abs(Mathf.Sin(_stepTimer * (Mathf.PI / stepInterval))) * 0.045f;
                float groundY = desertTerrain != null
                    ? desertTerrain.SampleHeight(pos) + desertTerrain.transform.position.y
                    : 0f;
                pos.y = groundY + 1.75f + bob;
                playerRig.position = pos;

                if (_stepTimer >= stepInterval)
                {
                    _stepTimer -= stepInterval;
                    PlayFootstep();
                }

                NormalizedProgress = Mathf.Clamp01(_currentWaypointIndex / (float)Mathf.Max(1, railWaypoints.Length - 1));

                if (dist <= step + 0.15f)
                {
                    int reachedIdx = _currentWaypointIndex;
                    _currentWaypointIndex++;

                    if (stopZones != null && _currentZoneIndex < stopZones.Length)
                    {
                        StopZoneConfig zone = stopZones[_currentZoneIndex];
                        if (zone.stopWaypointIndex == reachedIdx)
                        {
                            TriggerWaveZone(zone);
                        }
                    }
                }
            }
            else
            {
                pos.z += walkSpeed * dt;
                _stepTimer += dt;
                float bob = Mathf.Abs(Mathf.Sin(_stepTimer * (Mathf.PI / stepInterval))) * 0.045f;
                float groundY = desertTerrain != null
                    ? desertTerrain.SampleHeight(pos) + desertTerrain.transform.position.y
                    : 0f;
                pos.y = groundY + 1.75f + bob;
                playerRig.position = pos;

                if (_stepTimer >= stepInterval)
                {
                    _stepTimer -= stepInterval;
                    PlayFootstep();
                }

                if (_endZ > _startZ)
                {
                    NormalizedProgress = Mathf.Clamp01((pos.z - _startZ) / (_endZ - _startZ));
                }

                if (stopZones != null && _currentZoneIndex < stopZones.Length)
                {
                    StopZoneConfig zone = stopZones[_currentZoneIndex];
                    if (pos.z >= zone.stopZ)
                    {
                        pos.z = zone.stopZ;
                        playerRig.position = pos;
                        TriggerWaveZone(zone);
                    }
                }
            }
        }

        private void TriggerWaveZone(StopZoneConfig zone)
        {
            PauseForZone(zone.zoneId);
            _activeWaveTargets.Clear();

            // Spawn this wave's enemies from behind cover/boulders/buildings!
            // If randomizeWaveEnemyCount is enabled (Level 2+), randomly select between [min..max] enemies per wave!
            if (zone.targets != null && zone.targets.Length > 0)
            {
                var valid = new List<OutlawTarget>(zone.targets.Length);
                for (int i = 0; i < zone.targets.Length; i++)
                {
                    if (zone.targets[i] != null) valid.Add(zone.targets[i]);
                }

                int countToSpawn = valid.Count;
                if (randomizeWaveEnemyCount && valid.Count > 1)
                {
                    int lo = Mathf.Clamp(minRandomEnemiesPerWave, 1, valid.Count);
                    int hi = Mathf.Clamp(maxRandomEnemiesPerWave, lo, valid.Count);
                    countToSpawn = UnityEngine.Random.Range(lo, hi + 1);

                    // Fisher-Yates shuffle so any subset of 2..4 enemies can spawn each run
                    for (int i = valid.Count - 1; i > 0; i--)
                    {
                        int j = UnityEngine.Random.Range(0, i + 1);
                        OutlawTarget tmp = valid[i];
                        valid[i] = valid[j];
                        valid[j] = tmp;
                    }
                }

                for (int i = 0; i < countToSpawn; i++)
                {
                    _activeWaveTargets.Add(valid[i]);
                    valid[i].ActivateForWave(playerRig, playerHealth, desertTerrain, enemyShotClip);
                }
            }

            if (!HasLivingTargets(zone))
            {
                AdvanceToNextZone();
            }
            else
            {
                UpdateStatusText();
            }
        }

        public void ManualReload()
        {
            if (_levelCompleted || _isDead) return;
            firstPersonColt?.StartReload(revolverReloadClip);
        }

        public void UseChewTobacco()
        {
            if (_levelCompleted || _isDead || _inBossDuel || _chewTobaccoRemaining <= 0 || playerHealth == null) return;
            if (playerHealth.Heal(chewTobaccoHealAmount, chewTobaccoClip))
            {
                _chewTobaccoRemaining--;
                RefreshChewTobaccoUI();
                if (chewFeedbackText != null)
                {
                    if (_chewFeedbackRoutine != null) StopCoroutine(_chewFeedbackRoutine);
                    _chewFeedbackRoutine = StartCoroutine(ChewFeedbackRoutine());
                }
            }
        }

        private IEnumerator ChewFeedbackRoutine()
        {
            chewFeedbackText.gameObject.SetActive(true);
            chewFeedbackText.text = $"Vous chiquez du tabac  +{chewTobaccoHealAmount} PV";
            Color c = new Color(0.76f, 0.98f, 0.56f, 1f);
            chewFeedbackText.color = c;
            yield return new WaitForSeconds(1.55f);
            float e = 0f;
            while (e < 0.45f)
            {
                e += Time.deltaTime;
                c.a = 1f - Mathf.Clamp01(e / 0.45f);
                chewFeedbackText.color = c;
                yield return null;
            }
            chewFeedbackText.gameObject.SetActive(false);
        }

        public void TrySetupCamp()
        {
            if (_levelCompleted || _isDead || _inBossDuel || _isCamping || campfireRest == null || _campUsesRemaining <= 0) return;

            if (_inStopZone)
            {
                if (chewFeedbackText != null)
                {
                    if (_chewFeedbackRoutine != null) StopCoroutine(_chewFeedbackRoutine);
                    _chewFeedbackRoutine = StartCoroutine(CustomFeedbackRoutine("Terminez la vague en cours avant de camper !", new Color(1.0f, 0.72f, 0.34f, 1f)));
                }
                return;
            }

            _isCamping = true;
            IsMoving = false;
            _campUsesRemaining--;
            RefreshCampUI();

            firstPersonColt?.SetWalking(false);
            firstPersonColt?.SetHolsteredImmediate();
            gyroAim?.SetAimEnabled(false);
            if (hudRoot != null) hudRoot.SetActive(false);
            if (crosshairRect != null) crosshairRect.gameObject.SetActive(false);

            campfireRest.BeginCampRest(
                onMidSleepRestore: () =>
                {
                    playerHealth?.RestoreFullHealth();
                    _chewTobaccoRemaining += 3;
                    RefreshChewTobaccoUI();
                },
                onCampFinished: () =>
                {
                    _isCamping = false;
                    if (_isDead || _levelCompleted) return;
                    if (hudRoot != null) hudRoot.SetActive(true);
                    if (crosshairRect != null) crosshairRect.gameObject.SetActive(true);
                    firstPersonColt?.DrawWeapon();
                    gyroAim?.SetAimEnabled(true);
                    ResumeMovement();
                }
            );
        }

        private IEnumerator CustomFeedbackRoutine(string msg, Color baseCol)
        {
            chewFeedbackText.gameObject.SetActive(true);
            chewFeedbackText.text = msg;
            chewFeedbackText.color = baseCol;
            yield return new WaitForSeconds(1.55f);
            float e = 0f;
            while (e < 0.45f)
            {
                e += Time.deltaTime;
                baseCol.a = 1f - Mathf.Clamp01(e / 0.45f);
                chewFeedbackText.color = baseCol;
                yield return null;
            }
            chewFeedbackText.gameObject.SetActive(false);
        }

        private void RefreshCampUI()
        {
            if (campButtonLabel != null)
            {
                campButtonLabel.text = $"CAMP ({_campUsesRemaining})";
            }
            if (campButton != null)
            {
                campButton.interactable = !_inStopZone && !_inBossDuel && !_isCamping && _campUsesRemaining > 0;
            }
        }

        private void RefreshChewTobaccoUI()
        {
            if (chewTobaccoLabel != null)
            {
                chewTobaccoLabel.text = $"x{_chewTobaccoRemaining}";
            }
            if (chewTobaccoButton != null)
            {
                chewTobaccoButton.interactable = _chewTobaccoRemaining > 0;
            }
        }

        public void FireWeapon()
        {
            if (_levelCompleted || _isDead || mainCamera == null) return;

            if (_inBossDuel && bossDuelController != null)
            {
                bossDuelController.OnPlayerAttemptFire();
                return;
            }

            bool fired = firstPersonColt != null
                ? firstPersonColt.TryConsumeShot(revolverShotClip, revolverReloadClip)
                : true;

            if (!fired) return;

            if (playerRig != null)
            {
                Dustland.Environment.FleeingHorseController.NotifyGunshotNear(playerRig.position);
            }

            // Raycast through the EXACT screen pixel of the visible crosshair (zero SafeArea notch offset!)
            Vector3 aimScreenPos = crosshairRect != null
                ? RectTransformUtility.WorldToScreenPoint(null, crosshairRect.position)
                : new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            Ray ray = mainCamera.ScreenPointToRay(aimScreenPos);

            // 1. Exact center raycast first: respects cover obstacles cleanly
            OutlawTarget hitTarget = null;
            bool isHeadshot = false;
            float coverDist = float.MaxValue;

            if (Physics.Raycast(ray, out RaycastHit firstHit, 130f))
            {
                OutlawHitbox hb = firstHit.collider.GetComponent<OutlawHitbox>();
                OutlawTarget t = hb != null ? hb.Owner : firstHit.collider.GetComponentInParent<OutlawTarget>();
                if (t != null && !t.IsDefeated)
                {
                    hitTarget = t;
                    isHeadshot = hb != null && hb.IsHead;
                }
                else
                {
                    // Hit solid cover or building at this distance
                    coverDist = firstHit.distance;
                }
            }

            // 2. Fair mobile 180° gyro aim-assist (SphereCast 0.32m), STILL blocked if cover is closer!
            if (hitTarget == null)
            {
                RaycastHit[] sphereHits = Physics.SphereCastAll(ray, 0.32f, 130f);
                float bestDist = coverDist;
                for (int i = 0; i < sphereHits.Length; i++)
                {
                    RaycastHit sh = sphereHits[i];
                    if (sh.distance >= bestDist) continue;
                    OutlawHitbox hb = sh.collider.GetComponent<OutlawHitbox>();
                    OutlawTarget t = hb != null ? hb.Owner : sh.collider.GetComponentInParent<OutlawTarget>();
                    if (t == null || t.IsDefeated) continue;

                    // Verify clear line of sight from camera to the enemy hitbox (no shooting through cover!)
                    Vector3 aimPt = sh.collider.bounds.center;
                    Vector3 toPt = aimPt - ray.origin;
                    float ptDist = toPt.magnitude;
                    bool blocked = false;
                    if (Physics.Raycast(ray.origin, toPt / Mathf.Max(0.01f, ptDist), out RaycastHit losHit, ptDist - 0.15f))
                    {
                        if (losHit.collider.GetComponentInParent<OutlawTarget>() == null)
                        {
                            blocked = true;
                        }
                    }
                    if (blocked) continue;

                    // Prefer head hitbox when both head & body are inside aim assist cone
                    if (hitTarget == null || (hb != null && hb.IsHead && !isHeadshot))
                    {
                        hitTarget = t;
                        isHeadshot = hb != null && hb.IsHead;
                        bestDist = sh.distance;
                    }
                }
            }

            if (hitTarget != null && !hitTarget.IsDefeated)
            {
                if (hitTarget.TakeHit(1, isHeadshot))
                {
                    TriggerHitFeedback(isHeadshot, hitTarget.IsDefeated);
                    UpdateStatusText();
                }
            }
        }

        private void TriggerHitFeedback(bool isHeadshot, bool wasQuickKill)
        {
            AudioClip clip = (isHeadshot && headshotClip != null) ? headshotClip : hitConfirmClip;
            if (clip != null && _sfxSource != null)
            {
                _sfxSource.pitch = isHeadshot ? 1.12f : UnityEngine.Random.Range(0.95f, 1.08f);
                _sfxSource.PlayOneShot(clip, isHeadshot ? 1.0f : 0.85f);
            }
            if (enemyHurtGruntClips != null && enemyHurtGruntClips.Length > 0)
            {
                // Often silent on quick/headshot kills (65% silent) and occasionally silent on body hits (25% silent) for realism!
                float playChance = (isHeadshot || wasQuickKill) ? 0.35f : 0.75f;
                if (UnityEngine.Random.value <= playChance)
                {
                    StartCoroutine(PlayEnemyGruntDelayedRoutine());
                }
            }
            if (hitMarkerObject != null)
            {
                if (_hitMarkerRoutine != null) StopCoroutine(_hitMarkerRoutine);
                _hitMarkerRoutine = StartCoroutine(HitMarkerFlashRoutine());
            }
            if (isHeadshot && headshotBannerText != null)
            {
                if (_headshotBannerRoutine != null) StopCoroutine(_headshotBannerRoutine);
                _headshotBannerRoutine = StartCoroutine(HeadshotBannerRoutine());
            }
        }

        private IEnumerator PlayEnemyGruntDelayedRoutine()
        {
            // Wait 65ms so the male pain grunt cuts cleanly right after the revolver gunshot crack!
            yield return new WaitForSeconds(0.065f);
            if (_sfxSource == null || enemyHurtGruntClips == null || enemyHurtGruntClips.Length == 0) yield break;

            int idx = UnityEngine.Random.Range(0, enemyHurtGruntClips.Length);
            if (enemyHurtGruntClips.Length > 1 && idx == _lastGruntIndex)
            {
                idx = (idx + UnityEngine.Random.Range(1, enemyHurtGruntClips.Length)) % enemyHurtGruntClips.Length;
            }
            _lastGruntIndex = idx;

            AudioClip grunt = enemyHurtGruntClips[idx];
            if (grunt != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.86f, 1.14f);
                _sfxSource.PlayOneShot(grunt, UnityEngine.Random.Range(0.72f, 0.94f));
            }
        }

        private IEnumerator HeadshotBannerRoutine()
        {
            headshotBannerText.gameObject.SetActive(true);
            yield return new WaitForSeconds(0.75f);
            headshotBannerText.gameObject.SetActive(false);
        }

        private IEnumerator HitMarkerFlashRoutine()
        {
            hitMarkerObject.SetActive(true);
            yield return new WaitForSeconds(0.15f);
            hitMarkerObject.SetActive(false);
        }

        private void HandleTargetDefeated(OutlawTarget target)
        {
            if (_isDead) return;
            if (_inStopZone && stopZones != null && _currentZoneIndex < stopZones.Length)
            {
                if (!HasLivingTargets(stopZones[_currentZoneIndex]))
                {
                    AdvanceToNextZone();
                }
                else
                {
                    UpdateStatusText();
                }
            }
        }

        private void AdvanceToNextZone()
        {
            _currentZoneIndex++;
            if (stopZones == null || _currentZoneIndex >= stopZones.Length)
            {
                if (bossDuelController != null && levelBossTarget != null && !_inBossDuel)
                {
                    _inBossDuel = true;
                    IsMoving = false;
                    _inStopZone = false;
                    firstPersonColt?.SetWalking(false);
                    if (crosshairRect != null) crosshairRect.gameObject.SetActive(false);
                    StartCoroutine(DelayedBossDuelEntryRoutine());
                    return;
                }

                ShowVictoryWithNextLevelCode();
            }
            else
            {
                ResumeMovement();
            }
        }

        private IEnumerator DelayedBossDuelEntryRoutine()
        {
            // Immediately switch to the duel track (e.g. duel.mp3 on Level 1) right after the last enemy falls
            // and keep it playing continuously into the Boss arrival & READY-STEADY-GO!
            if (statusText != null) statusText.text = "";
            AudioClip duelTrack = bossDuelController != null ? bossDuelController.DuelAmbienceClip : null;
            if (duelTrack != null)
            {
                GameManager.Instance?.Audio?.PlayMusic(duelTrack, 0.55f);
            }
            else
            {
                GameManager.Instance?.Audio?.StopMusic(1.2f);
            }
            yield return new WaitForSeconds(1.9f);
            if (_isDead) yield break;
            if (statusText != null) statusText.text = "DUEL FINAL";
            bossDuelController.BeginBossDuel(levelBossTarget.transform, levelBossTarget, bossDuelStandPosition);
        }

        private bool HasLivingTargets(StopZoneConfig zone)
        {
            if (_activeWaveTargets.Count > 0)
            {
                foreach (OutlawTarget t in _activeWaveTargets)
                {
                    if (t != null && !t.IsDefeated) return true;
                }
                return false;
            }
            if (zone == null || zone.targets == null) return false;
            for (int i = 0; i < zone.targets.Length; i++)
            {
                if (zone.targets[i] != null && !zone.targets[i].IsDefeated) return true;
            }
            return false;
        }

        private void UpdateStatusText()
        {
            if (statusText == null) return;
            if (_inStopZone && stopZones != null && _currentZoneIndex < stopZones.Length)
            {
                int remaining = 0;
                OutlawTarget boss = null;
                if (_activeWaveTargets.Count > 0)
                {
                    foreach (OutlawTarget t in _activeWaveTargets)
                    {
                        if (t != null && !t.IsDefeated)
                        {
                            remaining++;
                            if (t.IsBoss) boss = t;
                        }
                    }
                }
                else if (stopZones[_currentZoneIndex].targets != null)
                {
                    var targets = stopZones[_currentZoneIndex].targets;
                    for (int i = 0; i < targets.Length; i++)
                    {
                        if (targets[i] != null && !targets[i].IsDefeated)
                        {
                            remaining++;
                            if (targets[i].IsBoss) boss = targets[i];
                        }
                    }
                }
                statusText.text = boss != null
                    ? $"{stopZones[_currentZoneIndex].zoneId}  •  HP {boss.CurrentHealth}/{boss.MaxHealth}"
                    : $"{stopZones[_currentZoneIndex].zoneId}  •  {remaining}";
            }
            else
            {
                statusText.text = string.IsNullOrEmpty(levelDisplayTitle) ? $"LEVEL {currentLevelNumber} — DUSTLAND" : levelDisplayTitle;
            }
        }

        private void PlayFootstep()
        {
            AudioClip clip = _useStepA ? footstepA : (footstepB != null ? footstepB : footstepA);
            _useStepA = !_useStepA;
            if (clip != null && _sfxSource != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.94f, 1.05f);
                _sfxSource.PlayOneShot(clip, Mathf.Clamp01(footstepVolume));
            }
        }

        private void RetryLevel()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            if (GameManager.Instance != null && !GameManager.Instance.NavigateToLevel(currentLevelNumber))
            {
                GameManager.Instance.NavigateToLevel1();
            }
        }

        private void GoToNextLevel()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            GameManager.Instance?.NavigateToLevel(currentLevelNumber + 1);
        }

        private void ReturnToMenu()
        {
            GameManager.Instance?.Audio?.PlayUiClick();
            GameManager.Instance?.NavigateToMainMenu();
        }
    }
}
