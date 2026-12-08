using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// Number keypad. The player pokes in a code and presses OK: the right code unlocks it,
    /// a wrong code shows an error and clears.
    /// </summary>
    public class KeypadLock : MonoBehaviour
    {
        [SerializeField, Tooltip("Code that unlocks the keypad.")]
        string m_Code = "3816";

        [SerializeField, Tooltip("Display showing the digits typed so far.")]
        TMP_Text m_Display;

        [SerializeField]
        Color m_NormalColor = new Color(1f, 0.702f, 0.278f);

        [SerializeField]
        Color m_ErrorColor = new Color(0.827f, 0.227f, 0.173f);

        [SerializeField, Tooltip("Spatial audio source on the keypad.")]
        AudioSource m_AudioSource;

        [SerializeField]
        AudioClip m_KeyClip;

        [SerializeField]
        AudioClip m_SuccessClip;

        [SerializeField]
        AudioClip m_ErrorClip;

        [SerializeField, Tooltip("Called once when the right code is entered.")]
        UnityEvent m_OnUnlocked = new UnityEvent();

        string m_Entered = "";
        bool m_Unlocked;
        bool m_ShowingError;

        public bool isUnlocked => m_Unlocked;
        public UnityEvent onUnlocked => m_OnUnlocked;

        void Awake()
        {
            UpdateDisplay();
        }

        /// <summary>
        /// Handles a key: a digit, 'C' (clear) or 'E' (enter/OK).
        /// </summary>
        public void PressKey(char key)
        {
            if (m_Unlocked || m_ShowingError)
                return;

            Play(m_KeyClip);

            if (key == 'C')
            {
                m_Entered = "";
            }
            else if (key == 'E')
            {
                Submit();
                return;
            }
            else if (char.IsDigit(key) && m_Entered.Length < m_Code.Length)
            {
                m_Entered += key;
            }

            UpdateDisplay();
        }

        void Submit()
        {
            if (m_Entered == m_Code)
            {
                m_Unlocked = true;
                if (m_Display != null)
                {
                    m_Display.color = m_NormalColor;
                    m_Display.text = "OPEN";
                }

                Play(m_SuccessClip);
                GameManager.TryAddScore(100, "Door unlocked");
                m_OnUnlocked.Invoke();
            }
            else
            {
                StartCoroutine(ErrorRoutine());
            }
        }

        IEnumerator ErrorRoutine()
        {
            m_ShowingError = true;
            Play(m_ErrorClip);

            if (m_Display != null)
            {
                m_Display.color = m_ErrorColor;
                m_Display.text = "ERROR";
            }

            yield return new WaitForSeconds(1.2f);

            m_Entered = "";
            m_ShowingError = false;
            UpdateDisplay();
        }

        void UpdateDisplay()
        {
            if (m_Display == null)
                return;

            m_Display.color = m_NormalColor;
            m_Display.text = m_Entered.PadRight(m_Code.Length, '_');
        }

        void Play(AudioClip clip)
        {
            if (m_AudioSource != null && clip != null)
                m_AudioSource.PlayOneShot(clip);
        }
    }
}
