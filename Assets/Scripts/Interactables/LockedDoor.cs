using System.Collections;
using UiTEscapeRoom.Game;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// A door that doesn't open. Grabbing it rattles the handle, plays the latch sound and says it's locked,
    /// so the player knows not to waste time on it.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class LockedDoor : MonoBehaviour
    {
        [SerializeField]
        string m_Message = "Door locked";

        [SerializeField, Tooltip("Jiggled when the door is tried (optional).")]
        Transform m_Handle;

        [SerializeField]
        AudioSource m_AudioSource;

        [SerializeField]
        AudioClip[] m_RattleClips;

        [SerializeField]
        float m_Cooldown = 1f;

        XRSimpleInteractable m_Interactable;
        float m_LastTry = -10f;
        Vector3 m_HandleRest;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            if (m_Handle != null)
                m_HandleRest = m_Handle.localPosition;
        }

        void OnEnable() => m_Interactable.selectEntered.AddListener(OnTried);

        void OnDisable() => m_Interactable.selectEntered.RemoveListener(OnTried);

        void OnTried(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRBaseInputInteractor input)
                input.SendHapticImpulse(0.4f, 0.12f);
            Try();
        }

        public void Try()
        {
            if (Time.time - m_LastTry < m_Cooldown)
                return;
            m_LastTry = Time.time;
            if (m_AudioSource != null && m_RattleClips != null && m_RattleClips.Length > 0)
            {
                m_AudioSource.pitch = Random.Range(0.93f, 1.07f);
                m_AudioSource.PlayOneShot(m_RattleClips[Random.Range(0, m_RattleClips.Length)]);
            }
            GameManager.TryShowMessage(m_Message);
            if (m_Handle != null)
                StartCoroutine(Jiggle());
        }

        IEnumerator Jiggle()
        {
            for (var t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                m_Handle.localPosition = m_HandleRest + Vector3.down * (0.008f * Mathf.Abs(Mathf.Sin(t * 45f)) * (1f - t / 0.35f));
                yield return null;
            }
            m_Handle.localPosition = m_HandleRest;
        }
    }
}
