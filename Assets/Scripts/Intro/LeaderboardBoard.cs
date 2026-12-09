using TMPro;
using UiTEscapeRoom.Game;
using UnityEngine;

namespace UiTEscapeRoom.Intro
{
    /// <summary>The five fastest escapes, on a board in the start room. The latest one is marked.</summary>
    public class LeaderboardBoard : MonoBehaviour
    {
        [SerializeField]
        TMP_Text m_Text;

        public void Refresh(int highlight)
        {
            if (m_Text == null)
                return;
            var entries = Leaderboard.Load();
            var text = "<size=125%><b>FASTEST ESCAPES</b></size>\n<size=40%> </size>\n";
            for (var i = 0; i < Leaderboard.size; i++)
            {
                var line = i < entries.Count
                    ? $"{i + 1}.  {LastRun.FormatTime(entries[i].time)}   <color=#9AA4AE>{entries[i].score} pts  {entries[i].date}</color>"
                    : $"{i + 1}.  <color=#6B7580>--:--</color>";
                text += (i == highlight ? $"<color=#FFB347><b>{line}  (you)</b></color>" : line) + "\n";
            }
            m_Text.text = text;
        }
    }
}
