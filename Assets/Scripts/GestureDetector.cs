using UnityEngine;
using UnityEngine.XR.Hands;

/// <summary>
/// Detects thumbs-up and open-palm gestures from Quest hand joints supplied by
/// Unity XR Hands through Meta Quest's OpenXR hand-tracking feature.
/// </summary>
public class GestureDetector : MonoBehaviour
{
    public PublisherApi api;
    public VoiceCommandAdapter commandAdapter;

    private XRHandSubsystem handSubsystem;
    private string previousGesture = "";
    private string lastFiredGesture = "";
    private int stableFrameCount;
    private float nextSubsystemLookupTime;
    private float lastCommandTime = -10f;
    private bool warnedNoHandSubsystem;
    private bool loggedHandTrackingReady;
    private bool warnedNoTrackedHands;

    private const int REQUIRED_FRAMES = 8;
    private const float EXTENSION_MARGIN_METERS = 0.018f;
    private const float COMMAND_COOLDOWN_SECONDS = 1f;

    private void Update()
    {
        if (handSubsystem == null || !handSubsystem.running)
        {
            if (Time.unscaledTime >= nextSubsystemLookupTime)
            {
                handSubsystem = FindRunningHandSubsystem();
                nextSubsystemLookupTime = Time.unscaledTime + 2f;
                if (handSubsystem == null && !warnedNoHandSubsystem)
                {
                    Debug.LogWarning("Quest hand tracking is not running. Enable hand tracking in the headset and verify the OpenXR Hand Tracking feature is enabled.");
                    warnedNoHandSubsystem = true;
                }
                else if (handSubsystem != null)
                {
                    warnedNoHandSubsystem = false;
                    Debug.Log("OpenXR hand tracking subsystem is running.");
                }
            }

            return;
        }

        XRHand left = handSubsystem.leftHand;
        XRHand right = handSubsystem.rightHand;
        bool leftTracked = left.isTracked;
        bool rightTracked = right.isTracked;

        if (!leftTracked && !rightTracked)
        {
            if (!warnedNoTrackedHands)
            {
                Debug.LogWarning("OpenXR hand tracking is enabled, but no hands are currently tracked. Enable Hand Tracking in Quest settings and hold a hand in view.");
                warnedNoTrackedHands = true;
            }
            loggedHandTrackingReady = false;
            ResetStability();
            return;
        }

        warnedNoTrackedHands = false;
        if (!loggedHandTrackingReady)
        {
            Debug.Log("OpenXR is receiving tracked hand joints.");
            loggedHandTrackingReady = true;
        }

        // Prefer the right hand when both are visible, but allow left-handed use.
        XRHand hand = rightTracked ? right : left;
        string gesture = Classify(hand);
        if (string.IsNullOrEmpty(gesture))
        {
            ResetStability();
            return;
        }

        if (gesture == previousGesture)
            stableFrameCount++;
        else
        {
            previousGesture = gesture;
            stableFrameCount = 1;
        }

        if (stableFrameCount < REQUIRED_FRAMES || gesture == lastFiredGesture ||
            Time.unscaledTime - lastCommandTime < COMMAND_COOLDOWN_SECONDS)
            return;

        stableFrameCount = 0;
        lastCommandTime = Time.unscaledTime;
        lastFiredGesture = gesture;
        Debug.Log("Quest hand gesture confirmed: " + gesture);

        if (commandAdapter == null)
            commandAdapter = FindFirstObjectByType<VoiceCommandAdapter>();
        if (commandAdapter == null)
        {
            Debug.LogError("Hand gesture was detected, but no VoiceCommandAdapter is available.");
            return;
        }

        commandAdapter.HandleVoiceCommand(gesture == "OPEN_PALM" ? "stop" : "go");
    }

    private static XRHandSubsystem FindRunningHandSubsystem()
    {
        var subsystems = new System.Collections.Generic.List<XRHandSubsystem>();
        SubsystemManager.GetSubsystems(subsystems);
        foreach (XRHandSubsystem subsystem in subsystems)
        {
            if (subsystem != null && subsystem.running)
                return subsystem;
        }

        return null;
    }

    private static string Classify(XRHand hand)
    {
        Vector3 wrist;
        Vector3 thumbTip;
        Vector3 thumbProximal;
        Vector3 indexBase;

        if (!TryGetPosition(hand, XRHandJointID.Wrist, out wrist) ||
            !TryGetPosition(hand, XRHandJointID.ThumbTip, out thumbTip) ||
            !TryGetPosition(hand, XRHandJointID.ThumbProximal, out thumbProximal) ||
            !TryGetPosition(hand, XRHandJointID.IndexMetacarpal, out indexBase))
            return "";

        bool thumbExtended = Vector3.Distance(thumbTip, indexBase) >
                             Vector3.Distance(thumbProximal, indexBase) + EXTENSION_MARGIN_METERS;
        bool thumbPointsUp = thumbTip.y > wrist.y + 0.04f;
        bool indexExtended = IsFingerExtended(hand, XRHandJointID.IndexProximal, XRHandJointID.IndexIntermediate, XRHandJointID.IndexTip);
        bool middleExtended = IsFingerExtended(hand, XRHandJointID.MiddleProximal, XRHandJointID.MiddleIntermediate, XRHandJointID.MiddleTip);
        bool ringExtended = IsFingerExtended(hand, XRHandJointID.RingProximal, XRHandJointID.RingIntermediate, XRHandJointID.RingTip);
        bool littleExtended = IsFingerExtended(hand, XRHandJointID.LittleProximal, XRHandJointID.LittleIntermediate, XRHandJointID.LittleTip);

        if (thumbExtended && indexExtended && middleExtended && ringExtended && littleExtended)
            return "OPEN_PALM";

        if (thumbExtended && thumbPointsUp && !indexExtended && !middleExtended && !ringExtended && !littleExtended)
            return "THUMBS_UP";

        return "";
    }

    private static bool IsFingerExtended(XRHand hand, XRHandJointID proximalId, XRHandJointID intermediateId, XRHandJointID tipId)
    {
        Vector3 proximal;
        Vector3 intermediate;
        Vector3 tip;
        if (!TryGetPosition(hand, proximalId, out proximal) ||
            !TryGetPosition(hand, intermediateId, out intermediate) ||
            !TryGetPosition(hand, tipId, out tip))
            return false;

        Vector3 firstSegment = (intermediate - proximal).normalized;
        Vector3 secondSegment = (tip - intermediate).normalized;
        bool fingerIsStraight = Vector3.Dot(firstSegment, secondSegment) > 0.55f;
        bool tipExtendsPastProximal = Vector3.Distance(tip, proximal) > 0.045f;
        return fingerIsStraight && tipExtendsPastProximal;
    }

    private static bool TryGetPosition(XRHand hand, XRHandJointID jointId, out Vector3 position)
    {
        Pose pose;
        if (hand.GetJoint(jointId).TryGetPose(out pose))
        {
            position = pose.position;
            return true;
        }

        position = Vector3.zero;
        return false;
    }

    private void ResetStability()
    {
        previousGesture = "";
        stableFrameCount = 0;
        lastFiredGesture = "";
    }
}
