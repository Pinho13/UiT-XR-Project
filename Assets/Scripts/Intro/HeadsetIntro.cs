using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;

namespace UiTEscapeRoom.Intro
{
    /// <summary>
    /// Intro cutscene: when the player grabs the headset, two hands reach for it,
    /// lift it onto the player's head, the view fades to black and the game scene loads.
    /// </summary>
    public class HeadsetIntro : MonoBehaviour
    {
        [Header("Headset")]
        [SerializeField, Tooltip("Interactable the player grabs or pokes to start the intro.")]
        XRBaseInteractable m_Interactable;

        [SerializeField, Tooltip("Headset model that gets lifted. Its origin should sit where the eyes go, facing +Z.")]
        Transform m_Headset;

        [SerializeField, Tooltip("Half the width of the headset, used to place the hands on its sides.")]
        float m_HeadsetHalfWidth = 0.1f;

        [SerializeField, Tooltip("How far forward from the headset origin (the face opening) the palms grip it.")]
        float m_GripDepth = 0.04f;

        [Header("Hands")]
        [SerializeField, Tooltip("Left hand model used in the cutscene (hidden until it starts).")]
        Transform m_LeftHand;

        [SerializeField, Tooltip("Right hand model used in the cutscene (hidden until it starts).")]
        Transform m_RightHand;

        [SerializeField, Tooltip("Palm bone of the left hand; the hand is moved so this touches the headset.")]
        Transform m_LeftPalm;

        [SerializeField, Tooltip("Palm bone of the right hand.")]
        Transform m_RightPalm;

        [SerializeField, Tooltip("Extra finger curl, in degrees, while gripping the headset.")]
        float m_GripCurl = 25f;

        [Header("Player")]
        [SerializeField, Tooltip("Camera of the player. Defaults to Camera.main.")]
        Camera m_PlayerCamera;

        [SerializeField, Tooltip("Root of the player rig; its hand and controller visuals are hidden during the cutscene.")]
        Transform m_PlayerRig;

        [Header("Timing")]
        [SerializeField]
        float m_ReachDuration = 1.1f;

        [SerializeField]
        float m_GripDuration = 0.35f;

        [SerializeField]
        float m_LiftDuration = 1.8f;

        [SerializeField, Tooltip("Seconds before the headset reaches the face when the fade starts.")]
        float m_FadeDuration = 0.7f;

        [Header("Fade and scene")]
        [SerializeField, Tooltip("Canvas group of a black panel right in front of the camera.")]
        CanvasGroup m_Fade;

        [SerializeField, Tooltip("Scene loaded once the headset is on.")]
        string m_NextScene = "Map";

        [SerializeField, Tooltip("Seconds to stay in the dark before loading.")]
        float m_DarkHold = 0.6f;

        [Header("Audio")]
        [SerializeField]
        AudioSource m_AudioSource;

        [SerializeField, Tooltip("Played when the hands grab the headset.")]
        AudioClip m_GrabClip;

        [SerializeField, Tooltip("Played as the headset goes on.")]
        AudioClip m_PowerOnClip;

        [Header("Lights out")]
        [SerializeField, Tooltip("Room lights that flicker and die as the headset goes on: it's midnight.")]
        Light[] m_RoomLights;

        [SerializeField, Tooltip("Glowing lamp fittings that go dark with the lights.")]
        Renderer[] m_LightGlows;

        [SerializeField, Tooltip("Room sounds (hum, wind) that stop when the power goes.")]
        AudioSource[] m_Ambience;

        [SerializeField]
        WallClock m_Clock;

        [SerializeField, Tooltip("Played when the power goes.")]
        AudioClip m_PowerDownClip;

        [SerializeField, Tooltip("Seconds into the lift when the lights start to flicker.")]
        float m_LightsOutDelay = 0.2f;

        [SerializeField, Tooltip("How long the lights flicker before they die.")]
        float m_FlickerDuration = 0.6f;

        bool m_Started;
        readonly List<Renderer> m_HiddenRenderers = new List<Renderer>();
        readonly List<Transform> m_FingerBones = new List<Transform>();
        readonly List<Quaternion> m_FingerRest = new List<Quaternion>();

        public bool started => m_Started;

        void Awake()
        {
            if (m_PlayerCamera == null)
                m_PlayerCamera = Camera.main;

            SetHandsVisible(false);
            CollectFingers(m_LeftHand);
            CollectFingers(m_RightHand);

            if (m_Fade != null)
                m_Fade.alpha = 0f;
        }

        void OnEnable()
        {
            if (m_Interactable != null)
                m_Interactable.selectEntered.AddListener(OnSelected);
        }

        void OnDisable()
        {
            if (m_Interactable != null)
                m_Interactable.selectEntered.RemoveListener(OnSelected);
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            Begin();
        }

        /// <summary>
        /// Starts the cutscene (only once).
        /// </summary>
        public void Begin()
        {
            if (m_Started)
                return;

            m_Started = true;
            StartCoroutine(IntroRoutine());
        }

