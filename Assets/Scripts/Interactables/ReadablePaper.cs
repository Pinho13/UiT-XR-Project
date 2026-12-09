using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// A sheet of paper with writing on it. Picked up, it turns its written side toward the player's eyes and
    /// brightens a little, as if held up to the light, so it can always be read, even in the dark.
    /// </summary>
    /// <remarks>
    /// The written side is the sheet's -Z face. The grab doesn't track rotation; this sets it instead.
    /// </remarks>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class ReadablePaper : MonoBehaviour
    {
        [SerializeField, Tooltip("Renderer of the sheet itself; its material needs emission enabled.")]
        Renderer m_Sheet;

        [SerializeField, Tooltip("How bright the sheet gets while held.")]
        Color m_ReadingGlow = new Color(0.62f, 0.6f, 0.56f);

        [SerializeField, Tooltip("Degrees the sheet leans back, like a page held in front of the face.")]
        float m_Lean = 15f;

        [SerializeField, Tooltip("Played when the paper is picked up.")]
        AudioClip m_PickUpClip;

        [SerializeField, Range(0f, 1f)]
        float m_Volume = 0.6f;

        static MaterialPropertyBlock s_Block;
        static readonly int k_Emission = Shader.PropertyToID("_EmissionColor");

        XRGrabInteractable m_Grab;
        AudioSource m_Audio;
        float m_Glow;

        /// <summary>Whether the paper has been picked up at least once.</summary>
        public bool hasBeenRead { get; private set; }

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            m_Grab.trackRotation = false;
            if (m_PickUpClip != null)
            {
                m_Audio = gameObject.AddComponent<AudioSource>();
                m_Audio.playOnAwake = false;
                m_Audio.spatialBlend = 1f;
                m_Audio.minDistance = 0.5f;
                m_Audio.maxDistance = 6f;
                m_Audio.rolloffMode = AudioRolloffMode.Linear;
            }
            SetGlow(0f);
        }

        void OnEnable()
        {
            m_Grab.selectEntered.AddListener(OnGrabbed);
            m_Grab.selectExited.AddListener(OnReleased);
        }

        void OnDisable()
        {
            m_Grab.selectEntered.RemoveListener(OnGrabbed);
            m_Grab.selectExited.RemoveListener(OnReleased);
        }

        void OnGrabbed(SelectEnterEventArgs args)
        {
            hasBeenRead = true;
            if (m_Audio != null)
            {
                m_Audio.pitch = Random.Range(0.92f, 1.08f);
                m_Audio.PlayOneShot(m_PickUpClip, m_Volume);
            }
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (m_Audio != null)
            {
                m_Audio.pitch = Random.Range(0.85f, 0.95f);
                m_Audio.PlayOneShot(m_PickUpClip, m_Volume * 0.6f);
            }
        }

        void Update()
        {
            var target = m_Grab.isSelected ? 1f : 0f;
            if (!Mathf.Approximately(m_Glow, target))
                SetGlow(Mathf.MoveTowards(m_Glow, target, Time.deltaTime * 3f));
        }

        void LateUpdate() => Face();

        // Turn the written side toward the eyes, upright to the head, leaning back a little.
        void Face()
        {
            if (!m_Grab.isSelected)
                return;
            var cam = Camera.main;
            if (cam == null)
                return;
            var head = cam.transform;
            var toPaper = transform.position - head.position;
            if (toPaper.sqrMagnitude < 1e-4f)
                return;
            var look = Quaternion.LookRotation(toPaper.normalized, head.up);
            var target = look * Quaternion.Euler(-m_Lean, 0f, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-Time.deltaTime * 14f));
        }

        void SetGlow(float glow)
        {
            m_Glow = glow;
            if (m_Sheet == null)
                return;
            s_Block ??= new MaterialPropertyBlock();
            m_Sheet.GetPropertyBlock(s_Block);
            s_Block.SetColor(k_Emission, m_ReadingGlow * glow);
            m_Sheet.SetPropertyBlock(s_Block);
        }
    }
}
