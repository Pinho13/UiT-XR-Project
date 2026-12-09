using System.Collections;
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

        [SerializeField, Tooltip("Seconds the picture takes to open up when switched on.")]
        float m_PowerOnTime = 0.55f;

        [SerializeField, Tooltip("Seconds the picture takes to collapse when switched off.")]
        float m_PowerOffTime = 0.2f;

        static readonly int k_Power = Shader.PropertyToID("_Power");

        bool m_IsOn;
        MaterialPropertyBlock m_Block;
        Coroutine m_Transition;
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

            if (m_Transition != null)
                StopCoroutine(m_Transition);
            m_Transition = null;

            // Animate when the game is running; set the final state straight away otherwise.
            if (isActiveAndEnabled && Application.isPlaying && m_ScreenRenderer != null && m_HasStarted)
            {
                m_Transition = StartCoroutine(on ? PowerOn() : PowerOff());
                return;
            }

            ApplyMaterial(on);
            SetScreenPower(1f);
            ShowContent(on);
        }

        bool m_HasStarted;

        void Start() => m_HasStarted = true;

        IEnumerator PowerOn()
        {
            ApplyMaterial(true);
            ShowContent(false);
            if (m_ScreenGlow != null)
                m_ScreenGlow.enabled = true;

            for (var t = 0f; t < m_PowerOnTime; t += Time.deltaTime)
            {
                var p = t / m_PowerOnTime;
                SetScreenPower(p);
                if (m_ScreenGlow != null)
                    m_ScreenGlow.intensity = m_GlowIntensity * p;
                // The text appears once the picture has opened up.
                if (p > 0.7f && m_ScreenText != null && !m_ScreenText.gameObject.activeSelf)
                    m_ScreenText.gameObject.SetActive(true);
                yield return null;
            }

            SetScreenPower(1f);
            ShowContent(true);
            m_Transition = null;
        }

        IEnumerator PowerOff()
        {
            if (m_ScreenText != null)
                m_ScreenText.gameObject.SetActive(false);

            // Run the switch-on backwards from the open picture: it collapses to a line and goes dark.
            for (var t = 0f; t < m_PowerOffTime; t += Time.deltaTime)
            {
                var p = 1f - t / m_PowerOffTime;
                SetScreenPower(Mathf.Lerp(0.15f, 1f, p));
                if (m_ScreenGlow != null)
                    m_ScreenGlow.intensity = m_GlowIntensity * p;
                yield return null;
            }

            ApplyMaterial(false);
            SetScreenPower(1f);
            ShowContent(false);
            m_Transition = null;
        }

        float m_GlowIntensity = -1f;

        void ApplyMaterial(bool on)
        {
            if (m_ScreenRenderer == null)
                return;
            var material = on ? m_ScreenOnMaterial : m_ScreenOffMaterial;
            if (material != null)
                m_ScreenRenderer.sharedMaterial = material;
        }

        // Overrides the screen's switch-on progress without touching the shared material.
        void SetScreenPower(float power)
        {
            if (m_ScreenRenderer == null)
                return;
            if (power >= 1f)
            {
                m_ScreenRenderer.SetPropertyBlock(null);
                return;
            }
            m_Block ??= new MaterialPropertyBlock();
            m_ScreenRenderer.GetPropertyBlock(m_Block);
            m_Block.SetFloat(k_Power, power);
            m_ScreenRenderer.SetPropertyBlock(m_Block);
        }

        void ShowContent(bool on)
        {
            if (m_ScreenText != null)
                m_ScreenText.gameObject.SetActive(on);

            if (m_ScreenGlow != null)
            {
                if (m_GlowIntensity < 0f)
                    m_GlowIntensity = m_ScreenGlow.intensity;
                m_ScreenGlow.intensity = m_GlowIntensity;
                m_ScreenGlow.enabled = on;
            }
        }

        void PlaySound(AudioClip clip)
        {
            if (m_AudioSource != null && clip != null)
                m_AudioSource.PlayOneShot(clip);
        }
    }
}