        IEnumerator IntroRoutine()
        {
            // This starts inside the select event, while the interaction manager is still updating the
            // interactor that grabbed the headset. Wait a frame before cancelling the selection and
            // deactivating the controllers, or XRI keeps processing objects that no longer exist.
            yield return null;

            // Release the headset from the player's hand and take control away from them.
            if (m_Interactable != null)
            {
                if (m_Interactable.interactionManager != null && m_Interactable.isSelected)
                    m_Interactable.interactionManager.CancelInteractableSelection((IXRSelectInteractable)m_Interactable);
                m_Interactable.enabled = false;
            }

            DisablePlayerControl();
            var hint = m_Headset != null ? m_Headset.GetComponentInParent<Interactables.Findable>() : null;
            if (hint != null)
                hint.Finish();

            var head = m_PlayerCamera.transform;
            var startPos = m_Headset.position;
            var startRot = m_Headset.rotation;

            // 1. Hands rise from below the view and reach for the sides of the headset.
            SetHandsVisible(true);
            var leftFrom = HeadPoint(new Vector3(-0.25f, -0.55f, 0.25f));
            var rightFrom = HeadPoint(new Vector3(0.25f, -0.55f, 0.25f));

            for (var t = 0f; t < m_ReachDuration; t += Time.deltaTime)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / m_ReachDuration);
                var lift = Mathf.Sin(k * Mathf.PI) * 0.12f; // arc upward on the way
                PlaceHand(m_LeftHand, m_LeftPalm, Vector3.Lerp(leftFrom, SidePoint(-1f), k) + Vector3.up * lift, HandRotation(-1f), 0f);
                PlaceHand(m_RightHand, m_RightPalm, Vector3.Lerp(rightFrom, SidePoint(1f), k) + Vector3.up * lift, HandRotation(1f), 0f);
                yield return null;
            }

            // 2. Fingers close around the headset.
            Play(m_GrabClip);
            for (var t = 0f; t < m_GripDuration; t += Time.deltaTime)
            {
                var curl = Mathf.SmoothStep(0f, 1f, t / m_GripDuration);
                PlaceHand(m_LeftHand, m_LeftPalm, SidePoint(-1f), HandRotation(-1f), curl);
                PlaceHand(m_RightHand, m_RightPalm, SidePoint(1f), HandRotation(1f), curl);
                yield return null;
            }

