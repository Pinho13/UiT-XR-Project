using TMPro;
using UiTEscapeRoom.Effects;
using UiTEscapeRoom.Game;
using UiTEscapeRoom.Interactables;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UiTEscapeRoom.Intro
{
    /// <summary>
    /// After an escape the player wakes up back at the desk at seven in the morning: a note from Ida, the
    /// results on a sheet to pick up, their place on the leaderboard, and buttons to start over or quit.
    /// In a fresh start room none of this shows.
    /// </summary>
    public class MorningWakeUp : MonoBehaviour
    {
        [SerializeField]
        WallClock m_Clock;

        [SerializeField]
        LeaderboardBoard m_Leaderboard;

        [SerializeField, Tooltip("Shown only in the morning.")]
        GameObject[] m_MorningOnly;

        [SerializeField, Tooltip("Body text of the results sheet.")]
        TMP_Text m_Results;

        [SerializeField]
        TrainingBoard m_Training;

        [SerializeField]
        TMP_Text m_TrainingText;

        [SerializeField]
        PushButton m_NewPlayerButton;

        [SerializeField]
        PushButton m_QuitButton;

        [SerializeField]
        ScreenFade m_Fade;

        [SerializeField]
        float m_FadeDuration = 3f;

        void Start()
        {
            var morning = LastRun.pending;
            LastRun.pending = false;
            foreach (var go in m_MorningOnly)
                if (go != null)
                    go.SetActive(morning);
            if (m_Leaderboard != null)
                m_Leaderboard.Refresh(morning ? LastRun.rank : -1);
            if (!morning)
                return;

            if (m_Clock != null)
                m_Clock.ShowMorning();
            if (m_Training != null)
                m_Training.enabled = false;
            if (m_TrainingText != null)
                m_TrainingText.text = "<size=130%><b>GOOD MORNING</b></size>\n<size=40%> </size>\n" +
                                      "You made it out!\n<size=35%> </size>\n" +
                                      "Your results are on the desk.\n<size=35%> </size>\n" +
                                      "Put the headset on to play again,\nor press <b>New player</b> for the next person.";
            if (m_Results != null)
                m_Results.text = Results();
            if (m_NewPlayerButton != null)
                m_NewPlayerButton.onPressed.AddListener(() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex));
            if (m_QuitButton != null)
                m_QuitButton.onPressed.AddListener(Quit);
            if (m_Fade != null)
            {
                m_Fade.Set(Color.white);
                m_Fade.FadeTo(new Color(1f, 1f, 1f, 0f), m_FadeDuration);
            }
        }

        static string Results()
        {
            var text = $"Escaped in <b>{LastRun.FormatTime(LastRun.time)}</b>\nScore: <b>{LastRun.score}</b>\n\n" +
                       $"Story notes read: {LastRun.notesRead}/{LastRun.notesTotal}\n" +
                       $"Narvik facts found: {LastRun.factsRead}/{LastRun.factsTotal}\n" +
                       $"Finding hints: {(LastRun.hintsOn ? "on" : "off")}\n\n" +
                       $"You are a: <b>{LastRun.Title()}</b>";
            if (LastRun.rank >= 0)
                text += $"\n\n<b>#{LastRun.rank + 1}</b> on the leaderboard!";
            // Same paragraph spacing as the printed papers.
            return text.Replace("\n\n", "\n");
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
