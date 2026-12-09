using System;
using UnityEngine;

namespace UiTEscapeRoom.Game
{
    /// <summary>
    /// Comfort and help options the player picks in the start room. Kept between sessions and scenes.
    /// </summary>
    public static class GameSettings
    {
        const string k_SmoothTurn = "settings.smoothTurn";
        const string k_FindHints = "settings.findHints";
        const string k_CameraShake = "settings.cameraShake";
        const string k_Seated = "settings.seated";

        /// <summary>Raised whenever any setting changes.</summary>
        public static event Action changed;

        /// <summary>Turn smoothly with the stick (true) or in 45 degree steps (false).</summary>
        public static bool smoothTurn
        {
            get => Get(k_SmoothTurn, true);
            set => Set(k_SmoothTurn, value);
        }

        /// <summary>Outline and chime on things the player needs to find.</summary>
        public static bool findHints
        {
            get => Get(k_FindHints, true);
            set => Set(k_FindHints, value);
        }

        /// <summary>Small view shake on hard hits.</summary>
        public static bool cameraShake
        {
            get => Get(k_CameraShake, true);
            set => Set(k_CameraShake, value);
        }

        /// <summary>Playing seated: the view is raised to standing height.</summary>
        public static bool seated
        {
            get => Get(k_Seated, false);
            set => Set(k_Seated, value);
        }

        static bool Get(string key, bool fallback) => PlayerPrefs.GetInt(key, fallback ? 1 : 0) != 0;

        static void Set(string key, bool value)
        {
            if (Get(key, !value) == value && PlayerPrefs.HasKey(key))
                return;
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
            changed?.Invoke();
        }
    }
}
