using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UiTEscapeRoom.Interactables;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// One poke button on a <see cref="KeypadLock"/>.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class KeypadButton : MonoBehaviour, IPokeButton
    {
        [SerializeField, Tooltip("Key sent to the keypad: a digit, 'C' to clear or 'E' to submit.")]
        string m_Key = "1";

        [SerializeField, Tooltip("Keypad this button belongs to. Defaults to the one in a parent object.")]
        KeypadLock m_Keypad;

        XRSimpleInteractable m_Interactable;
        Collider m_PokeCollider;
        Vector3 m_LocalNormal = Vector3.back;
        float m_LastPress = -1f;

        const float k_RepeatDelay = 0.35f;

        public Vector3 pressPoint => m_PokeCollider != null ? m_PokeCollider.bounds.center : transform.position;

        public Vector3 pressNormal => (m_PokeCollider != null ? m_PokeCollider.transform : transform).TransformDirection(m_LocalNormal).normalized;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            ReadPokeFace();
            if (m_Keypad == null)
                m_Keypad = GetComponentInParent<KeypadLock>();
        }

        void OnEnable()
        {
            m_Interactable.selectEntered.AddListener(OnPressed);
        }

        void OnDisable()
        {
            m_Interactable.selectEntered.RemoveListener(OnPressed);
        }

        void OnPressed(SelectEnterEventArgs args) => Press();

        public void Press()
        {
            if (Time.time - m_LastPress < k_RepeatDelay)
                return;
            m_LastPress = Time.time;
            if (m_Keypad != null && !string.IsNullOrEmpty(m_Key))
                m_Keypad.PressKey(m_Key[0]);
        }

        /// <summary>
        /// Reads which way the button is pushed from its poke filter, so the face normal points back out of it.
        /// </summary>
        void ReadPokeFace()
        {
            var filter = GetComponentInChildren<XRPokeFilter>(true);
            if (filter == null)
                return;
            m_PokeCollider = filter.pokeCollider;
            var data = filter.pokeConfiguration.Value;
            if (data == null)
                return;
            switch (data.pokeDirection)
            {
                case PokeAxis.X: m_LocalNormal = Vector3.left; break;
                case PokeAxis.NegativeX: m_LocalNormal = Vector3.right; break;
                case PokeAxis.Y: m_LocalNormal = Vector3.down; break;
                case PokeAxis.NegativeY: m_LocalNormal = Vector3.up; break;
                case PokeAxis.Z: m_LocalNormal = Vector3.back; break;
                case PokeAxis.NegativeZ: m_LocalNormal = Vector3.forward; break;
            }
        }
    }
}
