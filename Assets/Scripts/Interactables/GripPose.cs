using UnityEngine;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// Describes how a hand holds this object: where the fist goes and how far each finger closes.
    /// </summary>
    /// <remarks>
    /// The grip point is the centre of the handle where the fist closes around it.
    /// - Its forward (Z) runs along the handle and comes out of the fist on the thumb side.
    /// - Its up (Y) points the way the knuckles face, e.g. the striking face of a hammer.
    /// The same grip works for both hands. <see cref="Player.HandPoseDriver"/> moves the hand model onto it,
    /// and the object's grab attach transform should be the grip point so the handle lands in the palm.
    /// </remarks>
    public class GripPose : MonoBehaviour
    {
        [SerializeField, Tooltip("Centre of the handle. Z along the handle toward the thumb, Y toward the knuckles. Defaults to this transform.")]
        Transform m_GripPoint;

        [Header("Finger curl (0 open, 1 fully closed)")]
        [SerializeField, Range(0f, 1f)]
        float m_Thumb = 0.55f;

        [SerializeField, Range(0f, 1f)]
        float m_Index = 0.7f;

        [SerializeField, Range(0f, 1f), Tooltip("Middle, ring and pinky.")]
        float m_Others = 0.72f;

        [SerializeField, Tooltip("The index finger follows the trigger, e.g. to press a switch.")]
        bool m_IndexOnTrigger;

        [SerializeField, Range(0f, 1f), Tooltip("Index curl with the trigger fully pressed.")]
        float m_IndexPressed = 0.9f;

        public Transform gripPoint => m_GripPoint != null ? m_GripPoint : transform;
        public float thumb => m_Thumb;
        public float others => m_Others;

        /// <summary>Index curl for the given trigger value.</summary>
        public float Index(float trigger) => m_IndexOnTrigger ? Mathf.Lerp(m_Index, m_IndexPressed, trigger) : m_Index;

        void OnDrawGizmosSelected()
        {
            var t = gripPoint;
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(t.position, t.position + t.forward * 0.08f);
            Gizmos.color = Color.green;
            Gizmos.DrawLine(t.position, t.position + t.up * 0.05f);
            Gizmos.color = new Color(1f, 0.7f, 0.28f);
            Gizmos.DrawWireSphere(t.position, 0.02f);
        }
    }
}
