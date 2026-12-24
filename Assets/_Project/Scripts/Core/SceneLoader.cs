using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dustland.Core
{
    /// <summary>
    /// Manages asynchronous scene loading with a seamless fade transition overlay
    /// to prevent black frames or abrupt cuts between Intro, Main Menu, and future Levels.
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        private Canvas _fadeCanvas;
        private CanvasGroup _fadeGroup;
        private Image _fadeImage;
        private bool _isLoading;

        public bool IsLoading => _isLoading;

        private void Awake()
        {
            BuildFadeOverlay();
        }

        private void BuildFadeOverlay()
        {
            var go = new GameObject("SceneFadeOverlay");
            go.transform.SetParent(transform, false);

            _fadeCanvas = go.AddComponent<Canvas>();
            _fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _fadeCanvas.sortingOrder = 9999;

            go.AddComponent<CanvasScaler>();
            _fadeGroup = go.AddComponent<CanvasGroup>();
            _fadeGroup.alpha = 0f;
            _fadeGroup.blocksRaycasts = false;
            _fadeGroup.interactable = false;

            var imgGo = new GameObject("FadeBackdrop");
            imgGo.transform.SetParent(go.transform, false);
            _fadeImage = imgGo.AddComponent<Image>();
            _fadeImage.color = new Color(0.06f, 0.04f, 0.03f, 1f);
            _fadeImage.raycastTarget = false;

            var rt = _fadeImage.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public void LoadSceneSmooth(string sceneName, float fadeDuration = 0.45f, Action onBeforeActivate = null, Action onCompleted = null)
        {
            if (_isLoading || string.IsNullOrEmpty(sceneName))
                return;

            StartCoroutine(LoadSceneRoutine(sceneName, fadeDuration, onBeforeActivate, onCompleted));
        }

        private IEnumerator LoadSceneRoutine(string sceneName, float fadeDuration, Action onBeforeActivate, Action onCompleted)
        {
            _isLoading = true;
            _fadeGroup.blocksRaycasts = true;

            yield return FadeRoutine(0f, 1f, fadeDuration * 0.5f);

            // Step 1: Load empty 00_Loading scene first so Unity IMMEDIATELY unloads the previous heavy 3D scene
            // from Android RAM/VRAM before allocating the next 3D scene (prevents double-scene OOM crash!).
            if (Application.CanStreamedLevelBeLoaded("00_Loading"))
            {
                AsyncOperation clearOp = SceneManager.LoadSceneAsync("00_Loading", LoadSceneMode.Single);
                if (clearOp != null)
                {
                    while (!clearOp.isDone)
                    {
                        yield return null;
                    }
                }
            }

            yield return Resources.UnloadUnusedAssets();
            GC.Collect();
            yield return null;

            AsyncOperation op = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (op == null)
            {
                Debug.LogError($"[SceneLoader] Failed to start async load for scene '{sceneName}'.");
                yield return FadeRoutine(1f, 0f, fadeDuration * 0.5f);
                _fadeGroup.blocksRaycasts = false;
                _isLoading = false;
                yield break;
            }

            onBeforeActivate?.Invoke();
            while (!op.isDone)
            {
                yield return null;
            }

            yield return null;
            yield return FadeRoutine(1f, 0f, fadeDuration * 0.65f);

            _fadeGroup.blocksRaycasts = false;
            _isLoading = false;
            onCompleted?.Invoke();
        }

        public IEnumerator FadeTo(float targetAlpha, float duration)
        {
            if (_fadeGroup == null) yield break;
            _fadeGroup.blocksRaycasts = targetAlpha > 0.01f;
            yield return FadeRoutine(_fadeGroup.alpha, targetAlpha, duration);
            if (targetAlpha <= 0.01f)
            {
                _fadeGroup.blocksRaycasts = false;
            }
        }

        private IEnumerator FadeRoutine(float from, float to, float duration)
        {
            if (duration <= 0.001f)
            {
                _fadeGroup.alpha = to;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                _fadeGroup.alpha = Mathf.SmoothStep(from, to, t);
                yield return null;
            }
            _fadeGroup.alpha = to;
        }
    }
}
