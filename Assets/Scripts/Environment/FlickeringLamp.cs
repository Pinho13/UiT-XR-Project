using UnityEngine;

namespace UiTEscapeRoom.Environment
{
    /// <summary>
    /// A failing lamp: steady most of the time, then a burst of stuttering, sometimes dropping out for a moment
    /// before it catches again. The light, the glowing shade and the buzz all follow the same level.
    /// </summary>
    public class FlickeringLamp : MonoBehaviour
    {
        [SerializeField, Tooltip("Realtime light of the lamp.")]
        Light m_Light;

        [SerializeField, Tooltip("Glowing parts of the lamp; their emission follows the light.")]
        Renderer[] m_Emissive;

        [SerializeField, Tooltip("Optional looping buzz; louder while the lamp is lit.")]
        AudioSource m_Buzz;

        [SerializeField, Tooltip("Seconds of steady light between bursts (min, max).")]
        Vector2 m_SteadyTime = new Vector2(3f, 10f);

        [SerializeField, Tooltip("Seconds a burst of flickering lasts (min, max).")]
        Vector2 m_BurstTime = new Vector2(0.3f, 1.4f);

        [SerializeField, Range(0f, 1f), Tooltip("Chance that a burst ends with the lamp briefly going dark.")]
        float m_DropoutChance = 0.35f;

        [SerializeField, Tooltip("Seconds the lamp stays dark after a dropout (min, max).")]
        Vector2 m_DropoutTime = new Vector2(0.3f, 1.2f);

        static readonly int k_EmissionColor = Shader.PropertyToID("_EmissionColor");

        enum State { Steady, Burst, Dark }

        State m_State;
        float m_StateEnds;
        float m_NextChange;
        float m_Level = 1f;
        float m_BaseIntensity;
        float m_BaseVolume;
        Color[] m_BaseEmission;
        MaterialPropertyBlock m_Block;

        void Awake()
        {
            if (m_Light != null)
                m_BaseIntensity = m_Light.intensity;
            if (m_Buzz != null)
                m_BaseVolume = m_Buzz.volume;

            m_Block = new MaterialPropertyBlock();
            m_BaseEmission = new Color[m_Emissive != null ? m_Emissive.Length : 0];
            for (var i = 0; i < m_BaseEmission.Length; i++)
            {
                var material = m_Emissive[i] != null ? m_Emissive[i].sharedMaterial : null;
                m_BaseEmission[i] = material != null && material.HasProperty(k_EmissionColor) ? material.GetColor(k_EmissionColor) : Color.black;
            }
        }

        void OnEnable() => Enter(State.Steady);

        void Update()
        {
            if (Time.time >= m_StateEnds)
            {
                if (m_State == State.Steady)
                    Enter(State.Burst);
                else if (m_State == State.Burst && Random.value < m_DropoutChance)
                    Enter(State.Dark);
                else
                    Enter(State.Steady);
            }

            switch (m_State)
            {
                case State.Steady:
                    // A faint shimmer so it never looks perfectly still.
                    m_Level = 0.94f + 0.06f * Mathf.PerlinNoise(Time.time * 6f, 0.3f);
                    break;
                case State.Burst:
                    if (Time.time >= m_NextChange)
                    {
                        var r = Random.value;
                        m_Level = r < 0.3f ? 0f : r < 0.5f ? 0.15f : r < 0.75f ? 0.6f : 1f;
                        m_NextChange = Time.time + Random.Range(0.025f, 0.11f);
                    }
                    break;
                case State.Dark:
                    m_Level = 0f;
                    break;
            }

            Apply(m_Level);
        }

        void Enter(State state)
        {
            m_State = state;
            var range = state == State.Steady ? m_SteadyTime : state == State.Burst ? m_BurstTime : m_DropoutTime;
            m_StateEnds = Time.time + Random.Range(range.x, range.y);
            m_NextChange = Time.time;
        }

        void Apply(float level)
        {
            if (m_Light != null)
            {
                m_Light.intensity = m_BaseIntensity * level;
                m_Light.enabled = level > 0.01f;
            }

            for (var i = 0; i < m_BaseEmission.Length; i++)
            {
                if (m_Emissive[i] == null)
                    continue;
                m_Emissive[i].GetPropertyBlock(m_Block);
                m_Block.SetColor(k_EmissionColor, m_BaseEmission[i] * Mathf.Max(level, 0.04f));
                m_Emissive[i].SetPropertyBlock(m_Block);
            }

            if (m_Buzz != null)
                m_Buzz.volume = m_BaseVolume * (level > 0.01f ? 0.5f + 0.5f * level : 0f);
        }
    }
}
