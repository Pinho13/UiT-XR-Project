using System.Collections;
using UiTEscapeRoom.Effects;
using UiTEscapeRoom.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UiTEscapeRoom.Ending
{
    /// <summary>
    /// What happens once the player is outside: the northern lights brighten, music plays, a door slams
    /// behind them and Hans is seen in the doorway for a moment. Then the view fades to white and the player
    /// wakes up in the start room.
    /// </summary>
    public class EndingSequence : MonoBehaviour
    {
        [SerializeField, Tooltip("Northern lights ribbons (UiT/Aurora).")]
        Renderer[] m_Aurora;

        [SerializeField]
        float m_AuroraBefore = 0.35f;

        [SerializeField]
        float m_AuroraAfter = 1.3f;

        [SerializeField, Tooltip("Outdoor wind, louder once the player is out.")]
        AudioSource m_Wind;

        [SerializeField]
        AudioSource m_Music;

        [SerializeField, Tooltip("At the doorway: plays the slam.")]
        AudioSource m_DoorSource;

        [SerializeField]
        AudioClip m_SlamClip;

        [SerializeField, Tooltip("Hans, seen in the doorway for a moment.")]
        GameObject m_Hans;

        [SerializeField]
        Light m_HansLight;

        [SerializeField]
        float m_SlamAt = 3f;

        [SerializeField]
        float m_HansFor = 1.4f;

        [SerializeField, Tooltip("Seconds outside before fading out.")]
        float m_FadeAt = 14f;

        [SerializeField]
        float m_FadeDuration = 2.5f;

        [SerializeField]
        string m_NextScene = "StartRoom";

        MaterialPropertyBlock m_Block;
        bool m_Started;

        void Awake()
        {
            m_Block = new MaterialPropertyBlock();
            SetAurora(m_AuroraBefore);
            if (m_Hans != null)
                m_Hans.SetActive(false);
            if (m_HansLight != null)
                m_HansLight.enabled = false;
        }

        public void Begin()
        {
            if (m_Started)
                return;
            m_Started = true;
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            if (m_Music != null)
                m_Music.Play();
            var windFrom = m_Wind != null ? m_Wind.volume : 0f;
            for (var t = 0f; t < m_SlamAt; t += Time.deltaTime)
            {
                var k = t / m_SlamAt;
                SetAurora(Mathf.Lerp(m_AuroraBefore, m_AuroraAfter, k));
                if (m_Wind != null)
                    m_Wind.volume = Mathf.Lerp(windFrom, 0.6f, k);
                yield return null;
            }
            SetAurora(m_AuroraAfter);

            // Behind them, the way they came: a slam, and Hans in the doorway.
            if (m_DoorSource != null && m_SlamClip != null)
                m_DoorSource.PlayOneShot(m_SlamClip);
            CameraShake.Add(0.25f);
            Player.PlayerBreathing.AddExertion(0.7f);
            if (m_Hans != null)
                m_Hans.SetActive(true);
            for (var t = 0f; t < m_HansFor; t += 0.07f)
            {
                if (m_HansLight != null)
                    m_HansLight.enabled = Random.value < 0.75f;
                yield return new WaitForSeconds(0.07f);
            }
            if (m_Hans != null)
                m_Hans.SetActive(false);
            if (m_HansLight != null)
                m_HansLight.enabled = false;

            yield return new WaitForSeconds(Mathf.Max(0f, m_FadeAt - m_SlamAt - m_HansFor));
            if (ScreenFade.instance != null)
                yield return ScreenFade.instance.FadeTo(Color.white, m_FadeDuration);
            yield return new WaitForSeconds(0.3f);
            SceneManager.LoadScene(m_NextScene);
        }

        void SetAurora(float intensity)
        {
            if (m_Aurora == null)
                return;
            foreach (var r in m_Aurora)
            {
                if (r == null)
                    continue;
                r.GetPropertyBlock(m_Block);
                m_Block.SetFloat("_Intensity", intensity);
                r.SetPropertyBlock(m_Block);
            }
        }
    }
}
