using TMPro;
using UnityEngine;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// Computer monitor that can be switched on/off. When on, the screen uses an emissive material and shows
    /// its display text (e.g. a passcode). When off, the screen is black and the text is hidden.
    /// </summary>
    public class Monitor : MonoBehaviour
    {
        [SerializeField, Tooltip("Renderer of the screen surface.")]
        Renderer m_ScreenRenderer;

        [SerializeField, Tooltip("Emissive material used while the monitor is on.")]
        Material m_ScreenOnMaterial;

        [SerializeField, Tooltip("Black material used while the monitor is off.")]
        Material m_ScreenOffMaterial;

        [SerializeField, Tooltip("World-space text shown on the screen while the monitor is on.")]
        TMP_Text m_ScreenText;

        [SerializeField, TextArea, Tooltip("Text displayed on the screen when the monitor is on.")]
        string m_DisplayText = "4729";

        [SerializeField, Tooltip("Optional light that makes the screen glow on its surroundings while on.")]
        Light m_ScreenGlow;

        [SerializeField, Tooltip("Spatial audio source used for the power sounds.")]
        AudioSource m_AudioSource;

        [SerializeField, Tooltip("Sound played when the monitor turns on.")]
        AudioClip m_PowerOnClip;

        [SerializeField, Tooltip("Sound played when the monitor turns off.")]
        AudioClip m_PowerOffClip;

        [SerializeField, Tooltip("Whether the monitor starts switched on.")]
        bool m_StartOn;

        bool m_IsOn;
        bool m_HasBeenOn;

        public bool isOn => m_IsOn;

        public string displayText
        {
            get => m_DisplayText;
            set
            {
                m_DisplayText = value;
                if (m_ScreenText != null)
                    m_ScreenText.text = value;
            }
        }

        void Awake()
        {
            if (m_ScreenText != null)
                m_ScreenText.text = m_DisplayText;

            SetPower(m_StartOn);
        }

        /// <summary>
        /// Turns the monitor off if it is on, otherwise turns it on.
        /// </summary>
        public void TogglePower()
        {
            if (m_IsOn)
            {
                SetPower(false);
                PlaySound(m_PowerOffClip);
            }
            else
            {
                SetPower(true);
                PlaySound(m_PowerOnClip);

                if (!m_HasBeenOn)
                {
                    m_HasBeenOn = true;
                    Game.GameManager.TryAddScore(10, "Computer on");
                }
            }
        }

        void SetPower(bool on)
        {
            m_IsOn = on;

            if (m_ScreenRenderer != null)
            {
                var material = on ? m_ScreenOnMaterial : m_ScreenOffMaterial;
                if (material != null)
                    m_ScreenRenderer.sharedMaterial = material;
            }

            if (m_ScreenText != null)
                m_ScreenText.gameObject.SetActive(on);

            if (m_ScreenGlow != null)
                m_ScreenGlow.enabled = on;
        }

        void PlaySound(AudioClip clip)
        {
            if (m_AudioSource != null && clip != null)
                m_AudioSource.PlayOneShot(clip);
        }
    }
}
