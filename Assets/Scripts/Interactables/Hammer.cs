using UiTEscapeRoom.Effects;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// Put on the hammer head. Each physics step it sweeps the head along its path, so even a fast swing
    /// can't pass through what it hits. A landed swing is passed to the <see cref="IHammerTarget"/> it struck
    /// (which breaks and plays its own effects), and the hand holding the hammer feels it.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Hammer : MonoBehaviour
    {
        [SerializeField, Tooltip("Head speed (m/s) needed to do damage.")]
        float m_BreakSpeed = 1.5f;

        [SerializeField, Tooltip("Slowest head speed (m/s) that counts as a hit at all.")]
        float m_MinSpeed = 0.5f;

        [SerializeField, Tooltip("Head speed (m/s) of the hardest possible swing.")]
        float m_MaxSpeed = 5f;

        [SerializeField, Tooltip("Minimum time between two hits, in seconds.")]
        float m_HitCooldown = 0.18f;

        [SerializeField, Tooltip("Radius of the head for the sweep, in metres.")]
        float m_HeadRadius = 0.045f;

        [SerializeField, Tooltip("Layers the head can hit.")]
        LayerMask m_HitLayers = ~0;

        [SerializeField, Tooltip("Spatial audio source on the head.")]
        AudioSource m_AudioSource;

        [SerializeField, Tooltip("Played when a hit is too weak to break anything.")]
        AudioClip m_ThudClip;

        [SerializeField, Tooltip("Rush of air played on a fast swing.")]
        AudioClip[] m_WhooshClips;

        [SerializeField, Tooltip("Head speed (m/s) that makes a whoosh.")]
        float m_WhooshSpeed = 2.6f;

        float m_LastWhoosh = -1f;

        Vector3 m_LastPosition;
        Vector3 m_Velocity;
        float m_LastHitTime = -1f;
        XRGrabInteractable m_Grab;
        readonly RaycastHit[] m_Hits = new RaycastHit[8];

        /// <summary>Current speed of the head in meters per second.</summary>
        public float speed => m_Velocity.magnitude;

        void Awake()
        {
            GetComponent<Collider>().isTrigger = true;
            m_Grab = GetComponentInParent<XRGrabInteractable>();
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
            var travel = position - m_LastPosition;
            m_Velocity = travel / Time.fixedDeltaTime;
            var from = m_LastPosition;
            m_LastPosition = position;

            // A jump this big is a teleport (spawned, snapped to a hand), not a swing.
            if (travel.sqrMagnitude > 0.16f)
            {
                m_Velocity = Vector3.zero;
                return;
            }

            Whoosh();

            if (speed < m_MinSpeed || Time.time - m_LastHitTime < m_HitCooldown || travel.sqrMagnitude < 1e-8f)
                return;

            // Sweep from slightly behind the last position, so a head resting against a surface still connects.
            var direction = travel.normalized;
            var start = from - direction * m_HeadRadius;
            var count = Physics.SphereCastNonAlloc(start, m_HeadRadius, direction, m_Hits, travel.magnitude + m_HeadRadius,
                m_HitLayers, QueryTriggerInteraction.Ignore);

            var best = -1;
            for (var i = 0; i < count; i++)
            {
                var h = m_Hits[i];
                if (h.distance <= 0f || IsOwn(h.collider))
                    continue; // started inside it, or part of this hammer
                if (best < 0 || h.distance < m_Hits[best].distance)
                    best = i;
            }
            if (best < 0)
                return;

            Strike(m_Hits[best]);
        }

        // A fast swing of a held hammer cuts the air; swinging also makes the player breathe harder.
        void Whoosh()
        {
            if (m_Grab == null || !m_Grab.isSelected || speed < m_WhooshSpeed || Time.time - m_LastWhoosh < 0.45f)
                return;
            m_LastWhoosh = Time.time;
            Player.PlayerBreathing.AddExertion(0.08f);
            if (m_AudioSource != null && m_WhooshClips != null && m_WhooshClips.Length > 0)
            {
                var k = Mathf.InverseLerp(m_WhooshSpeed, m_MaxSpeed, speed);
                m_AudioSource.PlayOneShot(m_WhooshClips[Random.Range(0, m_WhooshClips.Length)], Mathf.Lerp(0.35f, 0.8f, k));
            }
        }

        bool IsOwn(Collider other)
        {
            var root = m_Grab != null ? m_Grab.transform : transform.root;
            return other.transform.IsChildOf(root);
        }

        void Strike(RaycastHit raycastHit)
        {
            m_LastHitTime = Time.time;
            var strength = Mathf.InverseLerp(m_MinSpeed, m_MaxSpeed, speed);
            var hit = new HammerHit
            {
                point = raycastHit.point,
                normal = raycastHit.normal,
                velocity = m_Velocity,
                strength = strength,
                strong = speed >= m_BreakSpeed,
                collider = raycastHit.collider,
            };

            var target = raycastHit.collider.GetComponentInParent<IHammerTarget>();
            if (target != null)
            {
                target.OnHammerHit(hit);
            }
            else
            {
                // Any other surface: a knock, some dust, a little shake.
                ImpactEffects.Hit(Surface.Hard, hit.point, hit.normal, strength * 0.6f);
                CameraShake.Add(Mathf.Lerp(0.04f, 0.1f, strength));
                if (m_AudioSource != null && m_ThudClip != null && !ImpactEffects.exists)
                    m_AudioSource.PlayOneShot(m_ThudClip);
            }

            Buzz(Mathf.Lerp(0.35f, 1f, strength), Mathf.Lerp(0.05f, 0.14f, strength));
            Player.PlayerBreathing.AddExertion(Mathf.Lerp(0.05f, 0.15f, strength));
        }

        void Buzz(float amplitude, float duration)
        {
            if (m_Grab == null)
                return;
            foreach (var interactor in m_Grab.interactorsSelecting)
            {
                if (interactor is XRBaseInputInteractor input)
                    input.SendHapticImpulse(amplitude, duration);
            }
        }
    }
}
