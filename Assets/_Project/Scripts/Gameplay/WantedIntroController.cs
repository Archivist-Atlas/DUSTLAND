using System;
using System.Collections;
using Dustland.Managers;
using UnityEngine;

namespace Dustland.Gameplay
{
    /// <summary>
    /// Level 1 opening cinematic using the articulated 3D Hero (heros.glb):
    /// 1. Both arms hang naturally at the hero's sides while walking with articulated leg strides
    ///    and ultra-discreet 10% dirt footsteps.
    /// 2. At the WANTED board, the hero examines the poster and makes a natural bent-elbow gesture
    ///    with his right hand to touch/tap the poster gently (left arm stays relaxed at his side!).
    /// 3. Smoothly transitions into first-person view, hides the 3D Hero, starts Dusty Trail Waltz_1.mp3,
    ///    and starts Level 1.
    /// </summary>
    public class WantedIntroController : MonoBehaviour
    {
        private static readonly int PropWalkPhase = Shader.PropertyToID("_WalkPhase");
        private static readonly int PropWalkAmp = Shader.PropertyToID("_WalkAmplitude");
        private static readonly int PropLeftArmDrop = Shader.PropertyToID("_LeftArmDropRad");
        private static readonly int PropRightArmDrop = Shader.PropertyToID("_RightArmDropRad");
        private static readonly int PropRightArmFwd = Shader.PropertyToID("_RightArmForwardRad");
        private static readonly int PropRightForearmBend = Shader.PropertyToID("_RightForearmBendRad");

        [Header("Camera & 3D Hero")]
        [SerializeField] private Transform playerRig;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Transform heroCharacterTransform;
        [SerializeField] private Transform wantedPosterTransform;

        [Header("Waypoints")]
        [SerializeField] private Vector3 heroStartPosition = new Vector3(-2.3f, 0f, -9.2f);
        [SerializeField] private Vector3 heroEndPosition = new Vector3(-1.45f, 0f, -5.50f);
        [SerializeField] private Vector3 gameplayStartPosition = new Vector3(0f, 1.75f, -4.5f);
        [SerializeField] private float approachDuration = 2.45f;
        [SerializeField] private float turnDuration = 1.15f;

        [Header("Audio (ultra-discreet footsteps & subtle 10% tap)")]
        [SerializeField] private AudioClip footstepClipA;
        [SerializeField] private AudioClip footstepClipB;
        [SerializeField] private float footstepVolume = 0.015f;
        [SerializeField] private AudioClip wantedTapClip;
        [SerializeField] private float wantedTapVolume = 0.10f;
        [SerializeField] private AudioClip wantedIntroMusicClip;
        [SerializeField] private float wantedIntroMusicVolume = 0.78f;
        [SerializeField] private AudioClip level1MusicClip;

        public event Action OnWantedIntroFinished;

        private AudioSource _sfxSource;
        private AudioSource _introMusicSource;
        private Renderer[] _heroRenderers;
        private MaterialPropertyBlock _mpb;

        private void Awake()
        {
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;

            _introMusicSource = gameObject.AddComponent<AudioSource>();
            _introMusicSource.playOnAwake = false;
            _introMusicSource.spatialBlend = 0f;
            _introMusicSource.loop = false;
            _mpb = new MaterialPropertyBlock();
            if (heroCharacterTransform != null)
            {
                _heroRenderers = heroCharacterTransform.GetComponentsInChildren<Renderer>();
            }
        }

        public void PlayIntro()
        {
            StartCoroutine(WantedIntroRoutine());
        }

