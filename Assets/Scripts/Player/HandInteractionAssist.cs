using UiTEscapeRoom.Interactables;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Makes buttons and grabbing forgiving, and moves the hand model to what it interacts with.
    /// </summary>
    /// <remarks>
    /// - Near a button (<see cref="IPokeButton"/>) the hand locks on: it points, turns to face the button and
    ///   reaches the fingertip onto it. Pulling the trigger, or pushing toward it, plays a press and presses it,
    ///   even when the controller is a few centimetres off.
    /// - Near something grabbable the hand reaches out onto its grip, so grabbing visibly goes to it; when grabbed,
    ///   the object then rides back to the controller with the hand.
    /// Runs after <see cref="HandPoseDriver"/> and before <see cref="PlayerArms"/>, so the arms follow the reach.
    /// </remarks>
    [DefaultExecutionOrder(50)]
    public class HandInteractionAssist : MonoBehaviour
    {
        [SerializeField, Tooltip("The hand model this assist moves.")]
        HandPoseDriver m_Hand;

        [SerializeField, Tooltip("Where the player pokes from, e.g. the poke interactor's Poke Point.")]
        Transform m_PokePoint;

        [SerializeField, Tooltip("Optional grab interactor: the hand leans toward what it hovers.")]
        NearFarInteractor m_GrabInteractor;

        [SerializeField, Tooltip("Trigger value: pulling it presses the locked-on button.")]
        InputActionReference m_Trigger;

        [Header("Buttons")]
        [SerializeField, Tooltip("How close the poke point must be to a button to lock on, in metres.")]
        float m_LockRadius = 0.14f;

        [SerializeField, Tooltip("How far the hand model may move from the controller, in metres.")]
        float m_MaxReach = 0.14f;

        [SerializeField, Tooltip("Gap kept between the fingertip and a locked-on button, in metres.")]
        float m_HoverGap = 0.025f;

        [SerializeField, Tooltip("Seconds a press takes, in and back out.")]
        float m_PressTime = 0.28f;

        [Header("Grabbing")]
        [SerializeField, Tooltip("Distance from the hand within which it leans toward a grabbable object, in metres.")]
        float m_GrabLeanRange = 0.32f;

        [SerializeField, Range(0f, 1f), Tooltip("How far the hand leans onto the grip of a hovered object.")]
        float m_GrabLean = 1f;

        readonly Collider[] m_Hits = new Collider[16];
        IPokeButton m_Target;
        float m_Weight;
        float m_PressT = -1f; // -1 idle, else 0..1 through a press
        bool m_Pressed;
        bool m_TriggerWasDown;
        bool m_PushArmed;

        /// <summary>The button the hand is locked onto, if any.</summary>
        public IPokeButton target => m_Target;

        void OnEnable()
        {
            if (m_Trigger != null && m_Trigger.action != null && !m_Trigger.action.enabled)
                m_Trigger.action.Enable();
        }

        void LateUpdate()
        {
            if (m_Hand == null || m_PokePoint == null)
                return;

            var holding = m_Hand.isHolding;
            UpdateTarget(holding);

            var k = 1f - Mathf.Exp(-14f * Time.deltaTime);
            m_Weight = Mathf.Lerp(m_Weight, m_Target != null ? 1f : 0f, k);
            if (m_Target == null && m_Weight < 0.01f)
                m_Weight = 0f;

            UpdatePress();
            UpdateGrabLean(holding);

            if (m_Target != null && m_Weight > 0f)
                Reach();
        }

        void UpdateTarget(bool holding)
        {
            if (holding)
            {
                m_Target = null;
                m_PressT = -1f;
                return;
            }

            // Keep the current button while a press plays, and a little beyond the lock radius.
            if (m_PressT >= 0f && m_Target != null)
                return;

            var origin = m_PokePoint.position;
            IPokeButton best = null;
            var bestDistance = float.MaxValue;
            var count = Physics.OverlapSphereNonAlloc(origin, m_LockRadius * 1.3f, m_Hits, ~0, QueryTriggerInteraction.Collide);
            for (var i = 0; i < count; i++)
            {
                var button = m_Hits[i].GetComponentInParent<IPokeButton>();
                if (button == null || !(button is Behaviour behaviour) || !behaviour.isActiveAndEnabled)
                    continue;

                var offset = origin - button.pressPoint;
                if (Vector3.Dot(offset, button.pressNormal) < -0.03f)
                    continue; // behind the button

                var distance = offset.magnitude;
                var limit = button == m_Target ? m_LockRadius * 1.3f : m_LockRadius;
                if (distance > limit)
                    continue;

                // Small bias toward the current target so neighbouring keys don't flicker.
                if (button == m_Target)
                    distance -= 0.015f;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = button;
                }
            }

            if (best != m_Target)
                m_PushArmed = false;
            m_Target = best;
        }

        void UpdatePress()
        {
            var trigger = m_Trigger != null && m_Trigger.action != null ? m_Trigger.action.ReadValue<float>() : 0f;
            var triggerDown = trigger > 0.6f;
            var triggerPressed = triggerDown && !m_TriggerWasDown;
            m_TriggerWasDown = trigger > 0.35f && (m_TriggerWasDown || triggerDown);

            if (m_Target != null && m_PressT < 0f)
            {
                // Pushing the controller toward the button also presses it, once it has been backed off from.
                var depth = Vector3.Dot(m_PokePoint.position - m_Target.pressPoint, m_Target.pressNormal);
                var pushed = depth < 0.008f;
                if (depth > 0.03f)
                    m_PushArmed = true;

                if (m_Weight > 0.6f && (triggerPressed || (pushed && m_PushArmed)))
                {
                    m_PressT = 0f;
                    m_Pressed = false;
                    m_PushArmed = false;
                }
            }

            if (m_PressT < 0f)
                return;

            m_PressT += Time.deltaTime / Mathf.Max(0.05f, m_PressTime);
            if (!m_Pressed && m_PressT >= 0.4f)
            {
                m_Pressed = true;
                m_Target?.Press();
            }
            if (m_PressT >= 1f)
                m_PressT = -1f;
        }

        /// <summary>How far in front of the button the fingertip sits: the hover gap, pushed through during a press.</summary>
        float TipGap()
        {
            var depth = Vector3.Dot(m_PokePoint.position - m_Target.pressPoint, m_Target.pressNormal);
            var gap = Mathf.Clamp(depth, 0f, m_HoverGap);
            if (m_PressT >= 0f)
            {
                // In quickly to just past the face, then ease back out.
                var t = m_PressT < 0.4f ? m_PressT / 0.4f : 1f - (m_PressT - 0.4f) / 0.6f;
                t = Mathf.SmoothStep(0f, 1f, t);
                gap = Mathf.Lerp(gap, -0.004f, t);
            }
            return gap;
        }

        void Reach()
        {
            var hand = m_Hand.transform;
            m_Hand.SetFingerOverride(0.7f, 0f, 1f, m_Weight);

            // Turn so the index finger points into the button.
            var normal = m_Target.pressNormal;
            var turn = Quaternion.FromToRotation(m_Hand.IndexDirection(), -normal);
            hand.rotation = Quaternion.Slerp(Quaternion.identity, turn, m_Weight * 0.85f) * hand.rotation;

            // Then move the fingertip onto the button, never too far from the controller.
            var desired = m_Target.pressPoint + normal * TipGap();
            var offset = (desired - m_Hand.IndexTip()) * m_Weight;
            hand.position += Vector3.ClampMagnitude(offset, m_MaxReach);
        }

        void UpdateGrabLean(bool holding)
        {
            if (m_GrabInteractor == null)
                return;

            // Look for grabbable objects around the hand ourselves: the grab interactor only hovers things
            // that are already almost in the hand, which left nothing to reach for.
            GripPose best = null;
            var bestDistance = m_GrabLeanRange;
            if (!holding && m_Target == null && m_GrabInteractor.isActiveAndEnabled && m_Hand.gripFrame != null)
            {
                var from = m_Hand.transform.parent != null ? m_Hand.transform.parent.position : m_Hand.gripFrame.position;
                var count = Physics.OverlapSphereNonAlloc(from, m_GrabLeanRange, m_Hits, ~0, QueryTriggerInteraction.Ignore);
                for (var i = 0; i < count; i++)
                {
                    var grab = m_Hits[i].GetComponentInParent<XRGrabInteractable>();
                    if (grab == null || !grab.isActiveAndEnabled || grab.isSelected)
                        continue;
                    var pose = grab.GetComponentInChildren<GripPose>();
                    if (pose == null || pose.gripPoint == null)
                        continue;
                    var distance = Vector3.Distance(from, pose.gripPoint.position);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = pose;
                    }
                }
            }

            if (best != null)
            {
                // Full reach when close, fading out toward the edge of the range.
                var closeness = Mathf.InverseLerp(m_GrabLeanRange, m_GrabLeanRange * 0.4f, bestDistance);
                m_Hand.SetHoverPose(best, m_GrabLean * Mathf.SmoothStep(0f, 1f, closeness));
            }
            else
                m_Hand.SetHoverPose(null, 0f);
        }
    }
}
