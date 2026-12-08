using UiTEscapeRoom.Interactables;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Keeps the flashlight in the player's hand at all times and toggles it with the trigger.
    /// </summary>
    public class FlashlightHolder : MonoBehaviour
    {
        [SerializeField, Tooltip("Flashlight carried by this hand.")]
        Flashlight m_Flashlight;

        [SerializeField, Tooltip("Where the flashlight sits in the hand. Defaults to this transform.")]
        Transform m_HoldPoint;

        [SerializeField, Tooltip("Button that switches the flashlight, e.g. XRI Left Interaction/Activate.")]
        InputActionReference m_ToggleAction;

        void Awake()
        {
            if (m_Flashlight == null)
                m_Flashlight = GetComponentInChildren<Flashlight>(true);
            if (m_HoldPoint == null)
                m_HoldPoint = transform;
            if (m_Flashlight == null)
                return;

            // It is carried, not picked up: no grabbing, no physics and no collisions with the player.
            var grab = m_Flashlight.GetComponent<XRGrabInteractable>();
            if (grab != null)
                grab.enabled = false;

            var body = m_Flashlight.GetComponent<Rigidbody>();
            if (body != null)
            {
                // An interpolating body keeps writing its own (stale) pose; without it the body simply follows the hand.
                body.interpolation = RigidbodyInterpolation.None;
                body.isKinematic = true;
                body.detectCollisions = false;
            }

            foreach (var col in m_Flashlight.GetComponentsInChildren<Collider>(true))
                col.enabled = false;

            // The flashlight points along the hold point, with its grip centred on it.
            var flashlightTransform = m_Flashlight.transform;
            flashlightTransform.SetParent(m_HoldPoint, false);
            flashlightTransform.localRotation = Quaternion.identity;
            flashlightTransform.localPosition = Vector3.zero;
            var gripPose = m_Flashlight.GetComponent<GripPose>();
            if (gripPose != null)
            {
                flashlightTransform.localPosition = -flashlightTransform.InverseTransformPoint(gripPose.gripPoint.position);

                // Wrap this hand around it.
                var hand = GetComponentInChildren<HandPoseDriver>();
                if (hand != null)
                    hand.carriedPose = gripPose;
            }
        }

        void OnEnable()
        {
            if (m_ToggleAction == null || m_ToggleAction.action == null)
                return;

            m_ToggleAction.action.performed += OnToggle;
            if (!m_ToggleAction.action.enabled)
                m_ToggleAction.action.Enable();
        }

        void OnDisable()
        {
            if (m_ToggleAction != null && m_ToggleAction.action != null)
                m_ToggleAction.action.performed -= OnToggle;
        }

        void OnToggle(InputAction.CallbackContext context)
        {
            if (m_Flashlight != null && m_Flashlight.isActiveAndEnabled)
                m_Flashlight.Toggle();
        }
    }
}
