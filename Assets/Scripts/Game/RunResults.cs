using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// How the last escape went, carried from the game into the start room the player wakes up in.
    /// </summary>
    public static class LastRun
    {
        /// <summary>True between escaping and the start room showing the results.</summary>
        public static bool pending;

        public static float time;
        public static int score;
        public static int notesRead;
        public static int notesTotal;
        public static int factsRead;
        public static int factsTotal;
        public static bool hintsOn;

        /// <summary>Place on the leaderboard (0 is first), or -1 if it didn't make the top five.</summary>
        public static int rank = -1;

        /// <summary>A short title for how the player did.</summary>
        public static string Title()
        {
            if (factsTotal > 0 && factsRead == factsTotal && notesRead == notesTotal)
                return "Narvik expert";
            if (time < 6f * 60f)
                return "Speed runner";
            if (time < 12f * 60f)
                return "Night owl";
            return "Hans's best friend";
        }

        public static string FormatTime(float seconds)
        {
            var s = Mathf.FloorToInt(seconds);
            return $"{s / 60:00}:{s % 60:00}";
        }
    }

    /// <summary>The five fastest escapes on this machine.</summary>
    public static class Leaderboard
    {
        const string k_Key = "leaderboard";
        public const int size = 5;

        [Serializable]
        public struct Entry
        {
            public float time;
            public int score;
            public string date;
        }

        public static List<Entry> Load()
        {
            var list = new List<Entry>();
            foreach (var part in PlayerPrefs.GetString(k_Key, "").Split(';'))
            {
                var fields = part.Split('|');
                if (fields.Length < 3)
                    continue;
                if (float.TryParse(fields[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var time)
                    && int.TryParse(fields[1], out var score))
                    list.Add(new Entry { time = time, score = score, date = fields[2] });
            }
            return list;
        }

        /// <summary>Adds an escape and returns its place (0 is first), or -1 if it isn't in the top five.</summary>
        public static int Add(float time, int score)
        {
            var list = Load();
            var entry = new Entry { time = time, score = score, date = DateTime.Now.ToString("dd.MM", CultureInfo.InvariantCulture) };
            list.Add(entry);
            list.Sort((a, b) => a.time.CompareTo(b.time));
            var rank = list.IndexOf(entry);
            if (list.Count > size)
                list.RemoveRange(size, list.Count - size);
            var parts = new List<string>();
            foreach (var e in list)
                parts.Add($"{e.time.ToString("F1", CultureInfo.InvariantCulture)}|{e.score}|{e.date}");
            PlayerPrefs.SetString(k_Key, string.Join(";", parts));
            PlayerPrefs.Save();
            return rank < size ? rank : -1;
        }
    }
}
