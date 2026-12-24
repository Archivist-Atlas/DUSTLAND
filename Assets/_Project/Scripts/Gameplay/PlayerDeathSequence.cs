using System.Collections;
using Dustland.Managers;
using UnityEngine;

namespace Dustland.Gameplay
{
    /// <summary>
    /// Immersive first-person death cinematic with 3 distinct natural fall & resting pose variants:
    /// - Variant 0: Sideways collapse onto right side (arms tucked naturally, never spread out!)
    /// - Variant 1: Forward face-down collapse into the dust (arms relaxed at sides)
    /// - Variant 2: Backward stagger fall onto back (right arm bent across chest, left arm relaxed)
    /// Plays realistic ground impact SFX, then smoothly pulls the camera back to reveal the fallen cowboy.
    /// </summary>
    public class PlayerDeathSequence : MonoBehaviour
    {
        private static readonly int PropLeftArmDrop = Shader.PropertyToID("_LeftArmDropRad");
        private static readonly int PropRightArmDrop = Shader.PropertyToID("_RightArmDropRad");
        private static readonly int PropRightArmFwd = Shader.PropertyToID("_RightArmForwardRad");
        private static readonly int PropRightForearmBend = Shader.PropertyToID("_RightForearmBendRad");
        private static readonly int PropWalkAmp = Shader.PropertyToID("_WalkAmplitude");

        [Header("References")]
        [SerializeField] private Transform playerRig;
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private Transform fallenHeroBody;
        [SerializeField] private Terrain desertTerrain;
        [SerializeField] private GameObject gameplayHudRoot;
        [SerializeField] private GameObject gameOverPanel;

        [Header("Audio")]
        [SerializeField] private AudioClip bodyFallImpactClip;

        private AudioSource _audioSource;
        private MaterialPropertyBlock _mpb;
        private bool _isPlaying;

        private void Awake()
        {
            _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 0f;
            _mpb = new MaterialPropertyBlock();

            if (gameOverPanel != null) gameOverPanel.SetActive(false);
        }

        public void TriggerDeathSequence()
        {
            if (_isPlaying) return;
            _isPlaying = true;
            StartCoroutine(DeathSequenceRoutine());
        }

        private IEnumerator DeathSequenceRoutine()
        {
            if (gameplayHudRoot != null) gameplayHudRoot.SetActive(false);
            GameManager.Instance?.Audio?.StopMusic(1.4f);

            int variant = Random.Range(0, 3); // 0 = Side Fall, 1 = Forward Fall, 2 = Backward Fall

            Vector3 startPos = playerRig != null ? playerRig.position : Vector3.zero;
            Quaternion startCamWorldRot = cameraTransform != null ? cameraTransform.rotation : Quaternion.identity;

            if (playerRig != null && cameraTransform != null)
            {
                playerRig.rotation = startCamWorldRot;
                cameraTransform.localPosition = Vector3.zero;
                cameraTransform.localRotation = Quaternion.identity;
            }

            float groundY = desertTerrain != null
                ? desertTerrain.SampleHeight(startPos) + desertTerrain.transform.position.y
                : 0f;

            // Variant-specific stagger & ground landing kinematics
            Vector3 staggerOffset;
            Quaternion staggerDelta;
            Vector3 landOffset;
            Quaternion landDelta;
            Quaternion bodyRestingRot;
            float leftArmDrop, rightArmDrop, rightArmFwd, rightForearmBend;

            if (variant == 0) // Sideways collapse
            {
                staggerOffset = new Vector3(0.28f, -0.18f, -0.25f);
                staggerDelta = Quaternion.Euler(10f, 14f, -36f);
                landOffset = new Vector3(0.55f, 0f, -0.35f);
                landDelta = Quaternion.Euler(8f, 22f, -82f);
                bodyRestingRot = Quaternion.Euler(88f, 34f, -68f);
                leftArmDrop = -1.42f;
                rightArmDrop = -1.25f;
                rightArmFwd = 0.42f;
                rightForearmBend = 0.65f;
            }
            else if (variant == 1) // Forward face-down collapse
            {
                staggerOffset = new Vector3(-0.10f, -0.22f, 0.30f);
                staggerDelta = Quaternion.Euler(26f, -6f, 12f);
                landOffset = new Vector3(-0.15f, 0f, 0.62f);
                landDelta = Quaternion.Euler(68f, -10f, 24f);
                bodyRestingRot = Quaternion.Euler(90f, 18f, 10f);
                leftArmDrop = -1.36f;
                rightArmDrop = -1.36f;
                rightArmFwd = 0.25f;
                rightForearmBend = 0.35f;
            }
            else // Backward stagger fall onto back
            {
                staggerOffset = new Vector3(-0.20f, -0.15f, -0.45f);
                staggerDelta = Quaternion.Euler(-24f, -12f, 24f);
                landOffset = new Vector3(-0.32f, 0f, -0.75f);
                landDelta = Quaternion.Euler(-66f, -18f, 42f);
                bodyRestingRot = Quaternion.Euler(-88f, 24f, 8f);
                leftArmDrop = -1.38f;
                rightArmDrop = -1.15f;
                rightArmFwd = 0.55f;
                rightForearmBend = 0.85f;
            }

            // --- PHASE 1: Loss of balance ---
            Vector3 staggerPos = startPos + staggerOffset;
            Quaternion staggerRot = startCamWorldRot * staggerDelta;
            float e = 0f;
            while (e < 0.44f)
            {
                e += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / 0.44f));
                if (playerRig != null)
                {
                    playerRig.position = Vector3.Lerp(startPos, staggerPos, u);
                    playerRig.rotation = Quaternion.Slerp(startCamWorldRot, staggerRot, u);
                }
                yield return null;
            }

