using System;
using System.Collections;
using UnityEngine;

namespace Dustland.Gameplay
{
    public enum EnemyCombatState
    {
        Hidden,
        RunningToCover,
        TakingCover,
        PeekingAndAiming,
        Firing,
        Defeated
    }

    /// <summary>
    /// Tactical Western outlaw AI with true cover & line-of-sight:
    /// - Starts hidden until its wave triggers, then sprints along open alley waypoints (zero wall clipping).
    /// - Drops behind cover colliders when TakingCover so player bullets hitting cover cannot penetrate.
    /// - Rises / peeks out to expose head & torso before firing, and checks Physics.Linecast so it NEVER shoots through cover!
    /// - Supports instant Headshots via OutlawHitbox and natural arm-relaxed poses via WesternCharacterAnimated.shader.
    /// </summary>
    public class OutlawTarget : MonoBehaviour
    {
        private static readonly int PropWalkPhase = Shader.PropertyToID("_WalkPhase");
        private static readonly int PropWalkAmp = Shader.PropertyToID("_WalkAmplitude");
        private static readonly int PropLeftArmDrop = Shader.PropertyToID("_LeftArmDropRad");
        private static readonly int PropRightArmDrop = Shader.PropertyToID("_RightArmDropRad");
        private static readonly int PropRightArmFwd = Shader.PropertyToID("_RightArmForwardRad");
        private static readonly int PropRightForearmBend = Shader.PropertyToID("_RightForearmBendRad");
        private static readonly int PropAimPitch = Shader.PropertyToID("_AimPitchRad");
        private static readonly int PropCrouch = Shader.PropertyToID("_CrouchAmount");
        private static readonly int PropHitFlash = Shader.PropertyToID("_HitFlash");

        [Header("Stats")]
        [SerializeField] private int maxHealth = 2;
        [SerializeField] private bool isBoss;
        [SerializeField] private bool isRooftopSniper;
        [SerializeField] private int shotDamage = 12;
        [SerializeField] private float runSpeed = 4.2f;
        [SerializeField] private Vector3 roofFallOutwardDir = new Vector3(-1f, 0f, 0f);
        [SerializeField] private float balconyLandingY = -1f; // > 0 on buildings with a 2nd-floor balcony (e.g. Saloon)
        [SerializeField] private AudioClip bodyFallClip;
        [SerializeField] private AudioClip[] hurtGruntClips;

        [Header("Tactical Waypoints (Open Alley -> Alley Corner -> Dedicated Cover Spot)")]
        [SerializeField] private Vector3 spawnBehindBuilding;
        [SerializeField] private Vector3 alleyExitWaypoint;
        [SerializeField] private Vector3 primaryCoverSpot;
        [SerializeField] private Vector3 secondaryFlankSpot;
        [SerializeField] private float peekSideOffset = 0.0f; // 0 = rise over low cover; +/-X = step out around tall cover
        [SerializeField] private float spawnDelaySeconds;

        [Header("Hitboxes & Weapon Visual")]
        [SerializeField] private Transform headHitboxTransform;
        [SerializeField] private Transform bodyHitboxTransform;
        [SerializeField] private Transform weaponPivotTransform;
        [SerializeField] private GameObject muzzleFlashObject;

        public bool IsDefeated => _state == EnemyCombatState.Defeated;
        public bool IsBoss => isBoss;
        public int CurrentHealth => _currentHealth;
        public int MaxHealth => maxHealth;
        public EnemyCombatState State => _state;
        public event Action<OutlawTarget> OnDefeated;

        private EnemyCombatState _state = EnemyCombatState.Hidden;
        private int _currentHealth;
        private Transform _playerTransform;
        private PlayerHealthController _playerHealth;
        private Terrain _terrain;
        private AudioClip _enemyShotClip;
        private AudioSource _audioSource;
        private Renderer[] _renderers;
        private MaterialPropertyBlock _mpb;

