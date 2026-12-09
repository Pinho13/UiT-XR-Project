using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// Pokeable power button. Place on an object with an <see cref="XRSimpleInteractable"/> and an XR Poke Filter;
    /// each press toggles the linked <see cref="Monitor"/>.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class MonitorPowerButton : MonoBehaviour
    {
        [SerializeField, Tooltip("Monitor toggled by this button. Defaults to the Monitor in a parent object.")]
        Monitor m_Monitor;

        XRSimpleInteractable m_Interactable;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            if (m_Monitor == null)
                m_Monitor = GetComponentInParent<Monitor>();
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
            if (m_Monitor != null)
                m_Monitor.TogglePower();
            else
                Debug.LogWarning($"{nameof(MonitorPowerButton)} on {name} has no Monitor assigned.", this);
        }
    }
}
