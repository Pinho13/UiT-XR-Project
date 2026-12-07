using UiTEscapeRoom.Interactables;
using UnityEngine;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// Keeps the exit blocked until every board in front of it has been smashed.
    /// </summary>
    public class ExitGate : MonoBehaviour
    {
        [SerializeField, Tooltip("Boards that must all be broken to open the exit.")]
        Breakable[] m_Boards;

        [SerializeField, Tooltip("Invisible collider that stops the player leaving while the exit is boarded up.")]
        Collider m_Blocker;

        bool m_Open;

        public bool isOpen => m_Open;

        void Update()
        {
            if (m_Open)
                return;

            foreach (var board in m_Boards)
            {
                if (board != null && !board.isBroken)
                    return;
            }

            m_Open = true;
            if (m_Blocker != null)
                m_Blocker.enabled = false;

            GameManager.TryAddScore(100, "The way out is clear!");
        }
    }
}
