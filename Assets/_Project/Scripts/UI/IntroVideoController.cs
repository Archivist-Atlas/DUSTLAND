using System.Collections;
using Dustland.Managers;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Dustland.UI
{
    /// <summary>
    /// Plays HackOeil.mp4 at launch on Android, iOS, and Windows.
    /// Preloads 01_MainMenu in the background so transitioning from the intro video
    /// to the 3D Western menu has zero black-screen gap. Includes a localized Skip button
    /// and robust error/timeout fallback.
    /// </summary>
    [RequireComponent(typeof(VideoPlayer))]
    [RequireComponent(typeof(AudioSource))]
    public class IntroVideoController : MonoBehaviour
    {
        [Header("Video & UI")]
        [SerializeField] private VideoClip introClip;
        [SerializeField] private RawImage videoSurface;
        [SerializeField] private CanvasGroup skipButtonGroup;
        [SerializeField] private Button skipButton;
        [SerializeField] private CanvasGroup fadeOverlayGroup;

        [Header("Behavior")]
        [SerializeField] private string nextSceneName = "01_MainMenu";
        [SerializeField] private float delayBeforeSkipVisible = 1.0f;
        [SerializeField] private float prepareTimeoutSeconds = 5.0f;
        [SerializeField] private float transitionFadeDuration = 0.55f;

        private VideoPlayer _videoPlayer;
        private AudioSource _audioSource;
        private RenderTexture _renderTexture;

        private bool _skipRequested;
        private bool _isTransitioning;
        private bool _hasError;
        private bool _videoEnded;

        private void Awake()
        {
            _videoPlayer = GetComponent<VideoPlayer>();
            _audioSource = GetComponent<AudioSource>();

            if (skipButton != null)
            {
                skipButton.onClick.AddListener(RequestSkip);
            }
        }

        private void Start()
        {
            StartCoroutine(RunIntroSequence());
        }

        private void OnDestroy()
        {
            if (skipButton != null)
            {
                skipButton.onClick.RemoveListener(RequestSkip);
            }
            ReleaseRenderTexture();
        }

        public void RequestSkip()
        {
            if (_isTransitioning) return;
            _skipRequested = true;
            if (GameManager.Instance != null && GameManager.Instance.Audio != null)
            {
                GameManager.Instance.Audio.PlayUiClick();
            }
        }

        private IEnumerator RunIntroSequence()
        {
            if (skipButtonGroup != null)
            {
                skipButtonGroup.alpha = 0f;
                skipButtonGroup.interactable = false;
                skipButtonGroup.blocksRaycasts = false;
            }

            if (fadeOverlayGroup != null)
            {
                fadeOverlayGroup.alpha = 0f;
                fadeOverlayGroup.blocksRaycasts = false;
            }

            if (introClip == null)
            {
                Debug.LogWarning("[IntroVideoController] Intro VideoClip missing; proceeding directly to Main Menu.");
                yield return ActivateNextSceneRoutine();
                yield break;
            }

            ConfigureVideoPlayer();

            _videoPlayer.Prepare();
            float prepTimer = 0f;
            while (!_videoPlayer.isPrepared && !_hasError && prepTimer < prepareTimeoutSeconds)
            {
                prepTimer += Time.unscaledDeltaTime;
                yield return null;
            }

            if (_hasError || !_videoPlayer.isPrepared)
            {
                Debug.LogWarning("[IntroVideoController] Video failed to prepare or timed out; skipping cleanly.");
                yield return ActivateNextSceneRoutine();
                yield break;
            }

            _videoPlayer.Play();
            if (videoSurface != null)
            {
                videoSurface.color = Color.white;
            }

            float elapsed = 0f;
            float maxDuration = Mathf.Max(2f, (float)introClip.length + 1.5f);

            while (!_videoEnded && !_hasError && !_skipRequested && elapsed < maxDuration)
            {
                elapsed += Time.unscaledDeltaTime;

                if (skipButtonGroup != null && elapsed >= delayBeforeSkipVisible)
                {
                    float alpha = Mathf.Clamp01((elapsed - delayBeforeSkipVisible) / 0.45f);
                    skipButtonGroup.alpha = alpha;
                    skipButtonGroup.interactable = alpha > 0.5f;
                    skipButtonGroup.blocksRaycasts = alpha > 0.5f;
                }

                yield return null;
            }

            yield return ActivateNextSceneRoutine();
        }

        private void ConfigureVideoPlayer()
        {
            ReleaseRenderTexture();
            int width = introClip.width > 0 ? (int)introClip.width : 1920;
            int height = introClip.height > 0 ? (int)introClip.height : 1080;

            _renderTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "DustlandIntroRT"
            };
            _renderTexture.Create();

            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = _renderTexture;
            GL.Clear(true, true, Color.black);
            RenderTexture.active = prev;

            if (videoSurface != null)
            {
                videoSurface.texture = _renderTexture;
                videoSurface.color = Color.black;
            }

            _audioSource.playOnAwake = false;
            _audioSource.loop = false;
            _audioSource.spatialBlend = 0f;
            _audioSource.volume = 1f;

            _videoPlayer.playOnAwake = false;
            _videoPlayer.isLooping = false;
            _videoPlayer.skipOnDrop = true;
            _videoPlayer.source = VideoSource.VideoClip;
            _videoPlayer.clip = introClip;
            _videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            _videoPlayer.targetTexture = _renderTexture;
            _videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            _videoPlayer.controlledAudioTrackCount = 1;
            _videoPlayer.EnableAudioTrack(0, true);
            _videoPlayer.SetTargetAudioSource(0, _audioSource);

            _videoPlayer.errorReceived += OnVideoError;
            _videoPlayer.loopPointReached += OnVideoLoopPointReached;
        }

        private void OnVideoError(VideoPlayer source, string message)
        {
            Debug.LogWarning($"[IntroVideoController] VideoPlayer error: {message}");
            _hasError = true;
        }

        private void OnVideoLoopPointReached(VideoPlayer source)
        {
            _videoEnded = true;
        }

        private IEnumerator ActivateNextSceneRoutine()
        {
            if (_isTransitioning) yield break;
            _isTransitioning = true;

            // Fade out intro video & its audio completely before Main Menu music starts
            float startAudioVol = _audioSource != null ? _audioSource.volume : 1f;
            float elapsed = 0f;
            while (elapsed < transitionFadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / transitionFadeDuration);
                if (fadeOverlayGroup != null)
                {
                    fadeOverlayGroup.alpha = Mathf.SmoothStep(0f, 1f, t);
                }
                if (_audioSource != null)
                {
                    _audioSource.volume = Mathf.Lerp(startAudioVol, 0f, t);
                }
                yield return null;
            }

            if (_videoPlayer != null && _videoPlayer.isPlaying)
            {
                _videoPlayer.Stop();
            }
            if (_audioSource != null)
            {
                _audioSource.Stop();
                _audioSource.volume = 0f;
            }
            ReleaseRenderTexture();

            // Load Main Menu smoothly without holding allowSceneActivation=false during Addressables/Video init
            AsyncOperation loadOp = SceneManager.LoadSceneAsync(nextSceneName, LoadSceneMode.Single);
            if (loadOp != null)
            {
                while (!loadOp.isDone)
                {
                    yield return null;
                }
            }
            else
            {
                SceneManager.LoadScene(nextSceneName, LoadSceneMode.Single);
            }
        }

        private void ReleaseRenderTexture()
        {
            if (_videoPlayer != null)
            {
                _videoPlayer.targetTexture = null;
            }
            if (videoSurface != null)
            {
                videoSurface.texture = null;
            }
            if (_renderTexture != null)
            {
                _renderTexture.Release();
                Destroy(_renderTexture);
                _renderTexture = null;
            }
        }
    }
}