        private IEnumerator WantedIntroRoutine()
        {
            Vector3 posterTarget = wantedPosterTransform != null
                ? wantedPosterTransform.position
                : heroEndPosition + new Vector3(0.2f, 1.55f, 1.0f);

            if (heroCharacterTransform != null)
            {
                if (_heroRenderers == null || _heroRenderers.Length == 0)
                    _heroRenderers = heroCharacterTransform.GetComponentsInChildren<Renderer>();

                heroCharacterTransform.gameObject.SetActive(true);
                heroCharacterTransform.position = heroStartPosition;
                Vector3 toPoster = posterTarget - heroStartPosition;
                toPoster.y = 0f;
                if (toPoster.sqrMagnitude > 0.001f)
                    heroCharacterTransform.rotation = Quaternion.LookRotation(toPoster.normalized, Vector3.up);
            }

            if (cameraTransform != null)
            {
                cameraTransform.localPosition = Vector3.zero;
                cameraTransform.localRotation = Quaternion.identity;
            }

            // Start the 7-second Wanted approach music clip ('Au galop vers le canyon' 0..7s)
            if (wantedIntroMusicClip != null && _introMusicSource != null)
            {
                _introMusicSource.clip = wantedIntroMusicClip;
                _introMusicSource.volume = Mathf.Clamp01(wantedIntroMusicVolume);
                _introMusicSource.Play();
            }

            // --- PHASE 1: Natural full-body walk synchronized strictly to distance moved (zero sliding!) ---
            float stepInterval = 0.46f;
            float nextStepTime = 0.14f;
            bool useStepA = true;
            float elapsed = 0f;
            float walkDistAccum = 0f;
            Vector3 prevHeroPos = heroStartPosition;

            while (elapsed < approachDuration)
            {
                elapsed += Time.deltaTime;
                float u = Mathf.Clamp01(elapsed / approachDuration);
                float smoothU = Mathf.SmoothStep(0f, 1f, u);

                Vector3 hPos = Vector3.Lerp(heroStartPosition, heroEndPosition, smoothU);
                float frameDist = Vector3.Distance(hPos, prevHeroPos);
                prevHeroPos = hPos;
                walkDistAccum += frameDist;

                float instSpeed = frameDist / Mathf.Max(0.001f, Time.deltaTime);
                float legAmp = Mathf.Clamp(instSpeed * 0.24f, 0f, 0.48f);
                float walkPhase = walkDistAccum * 3.6f;

                if (heroCharacterTransform != null)
                {
                    heroCharacterTransform.position = hPos;
                    Vector3 toP = posterTarget - hPos;
                    toP.y = 0f;
                    if (toP.sqrMagnitude > 0.001f)
                        heroCharacterTransform.rotation = Quaternion.LookRotation(toP.normalized, Vector3.up);
                }

                // Both arms naturally down at sides (-1.30 rad) with full shoulder/torso counter-twist
                SetHeroPose(walkPhase, legAmp, leftDrop: -1.30f, rightDrop: -1.30f, rightFwd: 0.0f, forearmBend: 0.14f);

                if (playerRig != null)
                {
                    Vector3 camPos = hPos + new Vector3(0.66f, 1.66f, -1.60f);
                    playerRig.position = camPos;
                    Vector3 lookPt = Vector3.Lerp(hPos + Vector3.up * 1.48f, posterTarget, 0.72f);
                    playerRig.rotation = Quaternion.LookRotation((lookPt - camPos).normalized, Vector3.up);
                }

                if (elapsed >= nextStepTime && elapsed < approachDuration - 0.18f)
                {
                    PlayFootstep(useStepA);
                    useStepA = !useStepA;
                    nextStepTime += stepInterval;
                }

                yield return null;
            }

            // Pause briefly examining the poster with BOTH arms relaxed naturally at his sides
            SetHeroPose(0f, 0f, -1.34f, -1.34f, 0.0f, 0.15f);
            yield return new WaitForSeconds(0.25f);

            // --- PHASE 2: Cinematic close-up push-in onto the $500 WANTED poster (no stiff T-pose arm!) ---
            Vector3 closeCamStart = playerRig != null ? playerRig.position : heroEndPosition + new Vector3(0.66f, 1.66f, -1.60f);
            Vector3 closeCamEnd = posterTarget + new Vector3(0.08f, -0.02f, -1.35f);
            Quaternion closeRotStart = playerRig != null ? playerRig.rotation : Quaternion.identity;
            Quaternion closeRotEnd = Quaternion.LookRotation((posterTarget - closeCamEnd).normalized, Vector3.up);

            float pushElapsed = 0f;
            while (pushElapsed < 0.55f)
            {
                pushElapsed += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pushElapsed / 0.55f));
                if (playerRig != null)
                {
                    playerRig.position = Vector3.Lerp(closeCamStart, closeCamEnd, u);
                    playerRig.rotation = Quaternion.Slerp(closeRotStart, closeRotEnd, u);
                }
                yield return null;
            }

            // Subtle double tap (10% volume) + gentle poster flutter while examining the bounty
            PlaySubtleTapAndFlutter();
            yield return new WaitForSeconds(0.28f);
            PlaySubtleTapAndFlutter();

            // Hold briefly so player clearly reads BLACK JACK — $500
            yield return new WaitForSeconds(1.05f);

            // --- PHASE 3: Start Dusty Trail Waltz_1.mp3, glide into First-Person view, hide 3D Hero ---
            AudioClip music = level1MusicClip != null
                ? level1MusicClip
                : (GameManager.Instance != null && GameManager.Instance.SettingsConfig != null
                    ? GameManager.Instance.SettingsConfig.level1Music
                    : null);

            if (music != null && GameManager.Instance != null && GameManager.Instance.Audio != null)
            {
                GameManager.Instance.Audio.PlayMusic(music, 1.0f);
            }
            if (_introMusicSource != null && _introMusicSource.isPlaying)
            {
                StartCoroutine(FadeOutIntroMusicRoutine(0.85f));
            }

