using System.Collections;
using UnityEngine;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// A door that swings open around a hinge when told to (e.g. by a <see cref="KeypadLock"/>).
    /// </summary>
    public class SwingDoor : MonoBehaviour
    {
        [SerializeField, Tooltip("Hinge the door leaf rotates around (local Y axis).")]
        Transform m_Hinge;

        [SerializeField, Tooltip("Hinge angle when closed, in degrees.")]
        float m_ClosedAngle;

        [SerializeField, Tooltip("Hinge angle when open, in degrees.")]
        float m_OpenAngle = 90f;

        [SerializeField]
        float m_SwingDuration = 1.2f;

        [SerializeField, Tooltip("Spatial audio source on the door (optional).")]
        AudioSource m_AudioSource;

        [SerializeField]
        AudioClip m_OpenClip;

        bool m_IsOpen;

        public bool isOpen => m_IsOpen;

        void Awake()
        {
            SetAngle(m_ClosedAngle);
        }

        public void Open()
        {
            if (m_IsOpen)
                return;

            m_IsOpen = true;
            if (m_AudioSource != null && m_OpenClip != null)
                m_AudioSource.PlayOneShot(m_OpenClip);

            StartCoroutine(SwingRoutine(m_ClosedAngle, m_OpenAngle));
        }

        IEnumerator SwingRoutine(float from, float to)
        {
            for (var t = 0f; t < m_SwingDuration; t += Time.deltaTime)
            {
                var k = Mathf.SmoothStep(0f, 1f, t / m_SwingDuration);
                SetAngle(Mathf.Lerp(from, to, k));
                yield return null;
            }

            SetAngle(to);
        }

        void SetAngle(float angle)
        {
            if (m_Hinge != null)
                m_Hinge.localRotation = Quaternion.Euler(0f, angle, 0f);
        }
    }
}
