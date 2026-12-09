using UnityEngine;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// The player's own breathing: barely there when calm, faster and louder after swinging the hammer or a
    /// scare, then settling again. Put on the XR Origin.
    /// </summary>
    public class PlayerBreathing : MonoBehaviour
    {
        [SerializeField]
        AudioClip[] m_In;

        [SerializeField]
        AudioClip[] m_Out;

        [SerializeField, Tooltip("Volume when calm and when out of breath.")]
        Vector2 m_Volume = new Vector2(0.04f, 0.32f);

        [SerializeField, Tooltip("Seconds per breath when calm and when out of breath.")]
        Vector2 m_Period = new Vector2(4.8f, 1.5f);

        [SerializeField, Tooltip("How fast it calms down, per second.")]
        float m_Recovery = 0.07f;

        static PlayerBreathing s_Instance;
        AudioSource m_Source;
        float m_Exertion;
        float m_Next;
        bool m_Inhale = true;

        /// <summary>Makes the player breathe harder (0..1 is added to how out of breath they are).</summary>
        public static void AddExertion(float amount)
        {
            if (s_Instance != null)
                s_Instance.m_Exertion = Mathf.Clamp01(s_Instance.m_Exertion + amount);
        }

        void Awake()
        {
            m_Source = gameObject.AddComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
        }

        void OnEnable() => s_Instance = this;

        void OnDisable()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Instance = null;

        void Update()
        {
            m_Exertion = Mathf.Max(0f, m_Exertion - m_Recovery * Time.deltaTime);
            if (Time.time < m_Next)
                return;
            var clips = m_Inhale ? m_In : m_Out;
            var period = Mathf.Lerp(m_Period.x, m_Period.y, m_Exertion);
            m_Next = Time.time + period * (m_Inhale ? 0.42f : 0.58f) * Random.Range(0.9f, 1.1f);
            if (clips != null && clips.Length > 0)
            {
                m_Source.pitch = Mathf.Lerp(0.95f, 1.12f, m_Exertion) * Random.Range(0.97f, 1.03f);
                m_Source.PlayOneShot(clips[Random.Range(0, clips.Length)], Mathf.Lerp(m_Volume.x, m_Volume.y, m_Exertion));
            }
            m_Inhale = !m_Inhale;
        }
    }
}
