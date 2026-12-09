using UnityEngine;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// A kinematic capsule that follows the player's body and shoves loose props (chairs, bins) out of the way.
    /// </summary>
    /// <remarks>
    /// The character controller ignores every collider on the props layer, so walking is never blocked by them. Instead this
    /// capsule, on a layer that only touches props, pushes them aside so they slide and swing around.
    /// Large jumps (teleports) move the capsule without sweeping through everything in between.
    /// </remarks>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class PlayerBodyPusher : MonoBehaviour
    {
        [SerializeField, Tooltip("The player's body to follow.")]
        CharacterController m_Body;

        [SerializeField, Tooltip("Capsule radius, in metres. A little wider than the body so props move before the player reaches them.")]
        float m_Radius = 0.24f;

        [SerializeField, Tooltip("Capsule height from the feet, in metres. Kept low so it pushes props at seat height and held objects don't hit it.")]
        float m_Height = 0.85f;

        [SerializeField, Tooltip("A move longer than this in one physics step counts as a teleport, in metres.")]
        float m_TeleportDistance = 0.5f;

        Rigidbody m_Rigidbody;
        CapsuleCollider m_Capsule;

        void Awake()
        {
            m_Rigidbody = GetComponent<Rigidbody>();
            m_Rigidbody.isKinematic = true;
            m_Rigidbody.interpolation = RigidbodyInterpolation.None;
            m_Rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            m_Capsule = GetComponent<CapsuleCollider>();
            m_Capsule.radius = m_Radius;
            m_Capsule.height = m_Height;
            m_Capsule.center = new Vector3(0f, m_Height * 0.5f, 0f);
            m_Capsule.direction = 1;

            // Not a child of the rig: it must move through the physics engine to push things.
            transform.SetParent(null, true);
        }

        [SerializeField, Tooltip("Layer of the props the player walks through and shoves.")]
        string m_PropsLayerName = "Props";

        void Start()
        {
            if (m_Body == null)
                return;

            m_Rigidbody.position = Feet();

            // Let the player walk through props: ignore each one individually rather than excluding the layer.
            var props = LayerMask.NameToLayer(m_PropsLayerName);
            if (props < 0)
                return;
            foreach (var col in FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (col.gameObject.layer == props)
                    Physics.IgnoreCollision(m_Body, col, true);
            }
        }

        void FixedUpdate()
        {
            if (m_Body == null)
                return;

            var target = Feet();
            if ((target - m_Rigidbody.position).sqrMagnitude > m_TeleportDistance * m_TeleportDistance)
                m_Rigidbody.position = target;
            else
                m_Rigidbody.MovePosition(target);
        }

        Vector3 Feet()
        {
            var t = m_Body.transform;
            var centre = t.TransformPoint(m_Body.center);
            return centre - t.up * (m_Body.height * 0.5f * t.lossyScale.y);
        }
    }
}
