using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// A general poke button: pressing it with a finger raises <see cref="onPressed"/>.
    /// Built like the keypad keys (poke filter, push animation, hover colour and click).
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class PushButton : MonoBehaviour, IPokeButton
    {
        [SerializeField]
        UnityEvent m_OnPressed = new UnityEvent();

        XRSimpleInteractable m_Interactable;
        Collider m_PokeCollider;
        Vector3 m_LocalNormal = Vector3.back;
        float m_LastPress = -1f;

        const float k_RepeatDelay = 0.35f;

        public UnityEvent onPressed => m_OnPressed;

        public Vector3 pressPoint => m_PokeCollider != null ? m_PokeCollider.bounds.center : transform.position;

        public Vector3 pressNormal => (m_PokeCollider != null ? m_PokeCollider.transform : transform).TransformDirection(m_LocalNormal).normalized;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            var filter = GetComponentInChildren<XRPokeFilter>(true);
            if (filter != null)
            {
                m_PokeCollider = filter.pokeCollider;
                var data = filter.pokeConfiguration.Value;
                if (data != null)
                {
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

        void OnEnable() => m_Interactable.selectEntered.AddListener(OnSelected);

        void OnDisable() => m_Interactable.selectEntered.RemoveListener(OnSelected);

        void OnSelected(SelectEnterEventArgs args) => Press();

        public void Press()
        {
            if (Time.time - m_LastPress < k_RepeatDelay)
                return;
            m_LastPress = Time.time;
            m_OnPressed.Invoke();
        }
    }
}
