using UnityEngine;

namespace UiTEscapeRoom.Intro
{
    /// <summary>
    /// Switches a group of lights (and their glowing fittings) on and off.
    /// </summary>
    public class LightSwitch : MonoBehaviour
    {
        [SerializeField]
        Light[] m_Lights;

        [SerializeField, Tooltip("Lamp fittings that glow while the lights are on.")]
        Renderer[] m_Glows;

        [SerializeField]
        AudioSource m_AudioSource;

        [SerializeField]
        AudioClip m_ClickClip;

        static MaterialPropertyBlock s_Block;
        bool m_On = true;
        Color[] m_GlowColors;

        public bool isOn => m_On;

        /// <summary>How many times it has been switched.</summary>
        public int presses { get; private set; }

        void Awake()
        {
            m_GlowColors = new Color[m_Glows != null ? m_Glows.Length : 0];
            for (var i = 0; i < m_GlowColors.Length; i++)
            {
                var mat = m_Glows[i] != null ? m_Glows[i].sharedMaterial : null;
                m_GlowColors[i] = mat != null && mat.HasProperty("_EmissionColor") ? mat.GetColor("_EmissionColor") : Color.white;
            }
        }

        public void Toggle()
        {
            presses++;
            Set(!m_On);
            if (m_AudioSource != null && m_ClickClip != null)
                m_AudioSource.PlayOneShot(m_ClickClip);
        }

        public void Set(bool on)
        {
            m_On = on;
            if (m_Lights != null)
                foreach (var light in m_Lights)
                    if (light != null)
                        light.enabled = on;

            if (m_Glows == null)
                return;
            s_Block ??= new MaterialPropertyBlock();
            for (var i = 0; i < m_Glows.Length; i++)
            {
                if (m_Glows[i] == null)
                    continue;
                m_Glows[i].GetPropertyBlock(s_Block);
                s_Block.SetColor("_EmissionColor", on ? m_GlowColors[i] : Color.black);
                m_Glows[i].SetPropertyBlock(s_Block);
            }
        }
    }
}
