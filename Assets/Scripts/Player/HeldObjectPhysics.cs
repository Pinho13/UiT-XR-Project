using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Stops held objects from holding the player up.
    /// </summary>
    /// <remarks>
    /// The gravity provider decides the player is grounded with a sphere cast from the head down to the feet,
    /// so an object held in front of the body counted as ground and the player could walk off edges and float.
    /// While an object is held, this moves its colliders to a layer the ground check ignores, and makes the
    /// player's body ignore them, then restores everything when it is let go.
    /// </remarks>
    public class HeldObjectPhysics : MonoBehaviour
    {
        [SerializeField, Tooltip("Layer held objects are moved to. Must be excluded from the gravity provider's sphere cast layer mask.")]
        string m_HeldLayerName = "Held";

        [SerializeField, Tooltip("The player's body. Defaults to the CharacterController on this object or its children.")]
        CharacterController m_CharacterController;

        readonly List<XRBaseInteractor> m_Interactors = new List<XRBaseInteractor>();
        readonly Dictionary<Collider, int> m_OriginalLayers = new Dictionary<Collider, int>();
        readonly Dictionary<IXRSelectInteractable, int> m_HoldCounts = new Dictionary<IXRSelectInteractable, int>();
        int m_HeldLayer = -1;
        int m_PropsLayer = -1;

        void Awake()
        {
            m_HeldLayer = LayerMask.NameToLayer(m_HeldLayerName);
            m_PropsLayer = LayerMask.NameToLayer("Props");
            if (m_HeldLayer < 0)
                Debug.LogWarning($"{nameof(HeldObjectPhysics)}: layer '{m_HeldLayerName}' does not exist.", this);

            if (m_CharacterController == null)
                m_CharacterController = GetComponentInChildren<CharacterController>();

            GetComponentsInChildren(true, m_Interactors);
        }

        void OnEnable()
        {
            foreach (var interactor in m_Interactors)
            {
                interactor.selectEntered.AddListener(OnSelectEntered);
                interactor.selectExited.AddListener(OnSelectExited);
            }
        }

        void OnDisable()
        {
            foreach (var interactor in m_Interactors)
            {
                interactor.selectEntered.RemoveListener(OnSelectEntered);
                interactor.selectExited.RemoveListener(OnSelectExited);
            }
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            // Only physical objects you carry; buttons and doors stay as they are.
            if (!(args.interactableObject is XRGrabInteractable grab))
                return;

            var key = args.interactableObject;
            m_HoldCounts.TryGetValue(key, out var count);
            m_HoldCounts[key] = count + 1;
            if (count > 0)
                return; // Already held by the other hand.

            foreach (var col in grab.colliders)
            {
                if (col == null)
                    continue;

                if (m_HeldLayer >= 0 && !col.isTrigger)
                {
                    m_OriginalLayers[col] = col.gameObject.layer;
                    col.gameObject.layer = m_HeldLayer;
                }

                if (m_CharacterController != null)
                    Physics.IgnoreCollision(m_CharacterController, col, true);
            }
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (!(args.interactableObject is XRGrabInteractable grab))
                return;

            var key = args.interactableObject;
            if (!m_HoldCounts.TryGetValue(key, out var count))
                return;

            if (count > 1)
            {
                m_HoldCounts[key] = count - 1;
                return; // Still held by the other hand.
            }

            m_HoldCounts.Remove(key);

            foreach (var col in grab.colliders)
            {
                if (col == null)
                    continue;

                if (m_OriginalLayers.TryGetValue(col, out var layer))
                {
                    col.gameObject.layer = layer;
                    m_OriginalLayers.Remove(col);
                }

                // Props stay walk-through after being carried (see PlayerBodyPusher).
                if (m_CharacterController != null && col.gameObject.layer != m_PropsLayer)
                    Physics.IgnoreCollision(m_CharacterController, col, false);
            }
        }
    }
}
