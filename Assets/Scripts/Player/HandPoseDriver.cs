using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Animates the fingers of a rigged hand from the controller's grip and trigger.
    /// </summary>
    /// <remarks>
    /// Built for the PolyOne "Free Pack - VR Hands" rig (bones named J_Left_HandIndex1 and so on).
    /// That model has both hands in one mesh, so this also collapses the hand it isn't driving.
    /// Poses:
    /// - Free hand: middle, ring and pinky follow the grip; the index follows the trigger (pointing when only the grip is held).
    /// - Carrying something: the hand stays closed around it.
    /// - Holding the flashlight: a fixed wrap around the handle, with the index finger pressing the button on trigger.
    /// </remarks>
    public class HandPoseDriver : MonoBehaviour
    {
        public enum Hand { Left, Right }

        [SerializeField]
        Hand m_Hand = Hand.Left;

        [SerializeField, Tooltip("Grip value, e.g. XRI Left Interaction/Select Value.")]
        InputActionReference m_GripValue;

        [SerializeField, Tooltip("Trigger value, e.g. XRI Left Interaction/Activate Value.")]
        InputActionReference m_TriggerValue;

        [SerializeField, Tooltip("Optional interactor: while it holds something the hand stays closed.")]
        XRBaseInteractor m_Interactor;

        [SerializeField, Tooltip("Hold the flashlight pose instead of following the grip.")]
        bool m_HoldingFlashlight;

        [Header("Pose")]
        [SerializeField, Tooltip("Local bone axis the fingers bend around.")]
        Vector3 m_CurlAxis = Vector3.right;

        [SerializeField, Tooltip("Degrees each finger joint bends when fully closed.")]
        float m_FingerCurl = 75f;

        [SerializeField, Tooltip("Degrees each thumb joint bends when fully closed.")]
        float m_ThumbCurl = 35f;

        [SerializeField, Tooltip("How quickly fingers follow the input.")]
        float m_Speed = 18f;

        struct Joint
        {
            public Transform bone;
            public Quaternion rest;
        }

        readonly List<Joint>[] m_Fingers = new List<Joint>[5]; // 0 thumb, 1 index, 2 middle, 3 ring, 4 pinky
        readonly float[] m_Curl = new float[5];

        static readonly string[] k_FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        public bool holdingFlashlight
        {
            get => m_HoldingFlashlight;
            set => m_HoldingFlashlight = value;
        }

        void Awake()
        {
            var side = m_Hand == Hand.Left ? "Left" : "Right";
            var other = m_Hand == Hand.Left ? "Right" : "Left";

            for (var f = 0; f < 5; f++)
            {
                m_Fingers[f] = new List<Joint>();
                for (var j = 1; j <= 3; j++)
                {
                    var bone = FindDeep(transform, $"J_{side}_Hand{k_FingerNames[f]}{j}");
                    if (bone != null)
                        m_Fingers[f].Add(new Joint { bone = bone, rest = bone.localRotation });
                }
            }

            // The model contains both hands: collapse the one this hand doesn't use.
            var otherRoot = FindDeep(transform, $"J_{other}");
            if (otherRoot != null)
                otherRoot.localScale = Vector3.zero;

            // The pack's idle animation would overwrite the finger pose every frame.
            var animator = GetComponentInChildren<Animator>();
            if (animator != null)
                animator.enabled = false;
        }

        void OnEnable()
        {
            Enable(m_GripValue);
            Enable(m_TriggerValue);
        }

        void LateUpdate()
        {
            var grip = Read(m_GripValue);
            var trigger = Read(m_TriggerValue);

            float thumb, index, others;
            if (m_HoldingFlashlight)
            {
                // Wrapped around the handle; the index finger presses the switch.
                others = 0.85f;
                thumb = 0.6f;
                index = Mathf.Lerp(0.45f, 0.9f, trigger);
            }
            else
            {
                if (m_Interactor != null && m_Interactor.hasSelection)
                {
                    grip = Mathf.Max(grip, 0.9f);
                    trigger = Mathf.Max(trigger, 0.8f);
                }

                others = grip;
                index = trigger;
                thumb = Mathf.Max(grip, trigger) * 0.8f;
            }

            var k = 1f - Mathf.Exp(-m_Speed * Time.deltaTime);
            m_Curl[0] = Mathf.Lerp(m_Curl[0], thumb, k);
            m_Curl[1] = Mathf.Lerp(m_Curl[1], index, k);
            for (var f = 2; f < 5; f++)
                m_Curl[f] = Mathf.Lerp(m_Curl[f], others, k);

            for (var f = 0; f < 5; f++)
            {
                var angle = (f == 0 ? m_ThumbCurl : m_FingerCurl) * m_Curl[f];
                foreach (var joint in m_Fingers[f])
                    joint.bone.localRotation = joint.rest * Quaternion.AngleAxis(angle, m_CurlAxis);
            }
        }

        /// <summary>
        /// Sets every finger straight away to the given curl (0 open, 1 closed), e.g. for previews.
        /// </summary>
        public void SnapTo(float thumb, float index, float others)
        {
            m_Curl[0] = thumb;
            m_Curl[1] = index;
            for (var f = 2; f < 5; f++)
                m_Curl[f] = others;
        }

        static void Enable(InputActionReference reference)
        {
            if (reference != null && reference.action != null && !reference.action.enabled)
                reference.action.Enable();
        }

        static float Read(InputActionReference reference)
        {
            if (reference == null || reference.action == null)
                return 0f;
            return Mathf.Clamp01(reference.action.ReadValue<float>());
        }

        static Transform FindDeep(Transform root, string name)
        {
            if (root.name == name)
                return root;
            foreach (Transform child in root)
            {
                var found = FindDeep(child, name);
                if (found != null)
                    return found;
            }
            return null;
        }
    }
}
