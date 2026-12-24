using System;
using System.Collections;
using UnityEngine;

namespace Dustland.Gameplay
{
    /// <summary>
    /// First-person weapon controller implementing IWeaponController (default: 6-shot Colt .45).
    /// Supports configurable WeaponConfigSO for future weapons with different capacities & reload times.
    /// </summary>
    public class FirstPersonColtController : MonoBehaviour, IWeaponController
    {
        [Header("Configuration")]
        [SerializeField] private WeaponConfigSO weaponConfig;
        [SerializeField] private AudioClip bulletInsertClip;
        [SerializeField] private int defaultMagazineCapacity = 6;
        [SerializeField] private float defaultReloadDuration = 1.55f;
        [SerializeField] private float defaultFireCooldown = 0.28f;

        [Header("Pose")]
        [SerializeField] private Vector3 restLocalPosition = new Vector3(0.24f, -0.22f, 0.46f);
        [SerializeField] private Vector3 restLocalEuler = new Vector3(2f, -3f, 0f);
        [SerializeField] private Vector3 holsteredOffset = new Vector3(0.10f, -0.42f, -0.10f);

        [Header("Recoil & Flash")]
        [SerializeField] private GameObject muzzleFlashObject;
        [SerializeField] private float recoilBackDistance = 0.075f;
        [SerializeField] private float recoilPitchKick = -20f;
        [SerializeField] private float recoilRecoverySpeed = 10f;

        public string WeaponId => weaponConfig != null ? weaponConfig.weaponId : "colt_1";
        public int MagazineCapacity => weaponConfig != null ? Mathf.Max(1, weaponConfig.magazineCapacity) : defaultMagazineCapacity;
        public int CurrentAmmo { get; private set; }
        public bool IsReloading { get; private set; }
        public bool CanFire => _isDrawn && !IsReloading && CurrentAmmo > 0 && Time.time >= _nextFireTime;

        public event Action<int, int, bool> OnAmmoChanged;

        private bool _isDrawn;
        private bool _isWalking;
        private float _drawBlend;
        private float _recoilAmount;
        private float _reloadDipBlend;
        private float _nextFireTime;
        private Coroutine _flashRoutine;
        private Coroutine _reloadRoutine;
        private AudioSource _weaponAudio;

        private void Awake()
        {
            _weaponAudio = gameObject.AddComponent<AudioSource>();
            _weaponAudio.playOnAwake = false;
            _weaponAudio.spatialBlend = 0f;

            CurrentAmmo = MagazineCapacity;
            if (muzzleFlashObject != null)
            {
                muzzleFlashObject.SetActive(false);
            }
            SetHolsteredImmediate();
        }

        public void SetHolsteredImmediate()
        {
            _isDrawn = false;
            _drawBlend = 0f;
            transform.localPosition = restLocalPosition + holsteredOffset;
            transform.localRotation = Quaternion.Euler(restLocalEuler + new Vector3(38f, 0f, 0f));
            gameObject.SetActive(false);
        }

        public void DrawWeapon()
        {
            gameObject.SetActive(true);
            _isDrawn = true;
            CurrentAmmo = MagazineCapacity;
            IsReloading = false;
            NotifyAmmo();
        }

        public void SetWalking(bool walking)
        {
            _isWalking = walking;
        }

        public void TryFire(Ray aimRay)
        {
            TryConsumeShot();
        }

        public bool TryConsumeShot(AudioClip fallbackShotClip = null, AudioClip fallbackReloadClip = null)
        {
            if (!_isDrawn || IsReloading) return false;
            if (Time.time < _nextFireTime) return false;

            if (CurrentAmmo <= 0)
            {
                StartReload(fallbackReloadClip);
                return false;
            }

            CurrentAmmo--;
            float cd = weaponConfig != null ? weaponConfig.fireCooldownSeconds : defaultFireCooldown;
            _nextFireTime = Time.time + cd;

            AudioClip shotClip = (weaponConfig != null && weaponConfig.fireClip != null) ? weaponConfig.fireClip : fallbackShotClip;
            if (shotClip != null && _weaponAudio != null)
            {
                _weaponAudio.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                _weaponAudio.PlayOneShot(shotClip, 1.0f);
            }

            PlayFireRecoil();
            NotifyAmmo();

            // Auto-reload cleanly once the 6-shot cylinder is empty
            if (CurrentAmmo <= 0)
            {
                StartReload(fallbackReloadClip);
            }
            return true;
        }

        public void Reload()
        {
            StartReload(null);
        }

        public void StartReload(AudioClip fallbackReloadClip = null)
        {
            if (!_isDrawn || IsReloading || CurrentAmmo >= MagazineCapacity) return;
            if (_reloadRoutine != null) StopCoroutine(_reloadRoutine);
            _reloadRoutine = StartCoroutine(ReloadRoutine(fallbackReloadClip));
        }

