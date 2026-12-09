using UiTEscapeRoom.Game;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Applies <see cref="GameSettings"/> to the player rig: the turning style, and extra height for seated play.
    /// Put on the XR Origin.
    /// </summary>
    public class SettingsApplier : MonoBehaviour
    {
        [SerializeField, Tooltip("Moved up for seated play. Defaults to the rig's Camera Offset.")]
        Transform m_CameraOffset;

        [SerializeField, Tooltip("How much higher the view is when seated, in metres.")]
        float m_SeatedLift = 0.45f;

        float m_AppliedLift;

        void Awake()
        {
            if (m_CameraOffset == null)
                m_CameraOffset = transform.Find("Camera Offset");
        }

        void OnEnable()
        {
            GameSettings.changed += Apply;
        }

        void OnDisable()
        {
            GameSettings.changed -= Apply;
        }

        // After the XR Origin has set up its own camera height.
        void Start() => Apply();

        void Apply()
        {
            foreach (var manager in GetComponentsInChildren<ControllerInputActionManager>(true))
                manager.smoothTurnEnabled = GameSettings.smoothTurn;

            if (m_CameraOffset != null)
            {
                var lift = GameSettings.seated ? m_SeatedLift : 0f;
                m_CameraOffset.localPosition += Vector3.up * (lift - m_AppliedLift);
                m_AppliedLift = lift;
            }
        }
    }
}
