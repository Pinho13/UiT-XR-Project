using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// A door left slightly open. The first time the player opens it, a figure lunges out of the room
    /// with a scream and then stays in the doorway. After that the door just opens and closes.
    /// </summary>
    public class JumpscareDoor : MonoBehaviour
    {
        [Header("Door")]
        [SerializeField, Tooltip("Hinge the door leaf rotates around (local Y axis).")]
        Transform m_Hinge;

        [SerializeField, Tooltip("Interactable on the door. Selecting it (grip, or trigger with a ray) opens or closes the door.")]
        XRBaseInteractable m_Interactable;

        [SerializeField, Tooltip("Hinge angle while the door is left ajar, in degrees.")]
        float m_AjarAngle = 15f;

        [SerializeField, Tooltip("Hinge angle when fully open, in degrees.")]
        float m_OpenAngle = 100f;

        [SerializeField, Tooltip("Hinge angle when closed, in degrees.")]
        float m_ClosedAngle;

        [SerializeField]
        float m_DoorSwingDuration = 0.45f;

        [SerializeField, Tooltip("Spatial audio source on the door for creaks (optional).")]
        AudioSource m_DoorAudio;

        [SerializeField]
        AudioClip m_DoorClip;

        [Header("Jumpscare")]
        [SerializeField, Tooltip("The figure that lunges out. Hidden until the scare.")]
        Transform m_Figure;

        [SerializeField, Tooltip("Where the figure starts, deep in the room.")]
        Transform m_FigureStart;

        [SerializeField, Tooltip("Where the figure ends up and stays, in the doorway.")]
        Transform m_FigureEnd;

        [SerializeField, Tooltip("Figure scale at the start, relative to its end scale.")]
        float m_StartScale = 0.35f;

        [SerializeField, Tooltip("Delay after the door starts opening before the figure lunges.")]
        float m_LungeDelay = 0.12f;

        [SerializeField, Tooltip("How long the lunge takes.")]
        float m_LungeDuration = 0.28f;

        [SerializeField, Tooltip("How hard the figure shakes while lunging, in meters.")]
        float m_LungeShake = 0.05f;

        [SerializeField, Tooltip("Slow sway while the figure waits in the doorway, in meters.")]
        float m_IdleSway = 0.015f;

        [SerializeField, Tooltip("Spatial audio source for the scream (on the figure).")]
        AudioSource m_ScareAudio;

        [SerializeField]
        AudioClip m_ScareClip;

        [SerializeField, Tooltip("Seconds to skip at the start of the scare clip, to cut silence before the sound.")]
        float m_ScareClipStartTime;

        [SerializeField, Tooltip("Light inside the room that flares and flickers during the scare (optional).")]
        Light m_RoomLight;

        [SerializeField]
        float m_ScareLightIntensity = 4f;

        [SerializeField, Tooltip("Objects that hide the room's inside (e.g. a black screen behind the gap). Turned off as soon as the door is first opened.")]
        GameObject[] m_HideOnScare;

        bool m_IsOpen;
        bool m_HasScared;
        bool m_FigureSettled;
        float m_RoomLightBaseIntensity;
        Vector3 m_FigureEndScale;
        Coroutine m_DoorRoutine;

        public bool hasScared => m_HasScared;
        public bool isOpen => m_IsOpen;

        void Awake()
        {
            if (m_Figure != null)
            {
                m_FigureEndScale = m_Figure.localScale;
                m_Figure.gameObject.SetActive(false);
            }

            if (m_RoomLight != null)
                m_RoomLightBaseIntensity = m_RoomLight.intensity;

            SetHingeAngle(m_AjarAngle);
        }

        void OnEnable()
        {
            if (m_Interactable != null)
                m_Interactable.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            if (m_Interactable != null)
                m_Interactable.selectEntered.RemoveListener(OnSelectEntered);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            Interact();
        }

        /// <summary>
        /// First use: opens the door and triggers the jumpscare. After that it toggles the door open or closed.
        /// </summary>
        public void Interact()
        {
            if (!m_HasScared)
            {
                m_HasScared = true;
                HideCovers();
                SwingTo(m_OpenAngle, true);
                StartCoroutine(JumpscareRoutine());
            }
            else if (m_IsOpen)
            {
                SwingTo(m_ClosedAngle, false);
            }
            else
            {
                SwingTo(m_OpenAngle, true);
            }
        }

        void HideCovers()
        {
            if (m_HideOnScare == null)
                return;

            foreach (var cover in m_HideOnScare)
            {
                if (cover != null)
                    cover.SetActive(false);
            }
        }

        void SwingTo(float angle, bool open)
        {
            m_IsOpen = open;
            if (m_DoorAudio != null && m_DoorClip != null)
                m_DoorAudio.PlayOneShot(m_DoorClip);

            if (m_DoorRoutine != null)
                StopCoroutine(m_DoorRoutine);
            m_DoorRoutine = StartCoroutine(SwingRoutine(angle));
        }

        IEnumerator SwingRoutine(float target)
        {
            var start = m_Hinge != null ? NormalizeAngle(m_Hinge.localEulerAngles.y) : target;
            for (var t = 0f; t < m_DoorSwingDuration; t += Time.deltaTime)
            {
                var k = 1f - Mathf.Pow(1f - t / m_DoorSwingDuration, 3f);
                SetHingeAngle(Mathf.Lerp(start, target, k));
                yield return null;
            }

            SetHingeAngle(target);
            m_DoorRoutine = null;
        }

        IEnumerator JumpscareRoutine()
        {
            if (m_Figure == null || m_FigureStart == null || m_FigureEnd == null)
                yield break;

            yield return new WaitForSeconds(m_LungeDelay);

            m_Figure.SetPositionAndRotation(m_FigureStart.position, m_FigureEnd.rotation);
            m_Figure.localScale = m_FigureEndScale * m_StartScale;
            m_Figure.gameObject.SetActive(true);

            Player.PlayerBreathing.AddExertion(1f);
            if (m_ScareAudio != null && m_ScareClip != null)
            {
                m_ScareAudio.clip = m_ScareClip;
                m_ScareAudio.time = Mathf.Clamp(m_ScareClipStartTime, 0f, Mathf.Max(0f, m_ScareClip.length - 0.01f));
                m_ScareAudio.Play();
            }

            if (m_RoomLight != null)
                m_RoomLight.intensity = m_ScareLightIntensity;

            for (var t = 0f; t < m_LungeDuration; t += Time.deltaTime)
            {
                // Ease out: very fast at first, then slams to a stop.
                var k = 1f - Mathf.Pow(1f - t / m_LungeDuration, 4f);
                var shake = Random.insideUnitSphere * (m_LungeShake * (1f - k * 0.5f));
                m_Figure.position = Vector3.LerpUnclamped(m_FigureStart.position, m_FigureEnd.position, k) + shake;
                m_Figure.localScale = m_FigureEndScale * Mathf.Lerp(m_StartScale, 1f, k);
                yield return null;
            }

            m_Figure.position = m_FigureEnd.position;
            m_Figure.localScale = m_FigureEndScale;
            m_FigureSettled = true;
            Game.GameManager.TryAddScore(25, "Survived Warius Mang");
        }

        void Update()
        {
            if (!m_FigureSettled)
                return;

            // Stay in the doorway, slowly swaying and "breathing", while the light flickers.
            var time = Time.time;
            m_Figure.position = m_FigureEnd.position + m_FigureEnd.right * (Mathf.Sin(time * 0.7f) * m_IdleSway)
                + Vector3.up * (Mathf.Sin(time * 1.3f) * m_IdleSway * 0.5f);
            m_Figure.localScale = m_FigureEndScale * (1f + Mathf.Sin(time * 1.1f) * 0.01f);

            if (m_RoomLight != null)
            {
                var flicker = Mathf.PerlinNoise(time * 8f, 0.37f);
                m_RoomLight.intensity = flicker > 0.3f
                    ? Mathf.Lerp(m_RoomLightBaseIntensity, m_ScareLightIntensity * 0.5f, flicker)
                    : 0.05f;
            }
        }

        void SetHingeAngle(float angle)
        {
            if (m_Hinge != null)
                m_Hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        }

        static float NormalizeAngle(float angle)
        {
            return angle > 180f ? angle - 360f : angle;
        }
    }
}
