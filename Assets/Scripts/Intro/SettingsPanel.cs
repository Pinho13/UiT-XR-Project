using System;
using TMPro;
using UiTEscapeRoom.Game;
using UiTEscapeRoom.Interactables;
using UnityEngine;

namespace UiTEscapeRoom.Intro
{
    /// <summary>
    /// Wall panel with a push button for each comfort and help option. Each label shows the current choice.
    /// The choices are kept for the game (see <see cref="GameSettings"/>).
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        [Serializable]
        struct Row
        {
            public PushButton button;
            public TMP_Text label;
        }

        [SerializeField, Tooltip("Turning, finding hints, camera shake, height: in that order.")]
        Row[] m_Rows = new Row[4];

        void OnEnable()
        {
            for (var i = 0; i < m_Rows.Length; i++)
            {
                var index = i;
                if (m_Rows[i].button != null)
                    m_Rows[i].button.onPressed.AddListener(() => Toggle(index));
            }
            GameSettings.changed += Refresh;
            Refresh();
        }

        void OnDisable()
        {
            foreach (var row in m_Rows)
                if (row.button != null)
                    row.button.onPressed.RemoveAllListeners();
            GameSettings.changed -= Refresh;
        }

        static void Toggle(int index)
        {
            switch (index)
            {
                case 0: GameSettings.smoothTurn = !GameSettings.smoothTurn; break;
                case 1: GameSettings.findHints = !GameSettings.findHints; break;
                case 2: GameSettings.cameraShake = !GameSettings.cameraShake; break;
                case 3: GameSettings.seated = !GameSettings.seated; break;
            }
        }

        void Refresh()
        {
            Set(0, "Turning", GameSettings.smoothTurn ? "Smooth" : "In steps");
            Set(1, "Finding hints", GameSettings.findHints ? "On" : "Off");
            Set(2, "Camera shake", GameSettings.cameraShake ? "On" : "Off");
            Set(3, "I'm playing", GameSettings.seated ? "Seated" : "Standing");
        }

        void Set(int index, string name, string value)
        {
            if (index < m_Rows.Length && m_Rows[index].label != null)
                m_Rows[index].label.text = $"{name}\n<b><color=#8A4B12>{value}</color></b>";
        }
    }
}
