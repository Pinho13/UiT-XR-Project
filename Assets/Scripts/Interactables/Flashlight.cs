using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// Grabbable flashlight. Pressing the trigger (activate) while holding it toggles the spot light on/off
    /// and plays a spatial click sound.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Flashlight : MonoBehaviour
    {
        [SerializeField, Tooltip("Spot light that shines forward from the flashlight head.")]
        Light m_SpotLight;

        [SerializeField, Tooltip("Spatial audio source used for the click sound.")]
        AudioSource m_AudioSource;

        [SerializeField, Tooltip("Sound played when the flashlight is switched on or off.")]
        AudioClip m_ClickClip;

        [SerializeField, Tooltip("Optional lens renderer that swaps material to look lit/unlit.")]
        Renderer m_LensRenderer;

        [SerializeField]
        Material m_LensOnMaterial;

        [SerializeField]
        Material m_LensOffMaterial;

        [SerializeField, Tooltip("Optional dust motes that float in the beam while the light is on.")]
        ParticleSystem m_BeamDust;

        [SerializeField, Tooltip("Whether the flashlight starts switched on.")]
        bool m_StartOn;

        XRGrabInteractable m_GrabInteractable;
        bool m_IsOn;

        public bool isOn => m_IsOn;

        /// <summary>The beam's spot light.</summary>
        public Light spotLight => m_SpotLight;

        void Awake()
        {
            m_GrabInteractable = GetComponent<XRGrabInteractable>();
            SetLight(m_StartOn);
        }

        void OnEnable()
        {
            m_GrabInteractable.activated.AddListener(OnActivated);
        }

        void OnDisable()
        {
            m_GrabInteractable.activated.RemoveListener(OnActivated);
        }

        void OnActivated(ActivateEventArgs args)
        {
            Toggle();
        }

        /// <summary>
        /// Switches the flashlight on if it is off, otherwise switches it off.
        /// </summary>
        public void Toggle()
        {
            if (m_IsOn)
            {
                SetLight(false);
                PlayClick();
            }
            else
            {
                SetLight(true);
                PlayClick();
            }
        }

        void SetLight(bool on)
        {
            m_IsOn = on;

            if (m_SpotLight != null)
                m_SpotLight.enabled = on;

            if (m_BeamDust != null)
            {
                if (on)
                    m_BeamDust.Play(true);
                else
                    m_BeamDust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            if (m_LensRenderer != null)
            {
                var material = on ? m_LensOnMaterial : m_LensOffMaterial;
                if (material != null)
                    m_LensRenderer.sharedMaterial = material;
            }
        }

        void PlayClick()
        {
            if (m_AudioSource != null && m_ClickClip != null)
                m_AudioSource.PlayOneShot(m_ClickClip);
        }
    }
}
