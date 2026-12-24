using System.Collections;
using Dustland.Core;
using Dustland.Managers;
using UnityEngine;

namespace Dustland.Audio
{
    /// <summary>
    /// Centralized audio system handling looping music ("Dust and Steel.mp3"),
    /// desert ambience (wind, tumbleweed), UI SFX, and future gameplay SFX channels.
    /// Ensures smooth fades and never restarts music unnecessarily on UI screen changes.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        private AudioSource _musicSourceA;
        private AudioSource _musicSourceB;
        private AudioSource _activeMusicSource;
        private AudioSource _ambienceSource;
        private AudioSource _uiSfxSource;
        private AudioSource _gameplaySfxSource;

        private SettingsManager _settings;
        private GameSettingsSO _config;
        private Coroutine _musicFadeCoroutine;
        private Coroutine _ambienceFadeCoroutine;

        // Synthesized subtle procedural Western UI click/hover clips when no external SFX clip is assigned
        private AudioClip _defaultUiHoverClip;
        private AudioClip _defaultUiClickClip;

        public AudioClip CurrentMusicClip => _activeMusicSource != null ? _activeMusicSource.clip : null;

        public void Initialize(SettingsManager settings, GameSettingsSO config)
        {
            _settings = settings;
            _config = config;

            _musicSourceA = CreateChannel("MusicChannel_A", loop: true);
            _musicSourceB = CreateChannel("MusicChannel_B", loop: true);
            _activeMusicSource = _musicSourceA;

            _ambienceSource = CreateChannel("AmbienceChannel_DesertWind", loop: true);
            _uiSfxSource = CreateChannel("UISfxChannel", loop: false);
            _gameplaySfxSource = CreateChannel("GameplaySfxChannel", loop: false);

            GenerateSubtleWesternUiClips();

            if (_settings != null)
            {
                _settings.OnAudioSettingsChanged += ApplyVolumes;
            }
            ApplyVolumes();
        }

        private void OnDestroy()
        {
            if (_settings != null)
            {
                _settings.OnAudioSettingsChanged -= ApplyVolumes;
            }
        }

        private AudioSource CreateChannel(string channelName, bool loop)
        {
            var go = new GameObject(channelName);
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = loop;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        public void PlayMainMenuMusic(float fadeDuration = -1f)
        {
            if (_config == null || _config.mainMenuMusic == null)
            {
                Debug.LogWarning("[AudioManager] Main menu music clip not assigned in GameSettingsSO.");
                return;
            }

            // Ensure ONLY "Dust and Steel.mp3" plays on the Main Menu (no overlapping ambience track)
            if (_ambienceFadeCoroutine != null)
            {
                StopCoroutine(_ambienceFadeCoroutine);
                _ambienceFadeCoroutine = null;
            }
            if (_ambienceSource != null && _ambienceSource.isPlaying)
            {
                _ambienceSource.Stop();
                _ambienceSource.volume = 0f;
            }

            float duration = fadeDuration >= 0f ? fadeDuration : (_config != null ? _config.musicFadeDuration : 1.25f);
            PlayMusic(_config.mainMenuMusic, duration);
        }

        public void PlayMusic(AudioClip clip, float fadeDuration = 1.25f)
        {
            if (clip == null) return;

            // Do not restart music if the exact same track is already playing
            if (_activeMusicSource != null && _activeMusicSource.clip == clip && _activeMusicSource.isPlaying)
            {
                return;
            }

            if (_musicFadeCoroutine != null)
            {
                StopCoroutine(_musicFadeCoroutine);
            }

            _musicFadeCoroutine = StartCoroutine(CrossfadeMusicRoutine(clip, Mathf.Max(0.05f, fadeDuration)));
        }

        public void StopMusic(float fadeDuration = 0.35f)
        {
            if (_musicFadeCoroutine != null)
            {
                StopCoroutine(_musicFadeCoroutine);
                _musicFadeCoroutine = null;
            }
            if (_activeMusicSource != null && _activeMusicSource.isPlaying)
            {
                _musicFadeCoroutine = StartCoroutine(FadeOutMusicRoutine(_activeMusicSource, Mathf.Max(0.05f, fadeDuration)));
            }
        }

        private IEnumerator FadeOutMusicRoutine(AudioSource src, float duration)
        {
            float startVol = src.volume;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                src.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }
            src.Stop();
            src.clip = null;
            src.volume = 0f;
        }