            // 3. Lift the headset up to the face, turning it to face the player, then fade out.
            var faded = false;
            Play(m_PowerOnClip);
            StartCoroutine(LightsOut());
            for (var t = 0f; t < m_LiftDuration; t += Time.deltaTime)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / m_LiftDuration);

                // Follow the player's head while it moves: aim for a point in front of the face.
                var faceRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(head.forward, Vector3.up).sqrMagnitude > 0.001f ? head.forward : Vector3.forward, Vector3.up);
                var nearFace = head.position + head.forward * 0.35f;
                var onFace = head.position + head.forward * 0.02f;

                // First half: rise to in front of the face. Second half: move onto it.
                var pos = k < 0.6f
                    ? Vector3.Lerp(startPos, nearFace, k / 0.6f)
                    : Vector3.Lerp(nearFace, onFace, (k - 0.6f) / 0.4f);

                m_Headset.SetPositionAndRotation(pos, Quaternion.Slerp(startRot, faceRot, Mathf.Clamp01(k / 0.6f)));

                PlaceHand(m_LeftHand, m_LeftPalm, SidePoint(-1f), HandRotation(-1f), 1f);
                PlaceHand(m_RightHand, m_RightPalm, SidePoint(1f), HandRotation(1f), 1f);

                var timeLeft = m_LiftDuration - t;
                if (m_Fade != null && timeLeft < m_FadeDuration)
                {
                    m_Fade.alpha = 1f - timeLeft / m_FadeDuration;
                    faded = true;
                }

                yield return null;
            }

            if (m_Fade != null)
                m_Fade.alpha = 1f;
            if (!faded && m_Fade == null)
                Debug.LogWarning($"{nameof(HeadsetIntro)} has no fade panel assigned.", this);

            // 4. Hold in the dark, then load the game.
            yield return new WaitForSeconds(m_DarkHold);

            if (!string.IsNullOrEmpty(m_NextScene))
                SceneManager.LoadSceneAsync(m_NextScene);
        }

        // Midnight: the lights stutter and die, the hum stops, and the clock reaches twelve.
        IEnumerator LightsOut()
        {
            yield return new WaitForSeconds(m_LightsOutDelay);
            var intensities = new float[m_RoomLights != null ? m_RoomLights.Length : 0];
            for (var i = 0; i < intensities.Length; i++)
                intensities[i] = m_RoomLights[i] != null ? m_RoomLights[i].intensity : 0f;

            for (var t = 0f; t < m_FlickerDuration;)
            {
                var on = Random.value < 0.45f;
                var level = on ? Random.Range(0.3f, 1f) : 0f;
                for (var i = 0; i < intensities.Length; i++)
                    if (m_RoomLights[i] != null)
                        m_RoomLights[i].intensity = intensities[i] * level;
                SetGlows(on);
                var step = Random.Range(0.04f, 0.12f);
                t += step;
                yield return new WaitForSeconds(step);
            }

            if (m_RoomLights != null)
                foreach (var light in m_RoomLights)
                    if (light != null)
                        light.enabled = false;
            SetGlows(false);
            if (m_Ambience != null)
                foreach (var source in m_Ambience)
                    if (source != null)
                        source.Stop();
            if (m_Clock != null)
                m_Clock.StrikeMidnight();
            Play(m_PowerDownClip);
        }

        void SetGlows(bool on)
        {
            if (m_LightGlows == null)
                return;
            var block = new MaterialPropertyBlock();
            foreach (var glow in m_LightGlows)
            {
                if (glow == null)
                    continue;
                glow.GetPropertyBlock(block);
                if (on)
                    block.Clear();
                else
                    block.SetColor("_EmissionColor", Color.black);
                glow.SetPropertyBlock(block);
            }
        }

        Vector3 HeadPoint(Vector3 local)
        {
            return m_PlayerCamera.transform.TransformPoint(local);
        }

        /// <summary>
        /// Point on the left (-1) or right (+1) side of the headset where a palm rests.
        /// </summary>
        Vector3 SidePoint(float side)
        {
            return m_Headset.TransformPoint(new Vector3(side * (m_HeadsetHalfWidth + 0.015f), 0f, m_GripDepth));
        }

        /// <summary>
        /// Hand rotation with fingers pointing along the headset's forward and the palm facing it.
        /// The hand models have fingers along +Z and the palm facing -Y.
        /// </summary>
        Quaternion HandRotation(float side)
        {
            // Left hand (side -1) rolls +90 so its palm faces +X (toward the headset); right rolls -90.
            return m_Headset.rotation * Quaternion.Euler(0f, 0f, -side * 90f);
        }

        void PlaceHand(Transform hand, Transform palm, Vector3 palmTarget, Quaternion rotation, float curl)
        {
            if (hand == null)
                return;

            hand.rotation = rotation;
            if (palm != null)
                hand.position += palmTarget - palm.position;
            else
                hand.position = palmTarget;

            SetCurl(hand, curl);
        }

        void CollectFingers(Transform hand)
        {
            if (hand == null)
                return;

            foreach (var bone in hand.GetComponentsInChildren<Transform>(true))
            {
                var n = bone.name;
                if (n.Contains("Thumb") || n.Contains("Tip") || n.Contains("Metacarpal"))
                    continue;
                // XR Hands naming (IndexProximal...) or PolyOne naming (J_Left_HandIndex1..3).
                var polyOneFinger = n.StartsWith("J_") && n.Length > 0 && char.IsDigit(n[n.Length - 1]);
                if (polyOneFinger || n.Contains("Proximal") || n.Contains("Intermediate") || n.Contains("Distal"))
                {
                    m_FingerBones.Add(bone);
                    m_FingerRest.Add(bone.localRotation);
                }
            }
        }

        void SetCurl(Transform hand, float curl)
        {
            for (var i = 0; i < m_FingerBones.Count; i++)
            {
                if (m_FingerBones[i].IsChildOf(hand))
                    m_FingerBones[i].localRotation = m_FingerRest[i] * Quaternion.Euler(m_GripCurl * curl, 0f, 0f);
            }
        }

        void SetHandsVisible(bool visible)
        {
            if (m_LeftHand != null)
                m_LeftHand.gameObject.SetActive(visible);
            if (m_RightHand != null)
                m_RightHand.gameObject.SetActive(visible);
        }

        void DisablePlayerControl()
        {
            if (m_PlayerRig == null)
                return;

            // Stop movement and turning.
            foreach (var provider in m_PlayerRig.GetComponentsInChildren<LocomotionProvider>(true))
                provider.enabled = false;

            // Hide the player's own hands/controllers (with their tooltips, rays and the flashlight)
            // so only the cutscene hands are seen. The scene changes afterwards, so nothing is restored.
            var cameraRoot = m_PlayerCamera.transform;
            var trackedRoot = cameraRoot.parent;
            if (trackedRoot != null)
            {
                foreach (Transform tracked in trackedRoot)
                {
                    if (tracked != cameraRoot)
                        tracked.gameObject.SetActive(false);
                }
            }

            foreach (var r in m_PlayerRig.GetComponentsInChildren<Renderer>())
            {
                if (r.transform.IsChildOf(cameraRoot) || !r.enabled)
                    continue;
                r.enabled = false;
                m_HiddenRenderers.Add(r);
            }
        }

        void Play(AudioClip clip)
        {
            if (m_AudioSource != null && clip != null)
                m_AudioSource.PlayOneShot(clip);
        }
    }
}
