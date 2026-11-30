using UnityEngine;

public class Heartbeat : MonoBehaviour
{
    //=========================================================
    // HEARTBEAT CONFIGURATION
    //=========================================================

    //---------------------------------------------------------
    // Current heartbeat rate in Beats Per Minute (BPM).
    // This value is dynamically updated based on the
    // AI predicted severity.
    //
    // NOTE: This is a severity-level indicator
    // (72 / 90 / 110 / 140), not the patient's measured
    // heart rate. It controls animation speed only.
    //---------------------------------------------------------
    [Header("Heart Rate")]
    public float bpm = 72f;

    //=========================================================
    // CONTRACTION SHAPE
    //=========================================================

    //---------------------------------------------------------
    // The heart model is a static mesh (no bones, blend
    // shapes or animation clips), so the beat is a restrained
    // contraction of the whole model around its centre:
    //
    //   atrial contraction  → small squeeze
    //   ventricular systole → main squeeze, short hold
    //   relaxation          → smooth return to rest
    //   diastole            → rest until the next beat
    //
    // Depths are fractions of the resting size. The squeeze
    // is slightly stronger across the heart than along its
    // long (vertical) axis.
    //---------------------------------------------------------
    [Header("Contraction")]
    [Range(0f, 0.15f)] public float contractionDepth = 0.045f;
    [Range(0f, 0.10f)] public float atrialDepth = 0.015f;
    [Range(0f, 1.5f)] public float longAxisRatio = 0.6f;

    // Phase points within one beat (0..1)
    const float ATRIAL_START = 0.00f;
    const float ATRIAL_PEAK = 0.06f;
    const float ATRIAL_END = 0.14f;
    const float SYSTOLE_START = 0.14f;
    const float SYSTOLE_PEAK = 0.30f;
    const float SYSTOLE_HOLD = 0.36f;
    const float RELAXATION_END = 0.62f;

    // Sound points within one beat (0..1)
    const float LUB_PHASE = SYSTOLE_START;

    //---------------------------------------------------------
    // Kept so existing scenes and scripts that set these
    // values still load and compile. Not used by the current
    // contraction curve.
    //---------------------------------------------------------
    [Header("Legacy (not used by the animation)")]
    public float firstBeatScale = 1.12f;   // Lub
    public float secondBeatScale = 1.06f;  // Dub
    public float beatDuration = 0.08f;
    public float gapBetweenBeats = 0.12f;

    //=========================================================
    // MONITORING CONFIRMATION
    //=========================================================

    //---------------------------------------------------------
    // DashboardManager refreshes about once per second and
    // calls ResumeHeart() / StopHeart() / SetHeartRate() only
    // after successful API responses. If those calls stop
    // arriving for longer than this many seconds (failed or
    // stalled requests), monitoring and prediction are no
    // longer treated as confirmed and the heart rests.
    //---------------------------------------------------------
    [Header("Monitoring Confirmation")]
    public float confirmationTimeout = 3f;

    // One clip per AI severity. Each assigned clip should contain one
    // complete heartbeat sound and is played once per animated beat.
    [Header("Audio by AI Severity (4 clips total)")]
    public AudioClip normalConditionClip;
    public AudioClip mildConditionClip;
    public AudioClip moderateConditionClip;
    public AudioClip criticalConditionClip;
    private AudioSource heartbeatAudio;
    private AudioClip currentConditionClip;

    //---------------------------------------------------------
    // Stores the original scale of the heart model.
    //---------------------------------------------------------
    private Vector3 originalScale;
    private bool scaleCaptured = false;

    //=========================================================
    // HEARTBEAT STATE (kept separate)
    //=========================================================

    //---------------------------------------------------------
    // isPaused         : Explicit pause. Set by StopHeart(),
    //                    cleared by ResumeHeart(). Starts paused.
    //
    // lastStatusTime   : When the existing monitoring logic last
    //                    reported publisher status through
    //                    ResumeHeart() or StopHeart().
    //
    // lastRateTime     : When the existing prediction logic last
    //                    delivered a rate through SetHeartRate().
    //
    // displayHold      : Set by the dashboard display while data
    //                    is unavailable. It can only hold the
    //                    heart; it can never resume it.
    //
    // bpm (above)      : Speed only.
    //
    // phase            : Position within the current beat (0..1).
    //---------------------------------------------------------
    private bool isPaused = true;
    private float lastStatusTime = float.NegativeInfinity;
    private float lastRateTime = float.NegativeInfinity;
    private bool displayHold = false;

    private float phase = 0f;
    private bool beating = false;

