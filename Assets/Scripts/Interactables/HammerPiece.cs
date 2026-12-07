using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// A grabbable part of the hammer. Placing every piece in the <see cref="HammerAssemblyZone"/> builds the hammer.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    [RequireComponent(typeof(Rigidbody))]
    public class HammerPiece : MonoBehaviour
    {
        [SerializeField, Tooltip("Name shown on the zone label, e.g. \"Head\".")]
        string m_PieceName = "Piece";

        XRGrabInteractable m_GrabInteractable;
        Rigidbody m_Rigidbody;

        public string pieceName => m_PieceName;

        /// <summary>True while a hand or controller is holding the piece.</summary>
        public bool isHeld => m_GrabInteractable != null && m_GrabInteractable.isSelected;

        /// <summary>True once the piece has been locked into the assembly zone.</summary>
        public bool isPlaced { get; private set; }

        void Awake()
        {
            m_GrabInteractable = GetComponent<XRGrabInteractable>();
            m_Rigidbody = GetComponent<Rigidbody>();
        }

        /// <summary>
        /// Snaps the piece onto a slot and stops it from being grabbed again.
        /// </summary>
        public void LockInto(Transform slot)
        {
            isPlaced = true;
            m_GrabInteractable.enabled = false;
            m_Rigidbody.isKinematic = true;
            transform.SetPositionAndRotation(slot.position, slot.rotation);
        }
    }
}
