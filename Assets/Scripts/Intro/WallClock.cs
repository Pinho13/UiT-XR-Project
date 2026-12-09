using UnityEngine;

namespace UiTEscapeRoom.Intro
{
    /// <summary>
    /// A ticking wall clock that shows a few minutes to midnight and creeps toward it while the player is in
    /// the room. It stops just short of twelve; <see cref="StrikeMidnight"/> moves it the last bit.
    /// </summary>
    public class WallClock : MonoBehaviour
    {
        [SerializeField]
        Transform m_HourHand;

        [SerializeField]
        Transform m_MinuteHand;

        [SerializeField]
        Transform m_SecondHand;

        [SerializeField, Tooltip("Time shown at the start, in seconds after 23:00.")]
        float m_StartSeconds = 57 * 60f;

        [SerializeField, Tooltip("The clock never goes past this until midnight is struck (seconds after 23:00).")]
        float m_StopSeconds = 59 * 60f + 52f;

        [SerializeField]
        AudioSource m_TickSource;

        [SerializeField]
        AudioClip m_TickClip;

        Quaternion m_HourRest, m_MinuteRest, m_SecondRest;
        float m_HourRestAngle, m_MinuteRestAngle, m_SecondRestAngle;
        float m_Seconds;
        int m_LastTick = -1;
        bool m_Midnight;

        void Awake()
        {
            Rest(m_HourHand, out m_HourRest, out m_HourRestAngle);
            Rest(m_MinuteHand, out m_MinuteRest, out m_MinuteRestAngle);
            Rest(m_SecondHand, out m_SecondRest, out m_SecondRestAngle);
            m_Seconds = m_StartSeconds;
            Show();
        }

        void Update()
        {
            if (m_Midnight)
                return;
            m_Seconds = Mathf.Min(m_Seconds + Time.deltaTime, m_StopSeconds);
            var whole = Mathf.FloorToInt(m_Seconds);
            if (whole != m_LastTick)
            {
                m_LastTick = whole;
                if (m_TickSource != null && m_TickClip != null && m_Seconds < m_StopSeconds)
                    m_TickSource.PlayOneShot(m_TickClip);
                Show();
            }
        }

        /// <summary>Jumps to 00:00 and stops ticking.</summary>
        public void StrikeMidnight()
        {
            m_Midnight = true;
            m_Seconds = 60 * 60f;
            Show();
        }

        /// <summary>Shows seven in the morning and stops ticking: the player has slept through the night.</summary>
        public void ShowMorning()
        {
            m_Midnight = true;
            m_Seconds = 8 * 3600f;
            Show();
        }

        // Hands jump a whole second at a time, as a quartz clock's do.
        void Show()
        {
            var s = Mathf.Floor(m_Seconds);
            var hours = 11f + s / 3600f;
            Set(m_HourHand, m_HourRest, m_HourRestAngle, hours / 12f * 360f);
            Set(m_MinuteHand, m_MinuteRest, m_MinuteRestAngle, (s / 60f) % 60f * 6f);
            Set(m_SecondHand, m_SecondRest, m_SecondRestAngle, s % 60f * 6f);
        }

        // Angle (clockwise from twelve, as seen from the front) the hand points at in its modelled pose.
        void Rest(Transform hand, out Quaternion rotation, out float angle)
        {
            rotation = hand != null ? hand.localRotation : Quaternion.identity;
            angle = 0f;
            if (hand == null)
                return;
            var renderer = hand.GetComponent<Renderer>();
            if (renderer == null)
                return;
            var offset = renderer.bounds.center - hand.position;
            angle = Clockwise(offset);
        }

        float Clockwise(Vector3 worldDirection)
        {
            // The clock's forward points out of the face, toward the viewer.
            var normal = transform.forward;
            var up = Vector3.ProjectOnPlane(transform.up, normal).normalized;
            var right = Vector3.Cross(normal, up); // viewer's right when looking at the face
            var d = Vector3.ProjectOnPlane(worldDirection, normal);
            return Mathf.Atan2(Vector3.Dot(d, right), Vector3.Dot(d, up)) * Mathf.Rad2Deg;
        }

        void Set(Transform hand, Quaternion rest, float restAngle, float angle)
        {
            if (hand == null)
                return;
            hand.localRotation = rest;
            // A positive turn about an axis looks clockwise from the end it points to: here, the viewer.
            hand.rotation = Quaternion.AngleAxis(angle - restAngle, transform.forward) * hand.rotation;
        }
    }
}