    //=========================================================
    // READ-ONLY MONITORING STATE (for dashboard display)
    //=========================================================

    //---------------------------------------------------------
    // True once the existing monitoring logic has reported
    // publisher status at least once.
    //---------------------------------------------------------
    public bool HasStatusReport
    {
        get { return !float.IsNegativeInfinity(lastStatusTime); }
    }

    //---------------------------------------------------------
    // True while publisher status reports keep arriving.
    //---------------------------------------------------------
    public bool IsStatusFresh
    {
        get { return Time.unscaledTime - lastStatusTime <= confirmationTimeout; }
    }

    //---------------------------------------------------------
    // True only when the latest fresh report from the
    // existing monitoring logic was "running".
    //---------------------------------------------------------
    public bool IsMonitoringConfirmed
    {
        get { return !isPaused && IsStatusFresh; }
    }

    //---------------------------------------------------------
    // True only when the latest fresh report from the
    // existing monitoring logic was a stop.
    //---------------------------------------------------------
    public bool IsStopReported
    {
        get { return isPaused && HasStatusReport && IsStatusFresh; }
    }

    //---------------------------------------------------------
    // True while AI predictions keep arriving.
    //---------------------------------------------------------
    public bool HasFreshPrediction
    {
        get { return Time.unscaledTime - lastRateTime <= confirmationTimeout; }
    }

    //=========================================================
    // HEART CONTROL METHODS
    //=========================================================

    //---------------------------------------------------------
    // Updates the heartbeat speed dynamically.
    // Called by DashboardManager when the AI prediction
    // changes the patient's severity level.
    // Changes speed only; it never resumes a paused heart.
    // The current beat continues smoothly at the new speed.
    //---------------------------------------------------------
    public void SetHeartRate(float newBpm)
    {
        bpm = newBpm;
        lastRateTime = Time.unscaledTime;
    }

    public void SetConditionAudio(string severity)
    {
        AudioClip selectedClip = null;
        if (string.IsNullOrWhiteSpace(severity))
        {
            selectedClip = null;
        }
        else switch (severity.Trim().ToLowerInvariant())
        {
            case "normal": selectedClip = normalConditionClip; break;
            case "mild": selectedClip = mildConditionClip; break;
            case "moderate": selectedClip = moderateConditionClip; break;
            case "critical": selectedClip = criticalConditionClip; break;
        }

        if (currentConditionClip == selectedClip)
            return;

        currentConditionClip = selectedClip;

        // Stop the previous condition's sound immediately. The new clip is
        // selected for the next LUB phase so it stays aligned with the beat.
        StopBeatSound();
    }

    //---------------------------------------------------------
    // Stops the heartbeat immediately: silences the sound
    // and restores the original scale.
    // Triggered when the publisher is paused or stopped.
    //---------------------------------------------------------
    public void StopHeart()
    {
        isPaused = true;
        lastStatusTime = Time.unscaledTime;

        Rest();
    }

    //---------------------------------------------------------
    // Records that the existing monitoring logic reported
    // "running". The heart still beats only while these
    // reports and AI predictions keep arriving and the
    // display is not holding it.
    //---------------------------------------------------------
    public void ResumeHeart()
    {
        isPaused = false;
        lastStatusTime = Time.unscaledTime;
    }

    //---------------------------------------------------------
    // Holds the heart while the dashboard has no valid data.
    // Releasing the hold does not resume a paused heart.
    //---------------------------------------------------------
    public void SetDisplayHold(bool hold)
    {
        displayHold = hold;

        if (hold)
            Rest();
    }

    //---------------------------------------------------------
    // The heart beats only when monitoring is confirmed
    // running, a prediction is current, the display is not
    // holding it and the speed is valid.
    //---------------------------------------------------------
    bool CanBeat()
    {
        return IsMonitoringConfirmed && HasFreshPrediction &&
               !displayHold && bpm > 0;
    }

    //=========================================================
    // UNITY LIFECYCLE
    //=========================================================

    //---------------------------------------------------------
    // Stores the original scale before any animation runs.
    //---------------------------------------------------------
    void Awake()
    {
        originalScale = transform.localScale;
        scaleCaptured = true;

        // MainVR assigns the heartbeat clips but has no AudioSource reference.
        // Create a 2D source so the beat is routed to the headset speakers and
        // is not lost through 3D distance attenuation from the heart model.
        if (heartbeatAudio == null)
        {
            heartbeatAudio = GetComponent<AudioSource>();
            if (heartbeatAudio == null)
                heartbeatAudio = gameObject.AddComponent<AudioSource>();

            heartbeatAudio.spatialBlend = 0f;
            heartbeatAudio.volume = 1f;
        }

        heartbeatAudio.playOnAwake = false;
        heartbeatAudio.loop = false;
        heartbeatAudio.mute = false;
    }