        private Vector3[] _pathPoints;
        private int _pathIndex;
        private Vector3 _segStartPos;
        private float _segHorizLength;
        private bool _usingSecondarySpot;
        private Vector3 _activeCoverAnchor;
        private float _stateTimer;
        private float _walkPhase;
        private float _crouchBlend;
        private float _armBlend;
        private float _peekBlend;
        private float _aimPitchBlend;
        private float _hitFlash;
        private float _staggerTimer;
        private bool _duelControlled;
        private Vector3 _headBaseLocalPos;
        private Vector3 _bodyBaseLocalPos;

        private void Awake()
        {
            _currentHealth = Mathf.Max(1, maxHealth);
            _renderers = GetComponentsInChildren<Renderer>();
            _mpb = new MaterialPropertyBlock();

            if (headHitboxTransform != null) _headBaseLocalPos = headHitboxTransform.localPosition;
            if (bodyHitboxTransform != null) _bodyBaseLocalPos = bodyHitboxTransform.localPosition;

            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0.65f;
            _audioSource.maxDistance = 85f;

            if (muzzleFlashObject != null) muzzleFlashObject.SetActive(false);

            _state = EnemyCombatState.Hidden;
            gameObject.SetActive(false);
        }

        public void ConfigureTactical(
            int hp,
            bool boss,
            int damage,
            float speed,
            Vector3 behindBuildingPos,
            Vector3 alleyExitPos,
            Vector3 coverPos,
            Vector3 flankPos,
            float delaySec,
            float sidePeek = 0f,
            bool rooftop = false)
        {
            maxHealth = Mathf.Max(1, hp);
            _currentHealth = maxHealth;
            isBoss = boss;
            isRooftopSniper = rooftop;
            shotDamage = Mathf.Max(4, damage);
            runSpeed = Mathf.Max(2.2f, speed);
            spawnBehindBuilding = behindBuildingPos;
            alleyExitWaypoint = alleyExitPos;
            primaryCoverSpot = coverPos;
            secondaryFlankSpot = flankPos;
            spawnDelaySeconds = Mathf.Max(0f, delaySec);
            peekSideOffset = sidePeek;
        }

        public void ActivateForWave(Transform playerTransform, PlayerHealthController playerHealth, Terrain terrain, AudioClip shotClip)
        {
            if (_state != EnemyCombatState.Hidden) return;

            _playerTransform = playerTransform;
            _playerHealth = playerHealth;
            _terrain = terrain;
            _enemyShotClip = shotClip;

            gameObject.SetActive(true);
            Vector3 startPos = Grounded(spawnBehindBuilding);
            transform.position = startPos;
            _activeCoverAnchor = Grounded(primaryCoverSpot);
            _pathPoints = new[] { Grounded(alleyExitWaypoint), _activeCoverAnchor };
            _pathIndex = 0;
            BeginPathSegment(startPos, _pathPoints[0]);

            if (spawnDelaySeconds > 0.01f)
            {
                StartCoroutine(DelayedRunEntryRoutine(spawnDelaySeconds));
            }
            else
            {
                _state = EnemyCombatState.RunningToCover;
            }
        }

        private void BeginPathSegment(Vector3 fromPos, Vector3 toPos)
        {
            _segStartPos = fromPos;
            _segHorizLength = Mathf.Max(0.05f, new Vector2(toPos.x - fromPos.x, toPos.z - fromPos.z).magnitude);
        }

        /// <summary>
        /// Allows BossDuelController to drive the Boss's scripted entrance, gunslinger stance & draw shot!
        /// </summary>
        public void SetDuelControlled(bool active, Terrain terrain)
        {
            _duelControlled = active;
            _terrain = terrain;
            if (active)
            {
                gameObject.SetActive(true);
                _state = EnemyCombatState.TakingCover; // Active & alive, but Update() skips normal AI while _duelControlled
            }
        }

