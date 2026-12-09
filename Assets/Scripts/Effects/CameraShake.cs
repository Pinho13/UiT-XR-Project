using UnityEngine;

namespace UiTEscapeRoom.Effects
{
    /// <summary>
    /// A small, comfort-friendly camera shake for impacts. Put on the rig's Camera Offset.
    /// </summary>
    /// <remarks>
    /// Only moves the view a few millimetres and never rotates it, so heavy hits feel heavy without making
    /// anyone sick. Shakes add up as "trauma" that fades out; the offset is noise scaled by trauma squared,
    /// so small taps stay subtle and big impacts stand out.
    /// </remarks>
    public class CameraShake : MonoBehaviour
    {
        [SerializeField, Tooltip("Turn off for players who are sensitive to motion.")]
        bool m_Shake = true;

        [SerializeField, Tooltip("Largest offset, in metres, at full trauma.")]
        float m_MaxOffset = 0.03f;

        [SerializeField, Tooltip("How quickly trauma fades, per second.")]
        float m_Decay = 2.2f;

        [SerializeField, Tooltip("How fast the shake moves.")]
        float m_Frequency = 26f;

        static CameraShake s_Instance;

        float m_Trauma;
        Vector3 m_Applied;
        float m_Seed;

        public static bool available => s_Instance != null;

        /// <summary>
        /// Adds a shake. <paramref name="amount"/> is trauma from 0 to 1: about 0.15 for a solid hit,
        /// 0.5 or more for something collapsing.
        /// </summary>
        public static void Add(float amount)
        {
            if (s_Instance != null && s_Instance.m_Shake && Game.GameSettings.cameraShake)
                s_Instance.m_Trauma = Mathf.Clamp01(s_Instance.m_Trauma + amount);
        }

        void OnEnable()
        {
            s_Instance = this;
            m_Seed = Random.value * 100f;
        }

        void OnDisable()
        {
            transform.localPosition -= m_Applied;
            m_Applied = Vector3.zero;
            if (s_Instance == this)
                s_Instance = null;
        }

        void LateUpdate()
        {
            // Undo last frame's offset first, so anything else moving this transform is left alone.
            transform.localPosition -= m_Applied;
            m_Applied = Vector3.zero;

            if (m_Trauma <= 0f)
                return;

            m_Trauma = Mathf.Max(0f, m_Trauma - m_Decay * Time.deltaTime);
            var t = Time.time * m_Frequency;
            var power = m_Trauma * m_Trauma * m_MaxOffset;
            m_Applied = new Vector3(
                (Mathf.PerlinNoise(m_Seed, t) - 0.5f) * 2f,
                (Mathf.PerlinNoise(m_Seed + 10f, t) - 0.5f) * 2f,
                (Mathf.PerlinNoise(m_Seed + 20f, t) - 0.5f) * 1f) * power;
            transform.localPosition += m_Applied;
        }
    }
}