    //---------------------------------------------------------
    // Ensures the heartbeat sound can only be played by
    // the beat itself: no looping, and any sound started
    // by "Play On Awake" is stopped.
    //---------------------------------------------------------
    void Start()
    {
        if (heartbeatAudio != null)
        {
            heartbeatAudio.loop = false;
            heartbeatAudio.Stop();
        }
    }

    //---------------------------------------------------------
    // Stops the sound and restores the heart.
    //---------------------------------------------------------
    void OnDisable()
    {
        Rest();
    }

    //=========================================================
    // HEARTBEAT ANIMATION
    //=========================================================

    //---------------------------------------------------------
    // Advances one continuous beat curve per frame. The scale
    // is always computed from the phase (never from the
    // previous frame), so there are no step jumps, and a
    // BPM change only alters the speed of the curve.
    //---------------------------------------------------------
    void Update()
    {
        if (!CanBeat())
        {
            if (beating)
                Rest();

            return;
        }

        beating = true;

        float previous = phase;
        phase += Time.deltaTime * bpm / 60f;

        if (phase >= 1f)
            phase -= Mathf.Floor(phase);

        if (Crossed(previous, phase, LUB_PHASE) && currentConditionClip != null)
            PlayBeatSound(currentConditionClip);

        float squeeze =
            atrialDepth * Bump(phase, ATRIAL_START, ATRIAL_PEAK, ATRIAL_END) +
            contractionDepth * Plateau(phase, SYSTOLE_START, SYSTOLE_PEAK, SYSTOLE_HOLD, RELAXATION_END);

        float radial = 1f - squeeze;
        float axial = 1f - squeeze * longAxisRatio;

        transform.localScale = Vector3.Scale(originalScale, new Vector3(radial, axial, radial));
    }

    //---------------------------------------------------------
    // Ends the current beat: silence, resting scale, and the
    // next beat starts from the beginning of the cycle.
    //---------------------------------------------------------
    void Rest()
    {
        beating = false;
        phase = 0f;

        StopBeatSound();
        RestoreScale();
    }

    //---------------------------------------------------------
    // Rises smoothly from start to peak, falls back by end.
    //---------------------------------------------------------
    static float Bump(float t, float start, float peak, float end)
    {
        if (t <= start || t >= end)
            return 0f;

        return t < peak
            ? Smoother((t - start) / (peak - start))
            : 1f - Smoother((t - peak) / (end - peak));
    }

    //---------------------------------------------------------
    // Rises, holds, then relaxes smoothly.
    //---------------------------------------------------------
    static float Plateau(float t, float start, float peak, float hold, float end)
    {
        if (t <= start || t >= end)
            return 0f;

        if (t < peak)
            return Smoother((t - start) / (peak - start));

        if (t < hold)
            return 1f;

        return 1f - Smoother((t - hold) / (end - hold));
    }

    //---------------------------------------------------------
    // Smootherstep: zero velocity and acceleration at both
    // ends, so contraction and relaxation start gently.
    //---------------------------------------------------------
    static float Smoother(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * x * (x * (x * 6f - 15f) + 10f);
    }

    //---------------------------------------------------------
    // True when the phase passed the mark this frame
    // (including across the end of a beat).
    //---------------------------------------------------------
    static bool Crossed(float previous, float current, float mark)
    {
        return previous <= current
            ? previous < mark && current >= mark
            : previous < mark || current >= mark;
    }

    //---------------------------------------------------------
    // Returns the heart to its original scale.
    // Skipped if the scale has not been captured yet
    // (object never activated), so it can never be zeroed.
    //---------------------------------------------------------
    void RestoreScale()
    {
        if (scaleCaptured)
            transform.localScale = originalScale;
    }

    //=========================================================
    // HEARTBEAT AUDIO
    //=========================================================

    //---------------------------------------------------------
    // Restarts the clip on the single AudioSource.
    // Does nothing if no source or clip is assigned.
    //---------------------------------------------------------
    void PlayBeatSound(AudioClip clip)
    {
        if (heartbeatAudio == null || clip == null)
            return;

        heartbeatAudio.clip = clip;
        heartbeatAudio.Play();
    }

    //---------------------------------------------------------
    // Silences the heartbeat immediately.
    //---------------------------------------------------------
    void StopBeatSound()
    {
        if (heartbeatAudio != null)
            heartbeatAudio.Stop();
    }
}
