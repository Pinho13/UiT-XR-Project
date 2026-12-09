using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// Keeps the score and play time, shows short messages in front of the player,
    /// and shows the end screen when the player escapes.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [SerializeField, Tooltip("Camera of the player. Defaults to Camera.main.")]
        Camera m_PlayerCamera;

        [SerializeField, Tooltip("Text that briefly shows score messages, kept in front of the player.")]
        TMP_Text m_MessageText;

        [SerializeField, Tooltip("How long a message stays visible, in seconds.")]
        float m_MessageDuration = 2.5f;

        [SerializeField, Tooltip("End screen shown when the player escapes. Hidden until then.")]
        GameObject m_EndScreen;

        [SerializeField, Tooltip("Text on the end screen that shows the result.")]
        TMP_Text m_EndScreenText;

        [SerializeField, Tooltip("Distance of the end screen in front of the player, in meters.")]
        float m_EndScreenDistance = 2f;

        [SerializeField, Tooltip("Seconds after escaping before the scene restarts. 0 or less keeps the end screen up.")]
        float m_RestartDelay = 15f;

        [SerializeField, Tooltip("Spatial audio source for game sounds (follows the player's head).")]
        AudioSource m_AudioSource;

        [SerializeField]
        AudioClip m_ScoreClip;

        [SerializeField]
        AudioClip m_EscapeClip;

        [SerializeField, Tooltip("Played on escaping instead of the end screen: the outside, then waking up in the start room.")]
        UiTEscapeRoom.Ending.EndingSequence m_Ending;

        static GameManager s_Instance;

        int m_Score;
        float m_StartTime;
        bool m_Escaped;
        Coroutine m_MessageRoutine;

        public static GameManager instance => s_Instance;
        public int score => m_Score;
        public bool escaped => m_Escaped;
        public float elapsedTime => Time.time - m_StartTime;

        void Awake()
        {
            s_Instance = this;
            m_StartTime = Time.time;

            if (m_PlayerCamera == null)
                m_PlayerCamera = Camera.main;

            if (m_MessageText != null)
                m_MessageText.gameObject.SetActive(false);

            if (m_EndScreen != null)
                m_EndScreen.SetActive(false);
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        /// <summary>
        /// Adds points if a GameManager exists in the scene; does nothing otherwise
        /// (so interactables still work in scenes without one).
        /// </summary>
        public static void TryAddScore(int points, string reason)
        {
            if (s_Instance != null)
                s_Instance.AddScore(points, reason);
        }

        /// <summary>
        /// Shows a message in front of the player if a GameManager exists in the scene.
        /// </summary>
        public static void TryShowMessage(string message)
        {
            if (s_Instance != null)
                s_Instance.ShowMessage(message);
        }

        public void AddScore(int points, string reason)
        {
            if (m_Escaped)
                return;

            m_Score += points;
            ShowMessage($"+{points}  {reason}");

            if (m_AudioSource != null && m_ScoreClip != null)
                m_AudioSource.PlayOneShot(m_ScoreClip);
        }

        public void ShowMessage(string message)
        {
            if (m_MessageText == null)
                return;

            if (m_MessageRoutine != null)
                StopCoroutine(m_MessageRoutine);
            m_MessageRoutine = StartCoroutine(MessageRoutine(message));
        }

        IEnumerator MessageRoutine(string message)
        {
            m_MessageText.text = message;
            m_MessageText.alpha = 1f;
            m_MessageText.gameObject.SetActive(true);

            yield return new WaitForSeconds(m_MessageDuration);

            for (var t = 0f; t < 0.5f; t += Time.deltaTime)
            {
                m_MessageText.alpha = 1f - t / 0.5f;
                yield return null;
            }

            m_MessageText.gameObject.SetActive(false);
            m_MessageRoutine = null;
        }

        /// <summary>
        /// Ends the game: shows the score and time in front of the player.
        /// </summary>
        public void Escape()
        {
            if (m_Escaped)
                return;

            AddScore(200, "Escaped!");
            m_Escaped = true;

            var time = elapsedTime;
            SaveResults(time);
            if (m_Ending != null)
            {
                if (m_AudioSource != null && m_EscapeClip != null)
                    m_AudioSource.PlayOneShot(m_EscapeClip);
                m_Ending.Begin();
                return;
            }

            var minutes = Mathf.FloorToInt(time / 60f);
            var seconds = Mathf.FloorToInt(time % 60f);

            if (m_EndScreenText != null)
                m_EndScreenText.text = $"YOU ESCAPED\n\nScore: {m_Score}\nTime: {minutes:00}:{seconds:00}";

            if (m_EndScreen != null && m_PlayerCamera != null)
            {
                var head = m_PlayerCamera.transform;
                var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                if (forward.sqrMagnitude < 0.001f)
                    forward = Vector3.forward;
                forward.Normalize();

                m_EndScreen.transform.SetPositionAndRotation(head.position + forward * m_EndScreenDistance, Quaternion.LookRotation(forward, Vector3.up));
                m_EndScreen.SetActive(true);
            }

            if (m_AudioSource != null && m_EscapeClip != null)
                m_AudioSource.PlayOneShot(m_EscapeClip);

            if (m_RestartDelay > 0f)
                StartCoroutine(RestartRoutine());
        }

        // Counts the notes read and keeps the results for the start room and the leaderboard.
        void SaveResults(float time)
        {
            int notes = 0, notesTotal = 0, facts = 0, factsTotal = 0;
            foreach (var paper in FindObjectsByType<Interactables.ReadablePaper>(FindObjectsSortMode.None))
            {
                if (paper.name.StartsWith("Note_NarvikFact"))
                {
                    factsTotal++;
                    if (paper.hasBeenRead)
                        facts++;
                }
                else if (paper.name.StartsWith("Note_"))
                {
                    notesTotal++;
                    if (paper.hasBeenRead)
                        notes++;
                }
            }
            LastRun.time = time;
            LastRun.score = m_Score;
            LastRun.notesRead = notes;
            LastRun.notesTotal = notesTotal;
            LastRun.factsRead = facts;
            LastRun.factsTotal = factsTotal;
            LastRun.hintsOn = GameSettings.findHints;
            LastRun.rank = Leaderboard.Add(time, m_Score);
            LastRun.pending = true;
        }

        IEnumerator RestartRoutine()
        {
            yield return new WaitForSeconds(m_RestartDelay);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