        public void PlayAmbience(AudioClip clip, float fadeDuration = 1.5f)
        {
            if (clip == null || _ambienceSource == null) return;
            if (_ambienceSource.clip == clip && _ambienceSource.isPlaying) return;

            if (_ambienceFadeCoroutine != null)
            {
                StopCoroutine(_ambienceFadeCoroutine);
            }
            _ambienceFadeCoroutine = StartCoroutine(FadeAmbienceRoutine(clip, Mathf.Max(0.05f, fadeDuration)));
        }

        public void PlayUiHover(AudioClip overrideClip = null)
        {
            AudioClip clip = overrideClip != null ? overrideClip : _defaultUiHoverClip;
            if (clip != null && _uiSfxSource != null)
            {
                _uiSfxSource.PlayOneShot(clip, EffectiveSfxVolume() * 0.35f);
            }
        }

        public void PlayUiClick(AudioClip overrideClip = null)
        {
            AudioClip clip = overrideClip != null ? overrideClip : _defaultUiClickClip;
            if (clip != null && _uiSfxSource != null)
            {
                _uiSfxSource.PlayOneShot(clip, EffectiveSfxVolume() * 0.65f);
            }
        }

        /// <summary>Reserved for future tumbleweed rustle, gunshot, reload, and gameplay SFX.</summary>
        public void PlayGameplaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (clip != null && _gameplaySfxSource != null)
            {
                _gameplaySfxSource.PlayOneShot(clip, EffectiveSfxVolume() * Mathf.Clamp01(volumeScale));
            }
        }

        private IEnumerator CrossfadeMusicRoutine(AudioClip nextClip, float duration)
        {
            AudioSource outgoing = _activeMusicSource;
            AudioSource incoming = (_activeMusicSource == _musicSourceA) ? _musicSourceB : _musicSourceA;
            _activeMusicSource = incoming;

            incoming.clip = nextClip;
            incoming.loop = true;
            incoming.volume = 0f;
            incoming.Play();

            float startOutVol = outgoing.isPlaying ? outgoing.volume : 0f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float targetVol = EffectiveMusicVolume();
                incoming.volume = Mathf.Lerp(0f, targetVol, t);
                if (outgoing.isPlaying)
                {
                    outgoing.volume = Mathf.Lerp(startOutVol, 0f, t);
                }
                yield return null;
            }

            incoming.volume = EffectiveMusicVolume();
            if (outgoing.isPlaying)
            {
                outgoing.Stop();
                outgoing.volume = 0f;
            }
        }

        private IEnumerator FadeAmbienceRoutine(AudioClip nextClip, float duration)
        {
            _ambienceSource.clip = nextClip;
            _ambienceSource.loop = true;
            _ambienceSource.volume = 0f;
            _ambienceSource.Play();

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                _ambienceSource.volume = Mathf.Lerp(0f, EffectiveAmbienceVolume(), t);
                yield return null;
            }
            _ambienceSource.volume = EffectiveAmbienceVolume();
        }

        private void ApplyVolumes()
        {
            if (_activeMusicSource != null && _activeMusicSource.isPlaying)
                _activeMusicSource.volume = EffectiveMusicVolume();

            if (_ambienceSource != null && _ambienceSource.isPlaying)
                _ambienceSource.volume = EffectiveAmbienceVolume();
        }

        private float EffectiveMusicVolume()
        {
            if (_settings == null) return 0.72f;
            return _settings.MasterVolume * _settings.MusicVolume;
        }

        private float EffectiveAmbienceVolume()
        {
            if (_settings == null) return 0.35f;
            return _settings.MasterVolume * _settings.AmbienceVolume;
        }

        private float EffectiveSfxVolume()
        {
            if (_settings == null) return 0.85f;
            return _settings.MasterVolume * _settings.SfxVolume;
        }

        private void GenerateSubtleWesternUiClips()
        {
            // Subtle muted woody/brass tick for hover and click so buttons feel tactile immediately
            _defaultUiHoverClip = CreateSoftTickClip("UI_HoverTick", 0.045f, 520f, 340f, 0.25f);
            _defaultUiClickClip = CreateSoftTickClip("UI_ClickTick", 0.085f, 320f, 150f, 0.45f);
        }

        private static AudioClip CreateSoftTickClip(string clipName, float durationSec, float startFreq, float endFreq, float gain)
        {
            int sampleRate = 22050;
            int count = Mathf.Max(64, Mathf.RoundToInt(sampleRate * durationSec));
            float[] samples = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)count;
                float env = Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.4f)) * Mathf.Exp(-t * 5.5f);
                float freq = Mathf.Lerp(startFreq, endFreq, t);
                phase += (2f * Mathf.PI * freq) / sampleRate;
                samples[i] = Mathf.Sin(phase) * env * gain;
            }
            AudioClip clip = AudioClip.Create(clipName, count, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
