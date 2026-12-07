using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// One poke button on a <see cref="KeypadLock"/>.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class KeypadButton : MonoBehaviour
    {
        [SerializeField, Tooltip("Key sent to the keypad: a digit, 'C' to clear or 'E' to submit.")]
        string m_Key = "1";

        [SerializeField, Tooltip("Keypad this button belongs to. Defaults to the one in a parent object.")]
        KeypadLock m_Keypad;

        XRSimpleInteractable m_Interactable;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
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

        void OnPressed(SelectEnterEventArgs args)
        {
            if (m_Keypad != null && !string.IsNullOrEmpty(m_Key))
                m_Keypad.PressKey(m_Key[0]);
        }
    }
}