            // --- PHASE 2: Accelerating gravity fall to dusty floor ---
            Vector3 groundPos = new Vector3(startPos.x + landOffset.x, groundY + 0.24f, startPos.z + landOffset.z);
            Quaternion groundRot = startCamWorldRot * landDelta;
            e = 0f;
            while (e < 0.50f)
            {
                e += Time.deltaTime;
                float u = Mathf.Clamp01(e / 0.50f);
                float grav = u * u;
                if (playerRig != null)
                {
                    playerRig.position = Vector3.Lerp(staggerPos, groundPos, grav);
                    playerRig.rotation = Quaternion.Slerp(staggerRot, groundRot, u);
                }
                yield return null;
            }

            // --- PHASE 3: Ground impact SFX + micro dust bounce ---
            if (bodyFallImpactClip != null && _audioSource != null)
            {
                _audioSource.PlayOneShot(bodyFallImpactClip, 1.0f);
            }
            e = 0f;
            while (e < 0.24f)
            {
                e += Time.deltaTime;
                float bounce = Mathf.Sin((e / 0.24f) * Mathf.PI) * 0.08f;
                if (playerRig != null)
                {
                    playerRig.position = groundPos + new Vector3(0f, bounce, 0f);
                }
                yield return null;
            }

            yield return new WaitForSeconds(0.45f);

            // --- PHASE 4: Reveal fallen cowboy body (arms tucked naturally, never T-posed!) + camera pull-back ---
            Vector3 bodyPos = new Vector3(groundPos.x, groundY + 0.16f, groundPos.z);
            if (fallenHeroBody != null)
            {
                fallenHeroBody.position = bodyPos;
                fallenHeroBody.rotation = bodyRestingRot;
                fallenHeroBody.gameObject.SetActive(true);
                ApplyFallenBodyArmPose(fallenHeroBody, leftArmDrop, rightArmDrop, rightArmFwd, rightForearmBend);
            }

            Vector3 pullBackEndPos = bodyPos + new Vector3(variant == 0 ? -1.45f : 1.45f, 3.15f, -3.65f);
            Quaternion startPullRot = playerRig != null ? playerRig.rotation : groundRot;

            e = 0f;
            float pullDuration = 2.55f;
            while (e < pullDuration)
            {
                e += Time.deltaTime;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(e / pullDuration));
                if (playerRig != null)
                {
                    playerRig.position = Vector3.Lerp(groundPos, pullBackEndPos, u);
                    Quaternion lookAtBody = Quaternion.LookRotation((bodyPos + Vector3.up * 0.15f - playerRig.position).normalized, Vector3.up);
                    playerRig.rotation = Quaternion.Slerp(startPullRot, lookAtBody, u);
                }
                yield return null;
            }

            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(true);
            }
        }

        private void ApplyFallenBodyArmPose(Transform bodyRoot, float leftDrop, float rightDrop, float rightFwd, float forearmBend)
        {
            Renderer[] rends = bodyRoot.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null) continue;
                rends[i].GetPropertyBlock(_mpb);
                _mpb.SetFloat(PropWalkAmp, 0f);
                _mpb.SetFloat(PropLeftArmDrop, leftDrop);
                _mpb.SetFloat(PropRightArmDrop, rightDrop);
                _mpb.SetFloat(PropRightArmFwd, rightFwd);
                _mpb.SetFloat(PropRightForearmBend, forearmBend);
                rends[i].SetPropertyBlock(_mpb);
            }
        }
    }
}
