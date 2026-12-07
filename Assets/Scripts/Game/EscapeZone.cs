using UnityEngine;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// Ends the game when the player's head enters this box (works with teleporting and walking).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class EscapeZone : MonoBehaviour
    {
        [SerializeField, Tooltip("Camera of the player. Defaults to Camera.main.")]
        Camera m_PlayerCamera;

        BoxCollider m_Box;

        void Awake()
        {
            m_Box = GetComponent<BoxCollider>();
            m_Box.isTrigger = true;
            if (m_PlayerCamera == null)
                m_PlayerCamera = Camera.main;
        }

        void Update()
        {
            if (m_PlayerCamera == null || GameManager.instance == null || GameManager.instance.escaped)
                return;

            // Check the head position directly: a teleport moves the rig without trigger events.
            var local = transform.InverseTransformPoint(m_PlayerCamera.transform.position) - m_Box.center;
            var half = m_Box.size * 0.5f;
            if (Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z)
                GameManager.instance.Escape();
        }
    }
}
