using UiTEscapeRoom.Interactables;
using UnityEngine;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// Keeps the exit blocked until the barricade in front of it is smashed: every plank snapped and the
    /// brick wall broken through.
    /// </summary>
    public class ExitGate : MonoBehaviour
    {
        [SerializeField, Tooltip("Planks nailed across the barricade; all must be snapped.")]
        BreakablePlank[] m_Planks;

        [SerializeField, Tooltip("Brick wall that must be broken through.")]
        BrickWall m_Wall;

        [SerializeField, Tooltip("Older single-hit boards, if any; all must be broken.")]
        Breakable[] m_Boards;

        [SerializeField, Tooltip("Invisible collider that stops the player leaving while the exit is blocked.")]
        Collider m_Blocker;

        bool m_Open;

        public bool isOpen => m_Open;

        void Update()
        {
            if (m_Open)
                return;

            if (m_Planks != null)
            {
                foreach (var plank in m_Planks)
                    if (plank != null && !plank.isBroken)
                        return;
            }

            if (m_Boards != null)
            {
                foreach (var board in m_Boards)
                    if (board != null && !board.isBroken)
                        return;
            }

            if (m_Wall != null && !m_Wall.isOpen)
                return;

            m_Open = true;
            if (m_Blocker != null)
                m_Blocker.enabled = false;

            GameManager.TryAddScore(100, "The way out is clear!");
        }
    }
}
