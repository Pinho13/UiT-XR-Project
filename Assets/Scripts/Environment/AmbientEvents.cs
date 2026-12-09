using System.Collections;
using UiTEscapeRoom.Game;
using UnityEngine;

namespace UiTEscapeRoom.Environment
{
    /// <summary>
    /// Now and then a sound somewhere in the building, away from the player: a creak, knocking pipes, a far
    /// door, and sometimes Hans's uneven steps passing by. Keeps the empty building feeling not quite empty.
    /// </summary>
    public class AmbientEvents : MonoBehaviour
    {
        [SerializeField, Tooltip("The player's head. Defaults to Camera.main.")]
        Transform m_Head;

        [SerializeField]
        AudioClip[] m_Clips;

        [SerializeField, Tooltip("Hans's steps: they move past the player as they play.")]
        AudioClip m_Steps;

        [SerializeField, Tooltip("Chance that an event is Hans walking by.")]
        float m_StepsChance = 0.2f;

        [SerializeField, Tooltip("Seconds between events (random in this range).")]
        Vector2 m_Interval = new Vector2(14f, 32f);

        [SerializeField, Tooltip("How far from the player events are heard, in metres.")]
        Vector2 m_Distance = new Vector2(6f, 13f);

        [SerializeField]
        float m_Volume = 0.6f;

        [SerializeField, Tooltip("The low drone under everything; fades out once the player has escaped.")]
        AudioSource m_Drone;

        AudioSource m_Source;

        void Awake()
        {
            if (m_Head == null && Camera.main != null)
                m_Head = Camera.main.transform;
            var go = new GameObject("Ambient Event Source");
            go.transform.SetParent(transform, false);
            m_Source = go.AddComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 1f;
            m_Source.rolloffMode = AudioRolloffMode.Linear;
            m_Source.minDistance = 2f;
            m_Source.maxDistance = 22f;
            m_Source.dopplerLevel = 0f;
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(Random.Range(6f, 12f));
            while (true)
            {
                var escaped = GameManager.instance != null && GameManager.instance.escaped;
                if (m_Head != null && !escaped)
                {
                    if (m_Steps != null && Random.value < m_StepsChance)
                        yield return Walk();
                    else if (m_Clips != null && m_Clips.Length > 0)
                        Play(m_Clips[Random.Range(0, m_Clips.Length)], Around(Random.Range(m_Distance.x, m_Distance.y)));
                }
                yield return new WaitForSeconds(Random.Range(m_Interval.x, m_Interval.y));
            }
        }

        void Update()
        {
            if (m_Drone != null && GameManager.instance != null && GameManager.instance.escaped)
                m_Drone.volume = Mathf.MoveTowards(m_Drone.volume, 0f, Time.deltaTime * 0.1f);
        }

        Vector3 Around(float distance)
        {
            var angle = Random.Range(0f, Mathf.PI * 2f);
            return m_Head.position + new Vector3(Mathf.Cos(angle), Random.Range(-0.5f, 1.5f), Mathf.Sin(angle)) * distance;
        }

        void Play(AudioClip clip, Vector3 at)
        {
            m_Source.transform.position = at;
            m_Source.pitch = Random.Range(0.9f, 1.1f);
            m_Source.PlayOneShot(clip, m_Volume);
        }

        // Steps that cross behind the player, a wall or two away.
        IEnumerator Walk()
        {
            var side = Vector3.ProjectOnPlane(m_Head.right, Vector3.up).normalized;
            var back = -Vector3.ProjectOnPlane(m_Head.forward, Vector3.up).normalized;
            var centre = m_Head.position + back * Random.Range(5f, 8f);
            var from = centre - side * 5f;
            var to = centre + side * 5f;
            if (Random.value < 0.5f)
                (from, to) = (to, from);
            m_Source.transform.position = from;
            m_Source.pitch = 1f;
            m_Source.PlayOneShot(m_Steps, m_Volume);
            var length = m_Steps.length;
            for (var t = 0f; t < length; t += Time.deltaTime)
            {
                m_Source.transform.position = Vector3.Lerp(from, to, t / length);
                yield return null;
            }
        }
    }
}