        public void SetDuelPose(float walkPhase, float walkAmp, float armAim01)
        {
            float rightDrop = Mathf.Lerp(-1.26f, -0.35f, armAim01);
            float rightFwd = Mathf.Lerp(0.05f, 1.35f, armAim01);
            float forearmBend = Mathf.Lerp(0.18f, 0.20f, armAim01);
            ApplyAnimParams(walkPhase, walkAmp, -1.28f, rightDrop, rightFwd, forearmBend, 0f, 0f, _hitFlash);
        }

        public void TriggerDuelMuzzleFlash()
        {
            if (muzzleFlashObject != null && gameObject.activeInHierarchy)
            {
                StartCoroutine(FlashMuzzleRoutine());
            }
        }

        private IEnumerator DelayedRunEntryRoutine(float delay)
        {
            _state = EnemyCombatState.Hidden;
            yield return new WaitForSeconds(delay);
            if (!IsDefeated)
            {
                _state = EnemyCombatState.RunningToCover;
            }
        }

        private void Update()
        {
            if (_duelControlled || _state == EnemyCombatState.Hidden || _state == EnemyCombatState.Defeated) return;
            if (_playerHealth != null && _playerHealth.IsDead)
            {
                ApplyAnimParams(0f, 0f, -1.30f, -1.30f, 0f, 0.1f, 0f, 0f, 0f);
                return;
            }

            float dt = Time.deltaTime;
            _hitFlash = Mathf.MoveTowards(_hitFlash, 0f, dt * 5.5f);
            if (_staggerTimer > 0f) _staggerTimer -= dt;

            float walkAmp = 0f;
            float targetCrouch = 0f;
            float targetArm = 0f;
            float targetPeek = 0f;

            switch (_state)
            {
                case EnemyCombatState.RunningToCover:
                    TickRunningToCover(dt, out walkAmp);
                    break;

                case EnemyCombatState.TakingCover:
                    // Duck behind cover (rooftop snipers duck partially behind parapet so they don't bob wildly)
                    targetCrouch = isRooftopSniper ? 0.52f : 0.92f;
                    targetPeek = 0f;
                    FacePlayerSmooth(dt, 6f);
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        _state = EnemyCombatState.PeekingAndAiming;
                        _stateTimer = isRooftopSniper
                            ? UnityEngine.Random.Range(1.05f, 1.45f)
                            : UnityEngine.Random.Range(0.75f, 1.15f);
                    }
                    break;

                case EnemyCombatState.PeekingAndAiming:
                    // Rise up over low cover (or step sideways out of tall cover) to expose head & torso and gain Line of Sight!
                    targetCrouch = 0f;
                    targetArm = 1f;
                    targetPeek = 1f;
                    FacePlayerSmooth(dt, 10f);
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        if (HasClearLineOfSightToPlayer())
                        {
                            ExecuteEnemyShot();
                            _state = EnemyCombatState.Firing;
                            _stateTimer = 0.34f;
                        }
                        else
                        {
                            // Still blocked by an obstacle -> shift cleanly to flank spot for clear line of sight
                            RepositionToFlank();
                        }
                    }
                    break;

