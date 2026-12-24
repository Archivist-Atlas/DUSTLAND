using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Dustland.Gameplay
{
    /// <summary>
    /// Manages player HP, smooth Western health bar UI, red damage vignette flash,
    /// hurt SFX, and triggers the cinematic first-person death sequence when HP reaches 0.
    /// </summary>
    public class PlayerHealthController : MonoBehaviour
    {
        [Header("Health Config")]
        [SerializeField] private int maxHealth = 100;

        [Header("HUD")]
        [SerializeField] private Image healthFillImage;
        [SerializeField] private TMP_Text healthLabelText;
        [SerializeField] private Image damageFlashOverlay;

        [Header("Audio")]
        [SerializeField] private AudioClip playerHurtClip;

        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsDead { get; private set; }

        public event Action OnPlayerDied;

        private AudioSource _audioSource;
        private float _displayedFill = 1f;
        private float _targetFill = 1f;
        private Coroutine _damageFlashRoutine;

        private void Awake()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;

            CurrentHealth = Mathf.Max(1, maxHealth);
            _displayedFill = 1f;
            _targetFill = 1f;
            IsDead = false;

            if (damageFlashOverlay != null)
            {
                Color c = damageFlashOverlay.color;
                c.a = 0f;
                damageFlashOverlay.color = c;
            }
            RefreshHealthText();
        }

        private void Update()
        {
            if (healthFillImage != null)
            {
                _displayedFill = Mathf.Lerp(_displayedFill, _targetFill, 1f - Mathf.Exp(-10f * Time.deltaTime));
                healthFillImage.fillAmount = _displayedFill;
                healthFillImage.color = Color.Lerp(
                    new Color(0.85f, 0.14f, 0.10f, 1f),
                    new Color(0.76f, 0.24f, 0.14f, 1f),
                    _displayedFill
                );
            }
        }

        public void ApplyDamage(int amount)
        {
            if (IsDead || amount <= 0) return;

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            _targetFill = CurrentHealth / (float)Mathf.Max(1, maxHealth);
            RefreshHealthText();

            if (playerHurtClip != null && _audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.94f, 1.06f);
                _audioSource.PlayOneShot(playerHurtClip, 0.85f);
            }

            if (damageFlashOverlay != null)
            {
                if (_damageFlashRoutine != null) StopCoroutine(_damageFlashRoutine);
                _damageFlashRoutine = StartCoroutine(DamageFlashRoutine());
            }

            if (CurrentHealth <= 0)
            {
                IsDead = true;
                OnPlayerDied?.Invoke();
            }
        }

        public void RestoreFullHealth()
        {
            if (IsDead) return;
            CurrentHealth = maxHealth;
            _targetFill = 1f;
            RefreshHealthText();
        }

        public bool Heal(int amount, AudioClip healClip = null)
        {
            if (IsDead || amount <= 0 || CurrentHealth >= maxHealth) return false;

            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            _targetFill = CurrentHealth / (float)Mathf.Max(1, maxHealth);
            RefreshHealthText();

            if (healClip != null && _audioSource != null)
            {
                _audioSource.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
                _audioSource.PlayOneShot(healClip, 0.80f);
            }

            if (damageFlashOverlay != null)
            {
                if (_damageFlashRoutine != null) StopCoroutine(_damageFlashRoutine);
                _damageFlashRoutine = StartCoroutine(HealFlashRoutine());
            }
            return true;
        }

        private void RefreshHealthText()
        {
            if (healthLabelText != null)
            {
                healthLabelText.text = $"{CurrentHealth} / {maxHealth}";
            }
        }

        private IEnumerator HealFlashRoutine()
        {
            float e = 0f;
            while (e < 0.36f)
            {
                e += Time.deltaTime;
                float a = (1f - Mathf.Clamp01(e / 0.36f)) * 0.28f;
                damageFlashOverlay.color = new Color(0.28f, 0.72f, 0.24f, a);
                yield return null;
            }
            damageFlashOverlay.color = new Color(0.28f, 0.72f, 0.24f, 0f);
        }

        private IEnumerator DamageFlashRoutine()
        {
            float e = 0f;
            while (e < 0.32f)
            {
                e += Time.deltaTime;
                float a = (1f - Mathf.Clamp01(e / 0.32f)) * 0.48f;
                damageFlashOverlay.color = new Color(0.75f, 0.06f, 0.04f, a);
                yield return null;
            }
            damageFlashOverlay.color = new Color(0.75f, 0.06f, 0.04f, 0f);
        }
    }
}
