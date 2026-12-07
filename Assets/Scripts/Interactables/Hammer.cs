using UnityEngine;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// Put on the hammer head's trigger collider. Hitting a <see cref="Breakable"/> fast enough breaks it;
    /// a slower hit only makes a thud.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Hammer : MonoBehaviour
    {
        [SerializeField, Tooltip("Head speed (m/s) needed to break something.")]
        float m_BreakSpeed = 1.5f;

        [SerializeField, Tooltip("Minimum time between two hits, in seconds.")]
        float m_HitCooldown = 0.2f;

        [SerializeField, Tooltip("Spatial audio source on the head.")]
        AudioSource m_AudioSource;

        [SerializeField, Tooltip("Played when a hit is too weak to break anything.")]
        AudioClip m_ThudClip;

        Vector3 m_LastPosition;
        Vector3 m_Velocity;
        float m_LastHitTime = -1f;

        /// <summary>Current speed of the head in meters per second.</summary>
        public float speed => m_Velocity.magnitude;

        void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        void OnEnable()
        {
            m_LastPosition = transform.position;
            m_Velocity = Vector3.zero;
        }

        void FixedUpdate()
        {
            // Track the head's own speed: a held hammer is kinematic, so its Rigidbody reports no velocity.
            var position = transform.position;
            m_Velocity = (position - m_LastPosition) / Time.fixedDeltaTime;
            m_LastPosition = position;
        }

        void OnTriggerEnter(Collider other)
        {
            var breakable = other.GetComponentInParent<Breakable>();
            if (breakable == null || breakable.isBroken)
                return;

            if (Time.time - m_LastHitTime < m_HitCooldown)
                return;

            m_LastHitTime = Time.time;
            var hitPoint = other.ClosestPoint(transform.position);

            if (speed >= m_BreakSpeed)
            {
                breakable.Hit(hitPoint, m_Velocity);
            }
            else
            {
                if (m_AudioSource != null && m_ThudClip != null)
                    m_AudioSource.PlayOneShot(m_ThudClip);
            }
        }
    }
}
