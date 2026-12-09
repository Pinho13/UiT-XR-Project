using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Fades the view to black when the player's head is pushed into level geometry,
    /// so leaning in real life cannot be used to look through walls.
    /// The same fade opens the game from black and blinks the view on each teleport.
    /// Put it on the main camera; it builds its own fade quad.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class HeadWallFade : MonoBehaviour
    {
        [SerializeField] LayerMask m_Geometry = ~((1 << 2) | (1 << 5) | (1 << 8));
        [SerializeField] float m_HeadRadius = 0.12f;
        [SerializeField] float m_FadeDistance = 0.08f;
        [SerializeField] float m_FadeSpeed = 10f;
        [SerializeField] Material m_FadeMaterial;
        [SerializeField, Tooltip("Seconds the view takes to fade in from black when the game starts.")]
        float m_StartFadeTime = 1.5f;
        [SerializeField, Tooltip("Seconds the view takes to clear after a teleport.")]
        float m_TeleportBlinkTime = 0.3f;

        float m_Blink;
        float m_BlinkTime;
        LocomotionProvider[] m_Teleports;

        Transform m_Rig;
        Renderer m_Quad;
        MaterialPropertyBlock m_Block;
        float m_Alpha;
        readonly Collider[] m_Hits = new Collider[8];

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        void Awake()
        {
            var controller = GetComponentInParent<CharacterController>();
            m_Rig = controller != null ? controller.transform : transform.root;

            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Head Wall Fade";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            quad.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
            m_Quad = quad.GetComponent<Renderer>();
            m_Quad.sharedMaterial = m_FadeMaterial;
            m_Quad.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Quad.receiveShadows = false;
            m_Quad.enabled = false;
            m_Block = new MaterialPropertyBlock();

            Blink(m_StartFadeTime);
        }

        void OnEnable()
        {
            m_Teleports = FindObjectsByType<TeleportationProvider>(FindObjectsSortMode.None);
            foreach (var provider in m_Teleports)
                provider.locomotionEnded += OnTeleported;
        }

        void OnDisable()
        {
            if (m_Teleports == null)
                return;
            foreach (var provider in m_Teleports)
                if (provider != null)
                    provider.locomotionEnded -= OnTeleported;
        }

        void OnTeleported(LocomotionProvider provider) => Blink(m_TeleportBlinkTime);

        /// <summary>
        /// Cuts the view to black and fades it back in over the given seconds.
        /// </summary>
        public void Blink(float seconds)
        {
            m_Blink = 1f;
            m_BlinkTime = Mathf.Max(0.01f, seconds);
        }

        void LateUpdate()
        {
            float target = Mathf.Clamp01(Penetration() / m_FadeDistance);
            m_Alpha = Mathf.MoveTowards(m_Alpha, target, m_FadeSpeed * Time.deltaTime);
            m_Blink = Mathf.MoveTowards(m_Blink, 0f, Time.deltaTime / m_BlinkTime);
            // Ease the blink so most of the fade happens early and the last bit clears gently.
            float alpha = Mathf.Max(m_Alpha, m_Blink * m_Blink);

            bool visible = alpha > 0.001f && m_FadeMaterial != null;
            m_Quad.enabled = visible;
            if (!visible)
                return;

            m_Block.SetColor(k_BaseColor, new Color(0f, 0f, 0f, alpha));
            m_Quad.SetPropertyBlock(m_Block);
        }

        float Penetration()
        {
            var head = transform.position;
            int count = Physics.OverlapSphereNonAlloc(head, m_HeadRadius, m_Hits, m_Geometry, QueryTriggerInteraction.Ignore);
            float deepest = 0f;
            for (int i = 0; i < count; i++)
            {
                var hit = m_Hits[i];
                if (hit.transform.IsChildOf(m_Rig) || hit.attachedRigidbody != null && !hit.attachedRigidbody.isKinematic)
                    continue;

                var closest = hit.ClosestPoint(head);
                float depth = (closest - head).sqrMagnitude < 1e-8f
                    ? m_HeadRadius + m_FadeDistance
                    : m_HeadRadius - Vector3.Distance(closest, head);
                deepest = Mathf.Max(deepest, depth);
            }
            return deepest;
        }
    }
}