            Vector3 turnStartPos = playerRig != null ? playerRig.position : heroEndPosition + Vector3.up * 1.7f;
            Quaternion turnStartRot = playerRig != null ? playerRig.rotation : Quaternion.identity;
            Quaternion gameplayRot = Quaternion.identity;

            float turnElapsed = 0f;
            bool heroHidden = false;
            while (turnElapsed < turnDuration)
            {
                turnElapsed += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(turnElapsed / turnDuration));
                if (playerRig != null)
                {
                    playerRig.position = Vector3.Lerp(turnStartPos, gameplayStartPosition, u);
                    playerRig.rotation = Quaternion.Slerp(turnStartRot, gameplayRot, u);
                }
                if (!heroHidden && u > 0.35f && heroCharacterTransform != null)
                {
                    heroCharacterTransform.gameObject.SetActive(false);
                    heroHidden = true;
                }
                yield return null;
            }

            if (heroCharacterTransform != null) heroCharacterTransform.gameObject.SetActive(false);
            if (playerRig != null)
            {
                playerRig.position = gameplayStartPosition;
                playerRig.rotation = gameplayRot;
            }

            OnWantedIntroFinished?.Invoke();
        }

        private IEnumerator AnimateRightGesture(
            float fromDrop, float fromFwd, float fromBend,
            float toDrop, float toFwd, float toBend,
            float duration)
        {
            float e = 0f;
            while (e < duration)
            {
                e += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / duration));
                SetHeroPose(
                    0f, 0f,
                    leftDrop: -1.30f,
                    rightDrop: Mathf.Lerp(fromDrop, toDrop, u),
                    rightFwd: Mathf.Lerp(fromFwd, toFwd, u),
                    forearmBend: Mathf.Lerp(fromBend, toBend, u)
                );
                yield return null;
            }
            SetHeroPose(0f, 0f, -1.30f, toDrop, toFwd, toBend);
        }

        private void SetHeroPose(float walkPhase, float walkAmp, float leftDrop, float rightDrop, float rightFwd, float forearmBend)
        {
            if (_heroRenderers == null || _mpb == null) return;
            for (int i = 0; i < _heroRenderers.Length; i++)
            {
                if (_heroRenderers[i] == null) continue;
                _heroRenderers[i].GetPropertyBlock(_mpb);
                _mpb.SetFloat(PropWalkPhase, walkPhase);
                _mpb.SetFloat(PropWalkAmp, walkAmp);
                _mpb.SetFloat(PropLeftArmDrop, leftDrop);
                _mpb.SetFloat(PropRightArmDrop, rightDrop);
                _mpb.SetFloat(PropRightArmFwd, rightFwd);
                _mpb.SetFloat(PropRightForearmBend, forearmBend);
                _heroRenderers[i].SetPropertyBlock(_mpb);
            }
        }

        private void PlayFootstep(bool first)
        {
            AudioClip clip = first ? footstepClipA : (footstepClipB != null ? footstepClipB : footstepClipA);
            if (clip != null && _sfxSource != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.94f, 1.05f);
                _sfxSource.PlayOneShot(clip, Mathf.Clamp01(footstepVolume));
            }
        }

        private void PlaySubtleTapAndFlutter()
        {
            if (wantedTapClip != null && _sfxSource != null)
            {
                _sfxSource.pitch = UnityEngine.Random.Range(0.96f, 1.04f);
                _sfxSource.PlayOneShot(wantedTapClip, Mathf.Clamp01(wantedTapVolume));
            }
            if (wantedPosterTransform != null)
            {
                StartCoroutine(PosterFlutterRoutine());
            }
        }

        private IEnumerator FadeOutIntroMusicRoutine(float duration)
        {
            float startVol = _introMusicSource.volume;
            float e = 0f;
            while (e < duration && _introMusicSource != null)
            {
                e += Time.deltaTime;
                _introMusicSource.volume = Mathf.Lerp(startVol, 0f, Mathf.Clamp01(e / duration));
                yield return null;
            }
            if (_introMusicSource != null)
            {
                _introMusicSource.Stop();
                _introMusicSource.volume = startVol;
            }
        }

        private IEnumerator PosterFlutterRoutine()
        {
            Quaternion orig = wantedPosterTransform.localRotation;
            float e = 0f;
            while (e < 0.22f)
            {
                e += Time.deltaTime;
                float kick = Mathf.Sin(e * Mathf.PI * 14f) * (1f - e / 0.22f) * 1.8f;
                wantedPosterTransform.localRotation = orig * Quaternion.Euler(kick, 0f, 0f);
                yield return null;
            }
            wantedPosterTransform.localRotation = orig;
        }
    }
}
