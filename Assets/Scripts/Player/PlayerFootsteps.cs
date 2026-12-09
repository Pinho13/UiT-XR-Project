using UnityEngine;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Quiet footsteps as the player moves, walking with the stick or in real life. Put on the XR Origin.
    /// </summary>
    public class PlayerFootsteps : MonoBehaviour
    {
        [SerializeField, Tooltip("The player's head. Defaults to the camera under the rig.")]
        Transform m_Head;

        [SerializeField]
        AudioClip[] m_Steps;

        [SerializeField, Tooltip("Distance between steps, in metres.")]
        float m_Stride = 0.7f;

        [SerializeField]
        float m_Volume = 0.3f;

        AudioSource m_Source;
        Vector3 m_Last;
        float m_Travelled;
        int m_Index;

        void Awake()
        {
            if (m_Head == null)
            {
                var cam = GetComponentInChildren<Camera>(true);
                m_Head = cam != null ? cam.transform : transform;
            }
            m_Source = gameObject.AddComponent<AudioSource>();
            m_Source.playOnAwake = false;
            m_Source.spatialBlend = 0f;
        }

        void OnEnable() => m_Last = Feet();

        Vector3 Feet() => new Vector3(m_Head.position.x, 0f, m_Head.position.z);

        void Update()
        {
            var now = Feet();
            var moved = Vector3.Distance(now, m_Last);
            m_Last = now;
            // A teleport or a respawn is a jump, not walking.
            if (moved > 1f)
            {
                m_Travelled = 0f;
                Step(0.7f);
                return;
            }
            m_Travelled += moved;
            if (m_Travelled >= m_Stride)
            {
                m_Travelled = 0f;
                Step(1f);
            }
        }

        void Step(float loudness)
        {
            if (m_Steps == null || m_Steps.Length == 0)
                return;
            m_Index = (m_Index + 1 + Random.Range(0, m_Steps.Length - 1)) % m_Steps.Length;
            m_Source.pitch = Random.Range(0.92f, 1.08f);
            m_Source.PlayOneShot(m_Steps[m_Index], m_Volume * loudness * Random.Range(0.85f, 1f));
        }
    }
}
