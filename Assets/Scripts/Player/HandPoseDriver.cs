using System.Collections.Generic;
using UiTEscapeRoom.Interactables;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Animates the fingers of a rigged hand from the controller's grip and trigger, and wraps the hand
    /// around whatever it holds.
    /// </summary>
    /// <remarks>
    /// Built for the PolyOne "Free Pack - VR Hands" rig (bones named J_Left_HandIndex1 and so on).
    /// That model has both hands in one mesh, so this also collapses the hand it isn't driving.
    /// Poses:
    /// - Free hand: middle, ring and pinky follow the grip; the index follows the trigger (pointing when only the grip is held).
    /// - Holding an object with a <see cref="GripPose"/>: the hand moves onto its grip point and closes to its finger curls.
    /// - Holding something without one: the hand stays closed.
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

        [SerializeField, Tooltip("Optional interactor: while it holds something the hand wraps around it.")]
        XRBaseInteractor m_Interactor;

        [SerializeField, Tooltip("Hold the flashlight pose instead of following the grip (used when no carried grip is set).")]
        bool m_HoldingFlashlight;

        [SerializeField, Tooltip("Centre of the closed fist, a child of this hand. Z along the fist toward the thumb, Y toward the knuckles.")]
        Transform m_GripFrame;

        [Header("Pose")]
        [SerializeField, Tooltip("Local bone axis the fingers bend around.")]
        Vector3 m_CurlAxis = Vector3.right;

        [SerializeField, Tooltip("Degrees each finger joint bends when fully closed.")]
        float m_FingerCurl = 75f;

        [SerializeField, Tooltip("Degrees each thumb joint bends when fully closed.")]
        float m_ThumbCurl = 35f;

        [SerializeField, Tooltip("How much each of the three finger joints bends, from the knuckle out. Real fingers bend most at the middle joint.")]
        Vector3 m_JointWeights = new Vector3(0.95f, 1.15f, 0.8f);

        [SerializeField, Tooltip("How quickly fingers follow the input.")]
        float m_Speed = 18f;

        [SerializeField, Tooltip("How quickly the hand moves onto a held object's grip.")]
        float m_SnapSpeed = 30f;

        struct Joint
        {
            public Transform bone;
            public Quaternion rest;
        }

        readonly List<Joint>[] m_Fingers = new List<Joint>[5]; // 0 thumb, 1 index, 2 middle, 3 ring, 4 pinky
        readonly float[] m_Curl = new float[5];
        bool m_Initialized;

        Vector3 m_RestPosition;
        Quaternion m_RestRotation;
        float m_Snap; // 0 at rest, 1 on the held object's grip
        GripPose m_LastPose;
        GripPose m_CarriedPose;

        static readonly string[] k_FingerNames = { "Thumb", "Index", "Middle", "Ring", "Pinky" };

        public bool holdingFlashlight
        {
            get => m_HoldingFlashlight;
            set => m_HoldingFlashlight = value;
        }

        /// <summary>
        /// Something this hand carries outside the interaction system (e.g. the flashlight).
        /// </summary>
        public GripPose carriedPose
        {
            get => m_CarriedPose;
            set => m_CarriedPose = value;
        }

        /// <summary>Centre of the closed fist.</summary>
        public Transform gripFrame => m_GripFrame;

        void Awake()
        {
            Initialize();

            m_RestPosition = transform.localPosition;
            m_RestRotation = transform.localRotation;

            // The model contains both hands: collapse the one this hand doesn't use.
            var other = m_Hand == Hand.Left ? "Right" : "Left";
            var otherRoot = FindDeep(transform, $"J_{other}");
            if (otherRoot != null)
                otherRoot.localScale = Vector3.zero;

            // The pack's idle animation would overwrite the finger pose every frame.
            var animator = GetComponentInChildren<Animator>();
            if (animator != null)
                animator.enabled = false;
        }

        void Initialize()
        {
            if (m_Initialized)
                return;
            m_Initialized = true;

            var side = m_Hand == Hand.Left ? "Left" : "Right";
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
            var held = HeldPose();

            float thumb, index, others;
            if (held != null)
            {
                thumb = held.thumb;
                index = held.Index(trigger);
                others = held.others;
            }
            else if (m_HoldingFlashlight)
            {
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
            ApplyFingers();

            // Move onto the held object's grip, and back to rest when it is let go.
            if (held != null)
                m_LastPose = held;
            var snapK = 1f - Mathf.Exp(-m_SnapSpeed * Time.deltaTime);
            m_Snap = Mathf.Lerp(m_Snap, held != null ? 1f : 0f, snapK);
            if (held == null && m_Snap < 0.001f)
                m_LastPose = null;
            ApplyPlacement(m_LastPose, m_Snap);
        }

        GripPose HeldPose()
        {
            if (m_CarriedPose != null && m_CarriedPose.isActiveAndEnabled)
                return m_CarriedPose;
            if (m_Interactor != null && m_Interactor.hasSelection)
            {
                var selected = m_Interactor.firstInteractableSelected;
                if (selected is Component component)
                    return component.GetComponentInParent<GripPose>();
            }
            return null;
        }

        void ApplyFingers()
        {
            for (var f = 0; f < 5; f++)
            {
                var maxAngle = f == 0 ? m_ThumbCurl : m_FingerCurl;
                var joints = m_Fingers[f];
                for (var j = 0; j < joints.Count; j++)
                {
                    var weight = f == 0 ? 1f : m_JointWeights[Mathf.Min(j, 2)];
                    var joint = joints[j];
                    joint.bone.localRotation = joint.rest * Quaternion.AngleAxis(maxAngle * weight * m_Curl[f], m_CurlAxis);
                }
            }
        }

        /// <summary>
        /// Places the hand so its grip frame sits on the object's grip point, blended from rest by <paramref name="amount"/>.
        /// </summary>
        void ApplyPlacement(GripPose pose, float amount)
        {
            var parent = transform.parent;
            if (pose == null || m_GripFrame == null || parent == null || amount <= 0f)
            {
                transform.localPosition = m_RestPosition;
                transform.localRotation = m_RestRotation;
                return;
            }

            // The grip frame's pose relative to this hand.
            var frameRotation = Quaternion.Inverse(transform.rotation) * m_GripFrame.rotation;
            var framePosition = transform.InverseTransformPoint(m_GripFrame.position);

            var grip = pose.gripPoint;
            var worldRotation = grip.rotation * Quaternion.Inverse(frameRotation);
            var worldPosition = grip.position - worldRotation * Vector3.Scale(framePosition, transform.lossyScale);

            var localRotation = Quaternion.Inverse(parent.rotation) * worldRotation;
            var localPosition = parent.InverseTransformPoint(worldPosition);

            // Stored relative to the controller, so it stays right when the controller moves again before rendering.
            transform.localRotation = Quaternion.Slerp(m_RestRotation, localRotation, amount);
            transform.localPosition = Vector3.Lerp(m_RestPosition, localPosition, amount);
        }

        /// <summary>
        /// Sets every finger straight away to the given curl (0 open, 1 closed), e.g. for previews.
        /// </summary>
        public void SnapTo(float thumb, float index, float others)
        {
            Initialize();
            m_Curl[0] = thumb;
            m_Curl[1] = index;
            for (var f = 2; f < 5; f++)
                m_Curl[f] = others;
            ApplyFingers();
        }

        /// <summary>
        /// Editor preview: closes the hand around <paramref name="pose"/> and moves it onto the grip straight away.
        /// The caller should record and restore the hand's transforms.
        /// </summary>
        public void PreviewGrip(GripPose pose, float trigger)
        {
            Initialize();
            m_RestPosition = transform.localPosition;
            m_RestRotation = transform.localRotation;
            SnapTo(pose.thumb, pose.Index(trigger), pose.others);
            ApplyPlacement(pose, 1f);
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
