using TMPro;
using UnityEngine;
using UnityEngine.UI;

//---------------------------------------------------------
// Display-only monitoring status bar.
//
// Monitoring is treated as running ONLY when the existing
// DashboardManager logic has confirmed it through its own
// calls to Heartbeat (ResumeHeart after a successful
// "running" response, kept fresh every refresh).
//
// Displayed text is used only to be more cautious
// (e.g. "Disconnected", "--"); text can never make the
// dashboard report LIVE or release the heart.
//
// This script makes no network calls, stores no monitoring
// state of its own and never calls ResumeHeart(),
// StopHeart() or SetHeartRate().
//---------------------------------------------------------
public class DashboardStatusBar : MonoBehaviour
{
    //=========================================================
    // APPROVED STATUS COLOURS (separate from severity)
    //=========================================================

    static readonly Color RunningColor     = new Color32(0x3B, 0xA7, 0xFF, 0xFF);
    static readonly Color StoppedColor     = new Color32(0x8A, 0x93, 0x9E, 0xFF);
    static readonly Color UnavailableColor = new Color32(0x3A, 0x40, 0x48, 0xFF);

    static readonly Color DarkText = new Color32(0x10, 0x14, 0x1A, 0xFF);

    //=========================================================
    // REFERENCES
    //=========================================================

    [Header("Existing Dashboard Values (read only)")]
    public TMP_Text publisherText;
    public TMP_Text heartRateText;
    public GameObject severityRow;
    public TMP_Text severityText;

    [Header("Heart (monitoring confirmation source)")]
    public Heartbeat heart;

    [Header("Status Bar")]
    public Image statusBackground;
    public Image statusDot;
    public TMP_Text statusLabel;

    private bool holdApplied;
    private bool hasAppliedHold = false;
    private bool warnedMissingHeart = false;

    //---------------------------------------------------------
    // Runs after DashboardManager has updated the values.
    //---------------------------------------------------------
    void LateUpdate()
    {
        string label;
        Color color;
        bool hold;

        EvaluateState(out label, out color, out hold);

        bool lightText = color == UnavailableColor;
        Color textColor = lightText ? Color.white : DarkText;

        if (statusBackground != null)
            statusBackground.color = color;

        if (statusDot != null)
            statusDot.color = textColor;

        if (statusLabel != null)
        {
            if (statusLabel.text != label)
                statusLabel.text = label;

            statusLabel.color = textColor;
        }

        if (heart == null)
        {
            if (!warnedMissingHeart)
            {
                Debug.LogWarning("DashboardStatusBar: Heart is not assigned.", this);
                warnedMissingHeart = true;
            }
            return;
        }

        if (!hasAppliedHold || hold != holdApplied)
        {
            heart.SetDisplayHold(hold);
            holdApplied = hold;
            hasAppliedHold = true;
        }
    }

    //---------------------------------------------------------
    // Determines the status. Everything except
    // LIVE MONITORING holds the heart.
    //---------------------------------------------------------
    void EvaluateState(out string label, out Color color, out bool hold)
    {
        hold = true;
        color = UnavailableColor;

        //-------------------------------------------------
        // Without the confirmation source nothing can be
        // confirmed.
        //-------------------------------------------------
        if (heart == null)
        {
            label = "STATUS UNAVAILABLE";
            return;
        }

        //-------------------------------------------------
        // Existing failure output of DashboardManager
        // (publisher status request failed).
        //-------------------------------------------------
        if (publisherText != null &&
            SeverityColorizer.TextEquals(publisherText.text, "Disconnected"))
        {
            label = "BACKEND DISCONNECTED";
            return;
        }

        //-------------------------------------------------
        // Publisher status as confirmed by the existing
        // monitoring logic.
        //-------------------------------------------------
        if (!heart.HasStatusReport)
        {
            label = "CONNECTING...";
            return;
        }

        if (!heart.IsStatusFresh)
        {
            label = "MONITORING STATUS UNAVAILABLE";
            return;
        }

        if (heart.IsStopReported)
        {
            label = "MONITORING STOPPED";
            color = StoppedColor;
            return;
        }

        if (!heart.IsMonitoringConfirmed)
        {
            label = "MONITORING STATUS UNAVAILABLE";
            return;
        }

        //-------------------------------------------------
        // Vitals: existing failure output is "--".
        //-------------------------------------------------
        if (heartRateText == null || IsMissing(heartRateText.text))
        {
            label = "VITALS UNAVAILABLE";
            return;
        }

        //-------------------------------------------------
        // AI prediction: must be current, shown by
        // DashboardManager and a recognised level.
        //-------------------------------------------------
        if (!heart.HasFreshPrediction ||
            severityRow == null || !severityRow.activeSelf ||
            severityText == null ||
            SeverityColorizer.ParseLevel(severityText.text) == SeverityColorizer.Level.Unknown)
        {
            label = "AI PREDICTION UNAVAILABLE";
            return;
        }

        label = "LIVE MONITORING";
        color = RunningColor;
        hold = false;
    }

    static bool IsMissing(string value)
    {
        return string.IsNullOrWhiteSpace(value) ||
               SeverityColorizer.TextEquals(value, "--");
    }
}
