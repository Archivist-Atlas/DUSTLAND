using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Dustland.Gameplay
{
    /// <summary>
    /// Red Dead-style Western Campfire Rest sequence (Level 2+):
    /// - Sets up a 3D Tent + Campfire beside the trail with animated flickering flames, warm PointLight,
    ///   rising woodsmoke plume, and crackling campfire audio.
    /// - Transitions smoothly from daylight -> starry Western twilight/night -> peaceful sleep fade -> golden sunrise!
    /// - Restores 100% Player HP and grants +3 extra Chewing Tobacco charges upon waking up.
    /// </summary>
    public class CampfireRestController : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private Transform playerRig;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Terrain desertTerrain;
        [SerializeField] private Light sunLight;
        [SerializeField] private GameObject campRootObject;
        [SerializeField] private Light firePointLight;
        [SerializeField] private ParticleSystem flameParticles;
        [SerializeField] private ParticleSystem smokeParticles;

        [Header("Overlay UI")]
        [SerializeField] private Image sleepFadeOverlay;
        [SerializeField] private TMP_Text campBannerText;

        [Header("Audio")]
        [SerializeField] private AudioClip fireCrackleClip;

        public bool IsResting { get; private set; }

        private AudioSource _fireAudio;

        private void Awake()
        {
            _fireAudio = gameObject.AddComponent<AudioSource>();
            _fireAudio.playOnAwake = false;
            _fireAudio.loop = true;
            _fireAudio.spatialBlend = 0f;

            if (campRootObject != null) campRootObject.SetActive(false);
            if (sleepFadeOverlay != null)
            {
                sleepFadeOverlay.color = new Color(0.02f, 0.02f, 0.05f, 0f);
                sleepFadeOverlay.gameObject.SetActive(false);
            }
            if (campBannerText != null) campBannerText.gameObject.SetActive(false);
        }

        public void BeginCampRest(Action onMidSleepRestore, Action onCampFinished)
        {
            if (IsResting) return;
            StartCoroutine(CampRestSequenceRoutine(onMidSleepRestore, onCampFinished));
        }

        private IEnumerator CampRestSequenceRoutine(Action onMidSleepRestore, Action onCampFinished)
        {
            IsResting = true;

            // Save player & lighting state cleanly
            Vector3 savedRigPos = playerRig != null ? playerRig.position : Vector3.zero;
            Quaternion savedRigRot = playerRig != null ? playerRig.rotation : Quaternion.identity;
            Quaternion savedCamLocalRot = cameraTransform != null ? cameraTransform.localRotation : Quaternion.identity;

            if (sunLight == null) sunLight = RenderSettings.sun;
            float origSunInt = sunLight != null ? sunLight.intensity : 2.5f;
            Color origSunCol = sunLight != null ? sunLight.color : Color.white;
            Quaternion origSunRot = sunLight != null ? sunLight.transform.rotation : Quaternion.Euler(32f, 132f, 0f);
            Color origAmbSky = RenderSettings.ambientSkyColor;
            Color origAmbEq = RenderSettings.ambientEquatorColor;
            Color origAmbGnd = RenderSettings.ambientGroundColor;
            Color origFogCol = RenderSettings.fogColor;

            Color nightSunCol = new Color(0.28f, 0.36f, 0.62f, 1f);
            Color nightAmbSky = new Color(0.08f, 0.11f, 0.22f, 1f);
            Color nightAmbEq = new Color(0.10f, 0.12f, 0.20f, 1f);
            Color nightAmbGnd = new Color(0.05f, 0.05f, 0.08f, 1f);
            Color nightFogCol = new Color(0.07f, 0.09f, 0.16f, 1f);

            // Position the 3D Tent + Campfire directly ahead on the flat trail clearing
            Vector3 fwd = playerRig != null ? new Vector3(playerRig.forward.x, 0f, playerRig.forward.z).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            Vector3 campPos = savedRigPos + fwd * 5.2f;
            float campGroundY = desertTerrain != null
                ? desertTerrain.SampleHeight(campPos) + desertTerrain.transform.position.y
                : 0f;
            campPos.y = campGroundY;

            if (campRootObject != null)
            {
                campRootObject.transform.position = campPos;
                campRootObject.transform.rotation = Quaternion.LookRotation(-fwd, Vector3.up);
                campRootObject.SetActive(true);
            }
            if (flameParticles != null) flameParticles.Play();
            if (smokeParticles != null) smokeParticles.Play();
            if (fireCrackleClip != null && _fireAudio != null)
            {
                _fireAudio.clip = fireCrackleClip;
                _fireAudio.volume = 0.72f;
                _fireAudio.Play();
            }

            if (cameraTransform != null) cameraTransform.localRotation = Quaternion.identity;

            // Cinematic low camera framing the crackling campfire and cozy tent
            Vector3 camLookTarget = campPos + Vector3.up * 0.95f;
            Vector3 rightVec = Vector3.Cross(Vector3.up, fwd).normalized;
            Vector3 camStart = savedRigPos;
            Vector3 camCampView = campPos - fwd * 4.4f + rightVec * 1.45f;
            camCampView.y = (desertTerrain != null ? desertTerrain.SampleHeight(camCampView) + desertTerrain.transform.position.y : campGroundY) + 1.45f;

            ShowBanner("CAMPEMENT — LA NUIT TOMBE...", new Color(1.0f, 0.78f, 0.42f, 1f));

            // --- PHASE 1: Night falls smoothly (3.0s) while flames flicker & woodsmoke rises ---
            float e = 0f;
            float duskDur = 3.0f;
            while (e < duskDur)
            {
                float dt = Time.deltaTime;
                e += dt;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / duskDur));

                if (playerRig != null)
                {
                    playerRig.position = Vector3.Lerp(camStart, camCampView, Mathf.Clamp01(u * 1.35f));
                    Vector3 dir = (camLookTarget - playerRig.position).normalized;
                    if (dir.sqrMagnitude > 0.001f)
                    {
                        playerRig.rotation = Quaternion.Slerp(playerRig.rotation, Quaternion.LookRotation(dir, Vector3.up), dt * 4.5f);
                    }
                }

                ApplyDayNightBlend(u, sunLight, origSunInt, origSunCol, origSunRot, nightSunCol, origAmbSky, origAmbEq, origAmbGnd, origFogCol, nightAmbSky, nightAmbEq, nightAmbGnd, nightFogCol);
                FlickerFireLight(e, Mathf.Lerp(1.5f, 4.8f, u));
                yield return null;
            }

            // --- PHASE 2: Sleep fade to black (1.2s) -> Restore Full HP & +3 Tobacco -> Hold (0.9s) ---
            ShowBanner("REPOS JUSQU'À L'AUBE...", new Color(0.76f, 0.86f, 1.0f, 1f));
            if (sleepFadeOverlay != null) sleepFadeOverlay.gameObject.SetActive(true);

            e = 0f;
            while (e < 1.2f)
            {
                e += Time.deltaTime;
                float u = Mathf.Clamp01(e / 1.2f);
                if (sleepFadeOverlay != null) sleepFadeOverlay.color = new Color(0.02f, 0.02f, 0.05f, u);
                if (_fireAudio != null) _fireAudio.volume = Mathf.Lerp(0.72f, 0.18f, u);
                FlickerFireLight(e + 3f, 4.5f);
                yield return null;
            }

            // Grant Full Health + 3 Chewing Tobacco while sleeping!
            onMidSleepRestore?.Invoke();
            yield return new WaitForSeconds(0.95f);

            // --- PHASE 3: Golden Dawn Sunrise Wake-Up (2.4s) ---
            ShowBanner("AUBE — VIE COMPLÈTE & +3 TABAC !", new Color(0.74f, 0.98f, 0.56f, 1f));
            e = 0f;
            float dawnDur = 2.4f;
            while (e < dawnDur)
            {
                e += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / dawnDur));
                float nightAmt = 1f - u;

                ApplyDayNightBlend(nightAmt, sunLight, origSunInt, origSunCol, origSunRot, nightSunCol, origAmbSky, origAmbEq, origAmbGnd, origFogCol, nightAmbSky, nightAmbEq, nightAmbGnd, nightFogCol);
                FlickerFireLight(e + 6f, Mathf.Lerp(3.2f, 0.4f, u));

                if (sleepFadeOverlay != null)
                {
                    sleepFadeOverlay.color = new Color(0.02f, 0.02f, 0.05f, Mathf.Clamp01(1f - u * 1.6f));
                }
                if (_fireAudio != null) _fireAudio.volume = Mathf.Lerp(0.28f, 0f, u);
                yield return null;
            }

            // Restore exact original daylight, pack up camp, return player cleanly to trail!
            ApplyDayNightBlend(0f, sunLight, origSunInt, origSunCol, origSunRot, nightSunCol, origAmbSky, origAmbEq, origAmbGnd, origFogCol, nightAmbSky, nightAmbEq, nightAmbGnd, nightFogCol);
            if (sleepFadeOverlay != null) sleepFadeOverlay.gameObject.SetActive(false);
            if (campBannerText != null) campBannerText.gameObject.SetActive(false);
            if (flameParticles != null) flameParticles.Stop();
            if (smokeParticles != null) smokeParticles.Stop();
            if (_fireAudio != null) _fireAudio.Stop();
            if (campRootObject != null) campRootObject.SetActive(false);

            if (playerRig != null)
            {
                playerRig.position = savedRigPos;
                playerRig.rotation = savedRigRot;
            }
            if (cameraTransform != null) cameraTransform.localRotation = savedCamLocalRot;

            IsResting = false;
            onCampFinished?.Invoke();
        }

        private void ApplyDayNightBlend(
            float night01, Light sun,
            float dayInt, Color dayCol, Quaternion dayRot, Color nightCol,
            Color dSky, Color dEq, Color dGnd, Color dFog,
            Color nSky, Color nEq, Color nGnd, Color nFog)
        {
            if (sun != null)
            {
                sun.intensity = Mathf.Lerp(dayInt, 0.16f, night01);
                sun.color = Color.Lerp(dayCol, nightCol, night01);
                sun.transform.rotation = Quaternion.Slerp(dayRot, Quaternion.Euler(14f, 210f, 0f), night01);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(dSky, nSky, night01);
            RenderSettings.ambientEquatorColor = Color.Lerp(dEq, nEq, night01);
            RenderSettings.ambientGroundColor = Color.Lerp(dGnd, nGnd, night01);
            RenderSettings.fogColor = Color.Lerp(dFog, nFog, night01);
        }

        private void FlickerFireLight(float time, float baseIntensity)
        {
            if (firePointLight == null) return;
            float flicker = 0.85f + Mathf.PerlinNoise(time * 9.5f, 1.3f) * 0.35f;
            firePointLight.intensity = baseIntensity * flicker;
        }

        private void ShowBanner(string text, Color col)
        {
            if (campBannerText == null) return;
            campBannerText.gameObject.SetActive(true);
            campBannerText.text = text;
            campBannerText.color = col;
        }
    }
}
