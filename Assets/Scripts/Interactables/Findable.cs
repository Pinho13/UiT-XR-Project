using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// Helps the player find something they need. When the flashlight beam lands on it, a soft glowing outline
    /// fades in around it; and while the player is nearby, a quiet chime plays from it, more often the closer
    /// they get, so they can tell where to look.
    /// </summary>
    /// <remarks>
    /// The hints stop while it is held, and for good once it is used up (its grab is switched off, e.g. a hammer
    /// piece locked into place) or, with <see cref="m_DoneOnceGrabbed"/>, once it has been picked up.
    /// The outline renderers are children made in the editor with smoothed normals (see the find hints tool).
    /// </remarks>
    public class Findable : MonoBehaviour
    {
        [Header("Outline")]
        [SerializeField, Tooltip("Outline renderers (UiT/Find Outline) around this object's meshes.")]
        Renderer[] m_Outlines;

        [SerializeField, Tooltip("Seconds the outline stays after the beam moves off.")]
        float m_OutlineHold = 1.5f;

        [SerializeField, Tooltip("How close to the centre of the beam it must be, 1 being the whole cone.")]
        float m_BeamShare = 0.8f;

        [Header("Chime")]
        [SerializeField, Tooltip("Quiet sound played from here while the player is near. Leave empty for no sound.")]
        AudioClip m_Chime;

        [SerializeField, Tooltip("Distance (m) at which the chime starts.")]
        float m_ChimeRange = 7f;

        [SerializeField, Tooltip("Seconds between chimes when the player is at the edge of the range, and right next to it.")]
        Vector2 m_ChimeInterval = new Vector2(4.5f, 1.6f);

        [SerializeField, Range(0f, 1f)]
        float m_ChimeVolume = 0.45f;

        [Header("When it's found")]
        [SerializeField, Tooltip("Stop all hints for good the first time it is picked up (e.g. a note).")]
        bool m_DoneOnceGrabbed;

        static readonly List<Flashlight> s_Flashlights = new List<Flashlight>();
        static float s_NextFlashlightSearch;
        static MaterialPropertyBlock s_Block;
        static readonly int k_Fade = Shader.PropertyToID("_Fade");

        XRGrabInteractable m_Grab;
        AudioSource m_Audio;
        Collider[] m_Colliders;
        float m_Fade;
        float m_LitUntil = -1f;
        float m_NextCheck;
        float m_NextChime;
        bool m_Done;
        bool m_Highlighted;

        /// <summary>Whether the hints have finished for good.</summary>
        public bool done => m_Done;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Flashlights.Clear();
            s_NextFlashlightSearch = 0f;
        }

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Colliders = GetComponentsInChildren<Collider>();
            if (m_Chime != null)
            {
                m_Audio = gameObject.AddComponent<AudioSource>();
                m_Audio.playOnAwake = false;
                m_Audio.spatialBlend = 1f;
                m_Audio.rolloffMode = AudioRolloffMode.Linear;
                m_Audio.minDistance = 1f;
                m_Audio.maxDistance = m_ChimeRange * 1.3f;
                m_Audio.dopplerLevel = 0f;
            }
            SetFade(0f);
            m_NextChime = Time.time + Random.Range(1f, 3f);
        }

        void OnEnable()
        {
            if (m_Grab != null)
                m_Grab.selectEntered.AddListener(OnGrabbed);
        }

        void OnDisable()
        {
            if (m_Grab != null)
                m_Grab.selectEntered.RemoveListener(OnGrabbed);
            SetFade(0f);
        }

        void OnGrabbed(UnityEngine.XR.Interaction.Toolkit.SelectEnterEventArgs args)
        {
            if (m_DoneOnceGrabbed)
                Finish();
        }

        /// <summary>Shows the outline regardless of the flashlight, e.g. to point out what to do next.</summary>
        public void Highlight(bool on) => m_Highlighted = on;

        /// <summary>Stops every hint for good.</summary>
        public void Finish()
        {
            m_Done = true;
            m_LitUntil = -1f;
        }

        void Update()
        {
            if (!m_Done && m_Grab != null && !m_Grab.enabled)
                Finish(); // used up, e.g. locked into the hammer

            var held = m_Grab != null && m_Grab.isSelected;
            var active = !m_Done && !held && Game.GameSettings.findHints;

            if (active && Time.time >= m_NextCheck)
            {
                m_NextCheck = Time.time + 0.1f;
                if (InBeam())
                    m_LitUntil = Time.time + m_OutlineHold;
            }

            var target = (active && Time.time < m_LitUntil) || (m_Highlighted && !held && !m_Done) ? 1f : 0f;
            var speed = target > m_Fade ? 4f : 1.5f;
            var fade = Mathf.MoveTowards(m_Fade, target, speed * Time.deltaTime);
            if (!Mathf.Approximately(fade, m_Fade))
                SetFade(fade);

            if (active && m_Audio != null)
                UpdateChime();
        }

        void UpdateChime()
        {
            var cam = Camera.main;
            if (cam == null || Time.time < m_NextChime)
                return;
            var offset = transform.position - cam.transform.position;
            // Only on the player's own floor, so it never calls through a ceiling.
            var distance = offset.magnitude;
            if (distance > m_ChimeRange || Mathf.Abs(offset.y) > 2.6f)
            {
                m_NextChime = Time.time + 0.5f;
                return;
            }
            var near = 1f - distance / m_ChimeRange;
            m_Audio.pitch = Random.Range(0.97f, 1.03f);
            m_Audio.PlayOneShot(m_Chime, m_ChimeVolume * Mathf.Lerp(0.5f, 1f, near));
            m_NextChime = Time.time + Mathf.Lerp(m_ChimeInterval.x, m_ChimeInterval.y, near);
        }

        bool InBeam()
        {
            if (Time.time >= s_NextFlashlightSearch || s_Flashlights.Count == 0)
            {
                s_NextFlashlightSearch = Time.time + 2f;
                s_Flashlights.Clear();
                s_Flashlights.AddRange(FindObjectsByType<Flashlight>(FindObjectsSortMode.None));
            }

            var centre = Centre();
            foreach (var flashlight in s_Flashlights)
            {
                if (flashlight == null || !flashlight.isOn)
                    continue;
                var light = flashlight.spotLight;
                if (light == null || !light.isActiveAndEnabled)
                    continue;

                var from = light.transform.position;
                var toTarget = centre - from;
                var distance = toTarget.magnitude;
                if (distance > Mathf.Max(light.range, 6f) || distance < 0.05f)
                    continue;
                var angle = Vector3.Angle(light.transform.forward, toTarget);
                if (angle > light.spotAngle * 0.5f * m_BeamShare)
                    continue;

                // Something in between (a wall, a desk) blocks the light.
                if (Physics.Raycast(from, toTarget / distance, out var hit, distance - 0.02f, ~((1 << 2) | (1 << 8)), QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(flashlight.transform.root))
                    continue;
                return true;
            }
            return false;
        }

        Vector3 Centre()
        {
            if (m_Colliders.Length == 0)
                return transform.position;
            var bounds = m_Colliders[0].bounds;
            for (var i = 1; i < m_Colliders.Length; i++)
                bounds.Encapsulate(m_Colliders[i].bounds);
            return bounds.center;
        }

        void SetFade(float fade)
        {
            m_Fade = fade;
            if (m_Outlines == null)
                return;
            s_Block ??= new MaterialPropertyBlock();
            foreach (var outline in m_Outlines)
            {
                if (outline == null)
                    continue;
                outline.enabled = fade > 0.001f;
                outline.GetPropertyBlock(s_Block);
                s_Block.SetFloat(k_Fade, fade);
                outline.SetPropertyBlock(s_Block);
            }
        }
    }
}