                case EnemyCombatState.Firing:
                    targetCrouch = 0f;
                    targetArm = 1f;
                    targetPeek = 1f;
                    FacePlayerSmooth(dt, 8f);
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        if (UnityEngine.Random.value < 0.35f && Vector3.Distance(primaryCoverSpot, secondaryFlankSpot) > 1.2f)
                        {
                            RepositionToFlank();
                        }
                        else
                        {
                            _state = EnemyCombatState.TakingCover;
                            _stateTimer = UnityEngine.Random.Range(1.35f, 2.25f);
                        }
                    }
                    break;
            }

            _crouchBlend = Mathf.MoveTowards(_crouchBlend, targetCrouch, dt * 4.2f);
            _armBlend = Mathf.MoveTowards(_armBlend, targetArm, dt * 5.2f);
            _peekBlend = Mathf.MoveTowards(_peekBlend, targetPeek, dt * 4.5f);

            // Apply lateral peek offset when stepping out around cover
            if (_state != EnemyCombatState.RunningToCover && Mathf.Abs(peekSideOffset) > 0.01f)
            {
                Vector3 peekPos = _activeCoverAnchor + new Vector3(peekSideOffset * _peekBlend, 0f, 0f);
                transform.position = Grounded(peekPos);
            }

            // Sync head & body hitboxes with crouch so crouched enemies are truly protected behind cover!
            SyncHitboxesWithCrouch(_crouchBlend);

            // Compute real 3D downward aim pitch so rooftop snipers aim DOWN at the player instead of straight ahead!
            float targetAimPitch = 0f;
            if (_playerTransform != null && _armBlend > 0.05f)
            {
                Vector3 toPlayer = (_playerTransform.position + Vector3.up * 0.05f) - (transform.position + Vector3.up * 1.45f);
                float horizDist = Mathf.Max(0.5f, new Vector2(toPlayer.x, toPlayer.z).magnitude);
                targetAimPitch = Mathf.Clamp(Mathf.Atan2(-toPlayer.y, horizDist), -0.35f, 0.85f) * _armBlend;
            }
            _aimPitchBlend = Mathf.MoveTowards(_aimPitchBlend, targetAimPitch, dt * 4.5f);

            if (weaponPivotTransform != null)
            {
                weaponPivotTransform.localRotation = Quaternion.Euler(_aimPitchBlend * Mathf.Rad2Deg, 0f, 0f);
            }

            float rightDrop = Mathf.Lerp(-1.30f, -0.35f, _armBlend);
            float rightFwd = Mathf.Lerp(0.0f, 1.35f, _armBlend);
            float forearmBend = Mathf.Lerp(0.12f, 0.20f, _armBlend);
            ApplyAnimParams(_walkPhase, walkAmp, -1.30f, rightDrop, rightFwd, forearmBend, _aimPitchBlend, _crouchBlend, _hitFlash);
        }

        private void RepositionToFlank()
        {
            _usingSecondarySpot = !_usingSecondarySpot;
            _activeCoverAnchor = Grounded(_usingSecondarySpot ? secondaryFlankSpot : primaryCoverSpot);
            _pathPoints = new[] { _activeCoverAnchor };
            _pathIndex = 0;
            BeginPathSegment(transform.position, _activeCoverAnchor);
            _state = EnemyCombatState.RunningToCover;
        }

        private void SyncHitboxesWithCrouch(float crouch)
        {
            float dropY = crouch * 0.34f;
            if (headHitboxTransform != null)
            {
                headHitboxTransform.localPosition = _headBaseLocalPos - new Vector3(0f, dropY, 0f);
            }
            if (bodyHitboxTransform != null)
            {
                bodyHitboxTransform.localPosition = _bodyBaseLocalPos - new Vector3(0f, dropY * 0.5f, 0f);
            }
        }

        private bool HasClearLineOfSightToPlayer()
        {
            if (_playerTransform == null) return false;

            Vector3 muzzle = transform.position + Vector3.up * (1.42f - _crouchBlend * 0.65f);
            Vector3 headPos = transform.position + Vector3.up * (1.68f - _crouchBlend * 0.65f);

            // 1. Enemy must actually be visible in the player's camera view (never shoot the player if invisible/off-screen!)
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 vp = cam.WorldToViewportPoint(headPos);
                if (vp.z <= 0.5f || vp.x < 0.02f || vp.x > 0.98f || vp.y < 0.02f || vp.y > 0.98f)
                {
                    return false;
                }
            }

            Vector3 target = cam != null ? cam.transform.position : (_playerTransform.position + Vector3.up * 0.05f);
            // Rooftop snipers shoot over the parapet from head/shoulder height so the roof edge below their boots doesn't block their own shots
            if (isRooftopSniper)
            {
                return IsRayUnobstructed(headPos, target);
            }
            return IsRayUnobstructed(muzzle, target) && IsRayUnobstructed(headPos, target);
        }

        private bool IsRayUnobstructed(Vector3 origin, Vector3 target)
        {
            Vector3 dir = target - origin;
            float dist = dir.magnitude;
            if (dist < 0.5f) return true;

            RaycastHit[] hits = Physics.RaycastAll(origin, dir / dist, dist - 0.35f);
            for (int i = 0; i < hits.Length; i++)
            {
                // Ignore own hitboxes & other enemies; any building, roof, terrain hill, rock outcrop, wagon or cover blocks fire!
                if (hits[i].collider.transform.IsChildOf(transform)) continue;
                if (hits[i].collider.GetComponentInParent<OutlawTarget>() != null) continue;
                return false;
            }
            return true;
        }

        private void TickRunningToCover(float dt, out float walkAmp)
        {
            walkAmp = 0f;
            if (_pathPoints == null || _pathIndex >= _pathPoints.Length)
            {
                EnterCoverState();
                return;
            }

            Vector3 target = _pathPoints[_pathIndex];
            Vector3 toTarget = target - transform.position;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;

            if (dist < 0.25f)
            {
                if (isRooftopSniper)
                {
                    transform.position = new Vector3(target.x, target.y, target.z);
                }
                _pathIndex++;
                if (_pathIndex >= _pathPoints.Length)
                {
                    EnterCoverState();
                }
                else
                {
                    BeginPathSegment(transform.position, _pathPoints[_pathIndex]);
                }
                return;
            }

            Vector3 dir = toTarget / dist;
            float moveStep = Mathf.Min(runSpeed * dt, dist);
            Vector3 nextPos = transform.position + dir * moveStep;
            if (isRooftopSniper)
            {
                // Follow the exact roof slope smoothly between each raycasted rooftop waypoint!
                float remDist = Mathf.Max(0f, dist - moveStep);
                float segT = Mathf.Clamp01(1f - (remDist / _segHorizLength));
                nextPos.y = Mathf.Lerp(_segStartPos.y, target.y, segT);
                transform.position = nextPos;
            }
            else
            {
                transform.position = Grounded(nextPos);
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 9f);

            // Sync walk phase strictly to distance moved so feet NEVER slide!
            _walkPhase += moveStep * 3.8f;
            walkAmp = 0.62f;
        }

        private void EnterCoverState()
        {
            _state = EnemyCombatState.TakingCover;
            _stateTimer = UnityEngine.Random.Range(0.70f, 1.30f);
        }

        private void FacePlayerSmooth(float dt, float speed)
        {
            if (_playerTransform == null) return;
            Vector3 dir = _playerTransform.position - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                if (_staggerTimer > 0f)
                {
                    targetRot *= Quaternion.Euler(-14f * (_staggerTimer / 0.18f), 0f, 0f);
                }
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * speed);
            }
        }

        private void ExecuteEnemyShot()
        {
            if (_enemyShotClip != null && _audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.92f, 1.08f);
                _audioSource.PlayOneShot(_enemyShotClip, 0.78f);
            }

            if (muzzleFlashObject != null)
            {
                StartCoroutine(FlashMuzzleRoutine());
            }

            float hitChance = isBoss ? 0.78f : 0.62f;
            if (_playerHealth != null && !_playerHealth.IsDead && UnityEngine.Random.value <= hitChance)
            {
                _playerHealth.ApplyDamage(shotDamage);
            }
        }

        private IEnumerator FlashMuzzleRoutine()
        {
            muzzleFlashObject.SetActive(true);
            yield return new WaitForSeconds(0.08f);
            if (muzzleFlashObject != null) muzzleFlashObject.SetActive(false);
        }

        public bool TakeHit(int damage, bool isHeadshot)
        {
            if (IsDefeated || _state == EnemyCombatState.Hidden) return false;

            int finalDamage = isHeadshot ? maxHealth : Mathf.Max(1, damage);
            _currentHealth -= finalDamage;
            _hitFlash = 1.0f;
            _staggerTimer = 0.20f;

            // Play a realistic short male Western pain grunt ('hmph', 'ugh', 'argh') on hit!
            if (hurtGruntClips != null && hurtGruntClips.Length > 0 && _audioSource != null)
            {
                AudioClip grunt = hurtGruntClips[UnityEngine.Random.Range(0, hurtGruntClips.Length)];
                if (grunt != null)
                {
                    _audioSource.pitch = UnityEngine.Random.Range(0.90f, 1.10f);
                    _audioSource.PlayOneShot(grunt, isHeadshot ? 0.72f : 0.85f);
                }
            }

            if (_currentHealth <= 0)
            {
                _state = EnemyCombatState.Defeated;
                if (muzzleFlashObject != null) muzzleFlashObject.SetActive(false);
                DisableHitboxes();
                StartCoroutine(isRooftopSniper ? RooftopDeathFallRoutine() : GroundDeathCollapseRoutine());
                OnDefeated?.Invoke(this);
            }
            return true;
        }

        private void DisableHitboxes()
        {
            Collider[] cols = GetComponentsInChildren<Collider>();
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = false;
            }
        }

        private void ApplyAnimParams(float walkPhase, float walkAmp, float leftDrop, float rightDrop, float rightFwd, float forearmBend, float aimPitch, float crouch, float hitFlash)
        {
            if (_renderers == null || _mpb == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] == null) continue;
                _renderers[i].GetPropertyBlock(_mpb);
                _mpb.SetFloat(PropWalkPhase, walkPhase);
                _mpb.SetFloat(PropWalkAmp, walkAmp);
                _mpb.SetFloat(PropLeftArmDrop, leftDrop);
                _mpb.SetFloat(PropRightArmDrop, rightDrop);
                _mpb.SetFloat(PropRightArmFwd, rightFwd);
                _mpb.SetFloat(PropRightForearmBend, forearmBend);
                _mpb.SetFloat(PropAimPitch, aimPitch);
                _mpb.SetFloat(PropCrouch, crouch);
                _mpb.SetFloat(PropHitFlash, hitFlash);
                _renderers[i].SetPropertyBlock(_mpb);
            }
        }

        private Vector3 Grounded(Vector3 pos)
        {
            if (isRooftopSniper)
            {
                // Preserve each rooftop waypoint's exact raycasted slope Y height!
                return pos;
            }
            if (_terrain != null)
            {
                pos.y = _terrain.SampleHeight(pos) + _terrain.transform.position.y - 0.02f;
            }
            return pos;
        }

        private IEnumerator GroundDeathCollapseRoutine()
        {
            int fallVar = UnityEngine.Random.Range(0, 3);
            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;
            float groundY = (_terrain != null)
                ? _terrain.SampleHeight(startPos) + _terrain.transform.position.y
                : startPos.y;

            // Stage 1 (0.18s): Impact jolt + knees buckle + arms relax inward (never T-pose!)
            Vector3 staggerDir = (-transform.forward + transform.right * (fallVar == 0 ? 0.35f : (fallVar == 1 ? -0.35f : 0.65f))).normalized;
            Vector3 midPos = startPos + staggerDir * 0.24f;
            Quaternion midRot = startRot * (fallVar == 1
                ? Quaternion.Euler(14f, -10f, -8f)
                : Quaternion.Euler(-16f, fallVar == 0 ? 12f : -14f, fallVar == 2 ? -14f : 8f));

            float startCrouch = _crouchBlend;
            float e = 0f;
            while (e < 0.18f)
            {
                e += Time.deltaTime;
                float u = Mathf.Clamp01(e / 0.18f);
                float smooth = u * u * (3f - 2f * u);
                float crouchNow = Mathf.Lerp(startCrouch, 0.62f, smooth);
                ApplyAnimParams(0f, 0f, -1.36f, -1.32f, 0.24f, 0.55f, 0f, crouchNow, Mathf.Lerp(1f, 0.3f, u));
                transform.position = Vector3.Lerp(startPos, midPos, smooth);
                transform.rotation = Quaternion.Slerp(startRot, midRot, smooth);
                yield return null;
            }

            // Stage 2 (0.36s): Accelerating gravity crumple into 1 of 3 organic ground poses
            Vector3 fallSlide = staggerDir * (fallVar == 1 ? 0.38f : 0.55f);
            Vector3 endPos = new Vector3(midPos.x + fallSlide.x, groundY + 0.12f, midPos.z + fallSlide.z);
            Quaternion endRot = fallVar switch
            {
                0 => startRot * Quaternion.Euler(-85f, 22f, 24f),   // Backward-right sprawl
                1 => startRot * Quaternion.Euler(84f, -24f, -28f),  // Forward-left knee crumple
                _ => startRot * Quaternion.Euler(18f, 36f, -86f)    // Sideways spin-slump
            };
            float finalCrouch = (fallVar == 1) ? 0.58f : 0.34f;

            e = 0f;
            while (e < 0.36f)
            {
                e += Time.deltaTime;
                float u = Mathf.Clamp01(e / 0.36f);
                float grav = u * u; // Accelerating fall under gravity
                ApplyAnimParams(0f, 0f, -1.40f, -1.36f, 0.28f, 0.62f, 0f, Mathf.Lerp(0.62f, finalCrouch, grav), 0f);
                transform.position = Vector3.Lerp(midPos, endPos, grav);
                transform.rotation = Quaternion.Slerp(midRot, endRot, grav);
                yield return null;
            }

            // Stage 3 (0.14s): Soft dust impact thud + subtle damped settle bounce
            if (bodyFallClip != null && _audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.88f, 1.08f);
                _audioSource.PlayOneShot(bodyFallClip, 0.42f);
            }
            e = 0f;
            while (e < 0.14f)
            {
                e += Time.deltaTime;
                float u = Mathf.Clamp01(e / 0.14f);
                float bounce = Mathf.Sin(u * Mathf.PI) * 0.06f * (1f - u * 0.5f);
                transform.position = endPos + Vector3.up * bounce;
                yield return null;
            }
            transform.position = endPos;

            yield return new WaitForSeconds(1.35f);
            gameObject.SetActive(false);
        }

        private IEnumerator RooftopDeathFallRoutine()
        {
            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;

            // Determine outward direction toward the street so the body clears the roof eaves cleanly
            Vector3 outward = roofFallOutwardDir;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f)
            {
                outward = (_playerTransform != null)
                    ? (_playerTransform.position - startPos)
                    : transform.forward;
                outward.y = 0f;
            }
            outward = outward.sqrMagnitude > 0.01f ? outward.normalized : Vector3.left;

            // Stage 1 (0.28s): Dramatic hit stagger over the roof ledge, pitching forward
            Vector3 ledgePos = startPos + outward * 2.15f + Vector3.up * 0.12f;
            Quaternion tipRot = Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Euler(58f, 14f, 18f);

            float e = 0f;
            while (e < 0.28f)
            {
                e += Time.deltaTime;
                float u = Mathf.Clamp01(e / 0.28f);
                float smooth = u * u * (3f - 2f * u);
                ApplyAnimParams(0f, 0f, -0.75f, -0.65f, 0.55f, 0.65f, 0f, Mathf.Lerp(_crouchBlend, 0.42f, smooth), Mathf.Lerp(1f, 0.25f, u));
                transform.position = Vector3.Lerp(startPos, ledgePos, smooth);
                transform.rotation = Quaternion.Slerp(startRot, tipRot, smooth);
                yield return null;
            }

            // Stage 2: Realistic limp ragdoll tumble — if this building has a balcony (Saloon), randomly either:
            //   (A) Slump & lie FLUSH on the wooden balcony planks (zero floating!), OR
            //   (B) Strike the balcony edge, slump/roll limp over the wooden railing, and tumble down into the street!
            Vector3 pos = transform.position;
            float vy = -1.2f;
            float horizSpeed = 2.45f;
            const float gravity = 15.2f;
            float spinSign = (UnityEngine.Random.value < 0.5f) ? 1f : -1f;
            float pitchRate = 225f;
            float rollRate = 125f * spinSign;
            float yawRate = 60f * spinSign;

            bool hasBalcony = balconyLandingY > 1.0f;
            bool stayOnBalcony = hasBalcony && (UnityEngine.Random.value < 0.5f);
            bool rolledOffBalcony = false;

            float groundY = (_terrain != null)
                ? _terrain.SampleHeight(pos) + _terrain.transform.position.y
                : 0f;
            float targetFloorY = stayOnBalcony ? balconyLandingY : groundY;

            float safetyTimer = 0f;
            while (pos.y > targetFloorY + 0.04f && safetyTimer < 3.4f)
            {
                float dt = Time.deltaTime;
                safetyTimer += dt;
                vy -= gravity * dt;
                pos += outward * (horizSpeed * dt);
                pos.y += vy * dt;
                horizSpeed = Mathf.Max(0.75f, horizSpeed - dt * 0.9f);

                if (!stayOnBalcony && _terrain != null)
                {
                    targetFloorY = _terrain.SampleHeight(pos) + _terrain.transform.position.y;
                }

                // Dynamic limp ragdoll limb curling & arm flailing during fall (NEVER a stiff board!)
                float limpCrouch = 0.48f + Mathf.Sin(safetyTimer * 8.5f) * 0.22f;
                float leftFlail = -0.85f + Mathf.Sin(safetyTimer * 10.5f) * 0.45f;
                float rightFlail = -0.80f + Mathf.Cos(safetyTimer * 9.5f) * 0.45f;
                ApplyAnimParams(0f, 0f, leftFlail, rightFlail, 0.35f, 0.72f, 0f, limpCrouch, 0f);

                // Variant B: Hit the 2nd-floor balcony railing -> limp forward tip-over & roll down to street (no pogo-stick bounce!)
                if (hasBalcony && !stayOnBalcony && !rolledOffBalcony && pos.y <= balconyLandingY + 0.14f)
                {
                    rolledOffBalcony = true;
                    pos.y = balconyLandingY + 0.14f;
                    vy = 0.75f;          // Subtle tip-over off the railing, NOT a stiff vertical bounce!
                    horizSpeed = 3.25f;  // Carries limp body cleanly past the balcony rail
                    pitchRate = 295f;
                    rollRate = -195f * spinSign;
                    if (bodyFallClip != null && _audioSource != null)
                    {
                        _audioSource.pitch = 1.08f;
                        _audioSource.PlayOneShot(bodyFallClip, 0.65f);
                    }
                }

                transform.position = pos;
                transform.Rotate(pitchRate * dt, yawRate * dt, rollRate * dt, Space.Self);
                yield return null;
            }

            // Stage 3: Rest FLUSH on the balcony planks or dusty street (sunk slightly so zero levitation gap!)
            float flushOffset = stayOnBalcony ? -0.06f : 0.08f;
            Vector3 impactPos = new Vector3(pos.x, targetFloorY + flushOffset, pos.z);
            transform.position = impactPos;
            Quaternion impactRot = transform.rotation;
            Quaternion flatRot = Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Euler(89f, 26f * spinSign, 18f * spinSign);

            if (bodyFallClip != null && _audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.84f, 0.98f);
                _audioSource.PlayOneShot(bodyFallClip, 0.88f);
            }

            ApplyAnimParams(0f, 0f, -1.42f, -1.38f, 0.22f, 0.68f, 0f, 0.42f, 0f);

            e = 0f;
            while (e < 0.24f)
            {
                e += Time.deltaTime;
                float u = Mathf.Clamp01(e / 0.24f);
                float settleY = Mathf.Sin(u * Mathf.PI) * 0.08f * (1f - u * 0.6f);
                transform.position = impactPos + outward * (u * (stayOnBalcony ? 0.15f : 0.35f)) + Vector3.up * settleY;
                transform.rotation = Quaternion.Slerp(impactRot, flatRot, u);
                yield return null;
            }
            transform.position = impactPos + outward * (stayOnBalcony ? 0.15f : 0.35f);
            transform.rotation = flatRot;

            yield return new WaitForSeconds(2.0f);
            gameObject.SetActive(false);
        }
    }
}