        private IEnumerator ReloadRoutine(AudioClip fallbackReloadClip)
        {
            IsReloading = true;
            NotifyAmmo();

            int missingBullets = Mathf.Max(1, MagazineCapacity - CurrentAmmo);
            float fullDuration = weaponConfig != null ? weaponConfig.reloadDurationSeconds : defaultReloadDuration;
            float perBulletSec = Mathf.Max(0.18f, fullDuration / Mathf.Max(1, MagazineCapacity));

            // Brief cylinder-open motion
            yield return new WaitForSeconds(0.12f);

            // Load ONE bullet at a time: proportional sound clicks AND proportional reload duration!
            for (int i = 0; i < missingBullets; i++)
            {
                if (bulletInsertClip != null && _weaponAudio != null)
                {
                    _weaponAudio.pitch = 0.94f + 0.025f * i;
                    _weaponAudio.PlayOneShot(bulletInsertClip, 0.90f);
                }
                else if (i == 0 && _weaponAudio != null)
                {
                    AudioClip clip = (weaponConfig != null && weaponConfig.reloadClip != null) ? weaponConfig.reloadClip : fallbackReloadClip;
                    if (clip != null)
                    {
                        _weaponAudio.pitch = 1.0f;
                        _weaponAudio.PlayOneShot(clip, 0.85f);
                    }
                }

                yield return new WaitForSeconds(perBulletSec);
                CurrentAmmo = Mathf.Min(MagazineCapacity, CurrentAmmo + 1);
                NotifyAmmo();
            }

            // Brief cylinder-close snap
            yield return new WaitForSeconds(0.08f);
            CurrentAmmo = MagazineCapacity;
            IsReloading = false;
            NotifyAmmo();
        }

        private void NotifyAmmo()
        {
            OnAmmoChanged?.Invoke(CurrentAmmo, MagazineCapacity, IsReloading);
        }

        public void PlayFireRecoil()
        {
            if (!_isDrawn) return;
            _recoilAmount = 1f;

            if (muzzleFlashObject != null)
            {
                if (_flashRoutine != null) StopCoroutine(_flashRoutine);
                _flashRoutine = StartCoroutine(MuzzleFlashRoutine());
            }
        }

        private IEnumerator MuzzleFlashRoutine()
        {
            muzzleFlashObject.SetActive(true);
            muzzleFlashObject.transform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 360f));
            yield return new WaitForSeconds(0.06f);
            muzzleFlashObject.SetActive(false);
        }

        private void Update()
        {
            if (!_isDrawn) return;

            float dt = Time.deltaTime;
            _drawBlend = Mathf.MoveTowards(_drawBlend, 1f, dt * 2.6f);
            float smoothDraw = Mathf.SmoothStep(0f, 1f, _drawBlend);

            float targetReloadDip = IsReloading ? 1f : 0f;
            _reloadDipBlend = Mathf.MoveTowards(_reloadDipBlend, targetReloadDip, dt * 4.5f);
            float smoothReload = Mathf.SmoothStep(0f, 1f, _reloadDipBlend);

            _recoilAmount = Mathf.MoveTowards(_recoilAmount, 0f, dt * recoilRecoverySpeed);

            float t = Time.time;
            float bobAmp = _isWalking ? 0.012f : 0.0035f;
            float bobFreq = _isWalking ? 6.5f : 1.6f;
            Vector3 bobOffset = new Vector3(
                Mathf.Sin(t * bobFreq * 0.5f) * bobAmp,
                Mathf.Abs(Mathf.Cos(t * bobFreq * 0.5f)) * bobAmp * 0.8f,
                0f
            );

            Vector3 basePos = Vector3.Lerp(restLocalPosition + holsteredOffset, restLocalPosition, smoothDraw);
            Vector3 reloadPos = new Vector3(-0.04f, -0.16f, -0.04f) * smoothReload;
            Vector3 recoilPos = new Vector3(0f, _recoilAmount * 0.022f, -_recoilAmount * recoilBackDistance);
            transform.localPosition = basePos + bobOffset + recoilPos + reloadPos;

            Vector3 baseEuler = Vector3.Lerp(restLocalEuler + new Vector3(38f, 0f, 0f), restLocalEuler, smoothDraw);
            Vector3 reloadEuler = new Vector3(32f, -24f, 18f) * smoothReload;
            Vector3 recoilEuler = new Vector3(_recoilAmount * recoilPitchKick, 0f, 0f);
            transform.localRotation = Quaternion.Euler(baseEuler + recoilEuler + reloadEuler);
        }
    }
}
