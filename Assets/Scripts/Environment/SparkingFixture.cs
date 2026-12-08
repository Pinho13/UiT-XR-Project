using UnityEngine;

namespace UiTEscapeRoom.Environment
{
    /// <summary>
    /// A broken light fitting that spits sparks at random intervals, with a short flash and a crackle.
    /// </summary>
    public class SparkingFixture : MonoBehaviour
    {
        [SerializeField]
        ParticleSystem m_Sparks;

        [SerializeField, Tooltip("Optional realtime light that flashes with each burst.")]
        Light m_Flash;

        [SerializeField]
        AudioSource m_AudioSource;

        [SerializeField]
        AudioClip[] m_CrackleClips;

        [SerializeField, Tooltip("Seconds between bursts (min, max).")]
        Vector2 m_Interval = new Vector2(2.5f, 7f);

        [SerializeField, Tooltip("Sparks per burst (min, max).")]
        Vector2Int m_Count = new Vector2Int(8, 22);

        [SerializeField]
        float m_FlashIntensity = 2.5f;

        [SerializeField]
        float m_FlashDuration = 0.18f;

        float m_NextBurst;
        float m_FlashTime = -1f;

        void OnEnable()
        {
            m_NextBurst = Time.time + Random.Range(0.5f, m_Interval.y);
            if (m_Flash != null)
                m_Flash.enabled = false;
        }

        void Update()
        {
            if (Time.time >= m_NextBurst)
            {
                Burst();
                m_NextBurst = Time.time + Random.Range(m_Interval.x, m_Interval.y);
            }

            if (m_Flash == null || m_FlashTime < 0f)
                return;

            var t = (Time.time - m_FlashTime) / m_FlashDuration;
            if (t >= 1f)
            {
                m_Flash.enabled = false;
                m_FlashTime = -1f;
                return;
            }

            // Flicker on the way out rather than a smooth fade.
            m_Flash.intensity = m_FlashIntensity * (1f - t) * Random.Range(0.4f, 1f);
        }

        void Burst()
        {
            if (m_Sparks != null)
                m_Sparks.Emit(Random.Range(m_Count.x, m_Count.y + 1));

            if (m_Flash != null)
            {
                m_Flash.enabled = true;
                m_FlashTime = Time.time;
            }

            if (m_AudioSource != null && m_CrackleClips != null && m_CrackleClips.Length > 0)
            {
                m_AudioSource.pitch = Random.Range(0.85f, 1.15f);
                m_AudioSource.PlayOneShot(m_CrackleClips[Random.Range(0, m_CrackleClips.Length)]);
            }
        }
    }
}
