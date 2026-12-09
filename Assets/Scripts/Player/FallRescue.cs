using UnityEngine;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Safety net: if the player ever drops through the floor, puts them back where they last stood.
    /// </summary>
    /// <remarks>
    /// Remembers the body's position while a short ray finds solid ground under it. If the body then ends up
    /// well below that spot, it is moved back and its view blinks so the jump isn't jarring.
    /// </remarks>
    public class FallRescue : MonoBehaviour
    {
        [SerializeField, Tooltip("The player's body.")]
        CharacterController m_Body;

        [SerializeField, Tooltip("Optional: blinks the view when the player is put back.")]
        HeadWallFade m_Fade;

        [SerializeField, Tooltip("How far below the last safe spot counts as fallen, in metres.")]
        float m_FallDistance = 2.5f;

        [SerializeField, Tooltip("Layers that count as ground.")]
        LayerMask m_GroundLayers = 1;

        Vector3 m_SafePosition;
        bool m_HasSafePosition;

        void LateUpdate()
        {
            if (m_Body == null)
                return;

            var origin = m_Body.transform;
            var feet = origin.TransformPoint(m_Body.center) - origin.up * (m_Body.height * 0.5f);
            if (Physics.Raycast(feet + origin.up * 0.3f, -origin.up, 0.5f, m_GroundLayers, QueryTriggerInteraction.Ignore))
            {
                m_SafePosition = origin.position;
                m_HasSafePosition = true;
                return;
            }

            if (m_HasSafePosition && origin.position.y < m_SafePosition.y - m_FallDistance)
            {
                m_Body.enabled = false;
                origin.position = m_SafePosition;
                m_Body.enabled = true;
                if (m_Fade != null)
                    m_Fade.Blink(0.4f);
                Debug.LogWarning($"{nameof(FallRescue)}: the player fell through the floor and was put back.", this);
            }
        }
    }
}
