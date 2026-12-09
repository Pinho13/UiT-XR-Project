using TMPro;
using UiTEscapeRoom.Interactables;
using UnityEngine;

namespace UiTEscapeRoom.Intro
{
    /// <summary>
    /// "Before you start" checklist in the start room. Each step is ticked off as the player does it, so they
    /// try every control once before the game: the light switch, the flashlight, reading a note and moving.
    /// When all are done (or after a while anyway) the headset lights up to show what to do next.
    /// </summary>
    public class TrainingBoard : MonoBehaviour
    {
        [SerializeField]
        TMP_Text m_Text;

        [SerializeField]
        LightSwitch m_LightSwitch;

        [SerializeField]
        Flashlight m_Flashlight;

        [SerializeField]
        ReadablePaper m_Note;

        [SerializeField, Tooltip("The player rig; moving or turning it ticks the last step.")]
        Transform m_Rig;

        [SerializeField, Tooltip("Outlined once the checklist is done, to show what to do next.")]
        Findable m_Headset;

        [SerializeField, Tooltip("Seconds after which the headset is pointed out even if steps are left.")]
        float m_ShowHeadsetAfter = 120f;

        [SerializeField]
        AudioSource m_AudioSource;

        [SerializeField]
        AudioClip m_StepDoneClip;

        static readonly string[] k_Steps =
        {
            "Press the <b>light switch</b> by the desk.",
            "Turn on your <b>flashlight</b>: left trigger.",
            "Pick up the <b>note</b> on the desk and read it.",
            "<b>Walk</b> with the left stick, <b>turn</b> with the right.",
        };

        readonly bool[] m_Done = new bool[k_Steps.Length];
        Vector3 m_RigStart;
        float m_RigStartYaw;
        float m_StartTime;
        bool m_Finished;

        void Start()
        {
            m_StartTime = Time.time;
            if (m_Rig != null)
            {
                m_RigStart = m_Rig.position;
                m_RigStartYaw = m_Rig.eulerAngles.y;
            }
            Refresh();
        }

        void Update()
        {
            var changed = false;
            changed |= Check(0, m_LightSwitch != null && m_LightSwitch.presses > 0);
            changed |= Check(1, m_Flashlight != null && m_Flashlight.isOn);
            changed |= Check(2, m_Note != null && m_Note.hasBeenRead);
            changed |= Check(3, m_Rig != null && (Vector3.Distance(Flat(m_Rig.position), Flat(m_RigStart)) > 0.4f
                                                 || Mathf.Abs(Mathf.DeltaAngle(m_Rig.eulerAngles.y, m_RigStartYaw)) > 30f));
            if (changed)
                Refresh();

            if (m_Headset != null && (m_Finished || Time.time - m_StartTime > m_ShowHeadsetAfter))
                m_Headset.Highlight(true);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        bool Check(int step, bool done)
        {
            if (!done || m_Done[step])
                return false;
            m_Done[step] = true;
            if (m_AudioSource != null && m_StepDoneClip != null)
                m_AudioSource.PlayOneShot(m_StepDoneClip);
            return true;
        }

        void Refresh()
        {
            var all = true;
            var text = "<size=130%><b>BEFORE YOU START</b></size>\n<size=40%> </size>\n";
            for (var i = 0; i < k_Steps.Length; i++)
            {
                all &= m_Done[i];
                text += m_Done[i]
                    ? $"<color=#1B5E36><b>DONE</b>  {k_Steps[i]}</color>\n"
                    : $"<color=#8A4B12><b>{i + 1}.</b></color>  {k_Steps[i]}\n";
                text += "<size=35%> </size>\n";
            }
            text += all
                ? "<color=#1B5E36><b>You're ready! Pick up the headset.</b></color>"
                : "<color=#555555>Then pick up the headset to start.</color>";
            m_Finished = all;
            if (m_Text != null)
                m_Text.text = text;
        }
    }
}
