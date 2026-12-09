using System.Collections;
using UnityEngine;

namespace UiTEscapeRoom.Effects
{
    /// <summary>
    /// Fades the player's whole view to a colour and back, with a small sphere around the head drawn over
    /// everything. One per scene.
    /// </summary>
    public class ScreenFade : MonoBehaviour
    {
        [SerializeField, Tooltip("A material using UiT/Screen Fade.")]
        Material m_Material;

        [SerializeField, Tooltip("The player's camera. Defaults to Camera.main.")]
        Camera m_Camera;

        static ScreenFade s_Instance;
        Renderer m_Sphere;
        MaterialPropertyBlock m_Block;
        Color m_Color = Color.clear;
        Coroutine m_Routine;

        public static ScreenFade instance => s_Instance;

        void Awake()
        {
            s_Instance = this;
            if (m_Camera == null)
                m_Camera = Camera.main;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Screen Fade";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(m_Camera != null ? m_Camera.transform : transform, false);
            go.transform.localScale = Vector3.one * 0.5f;
            m_Sphere = go.GetComponent<Renderer>();
            m_Sphere.sharedMaterial = m_Material;
            m_Sphere.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_Sphere.receiveShadows = false;
            m_Block = new MaterialPropertyBlock();
            Set(m_Color);
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        /// <summary>Shows <paramref name="color"/> straight away.</summary>
        public void Set(Color color)
        {
            m_Color = color;
            m_Block.SetColor("_Color", color);
            m_Sphere.SetPropertyBlock(m_Block);
            m_Sphere.enabled = color.a > 0.001f;
        }

        /// <summary>Fades from the current colour to <paramref name="to"/>.</summary>
        public Coroutine FadeTo(Color to, float duration)
        {
            if (m_Routine != null)
                StopCoroutine(m_Routine);
            m_Routine = StartCoroutine(Fade(m_Color, to, duration));
            return m_Routine;
        }

        IEnumerator Fade(Color from, Color to, float duration)
        {
            for (var t = 0f; t < duration; t += Time.deltaTime)
            {
                Set(Color.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration)));
                yield return null;
            }
            Set(to);
            m_Routine = null;
        }
    }
}
