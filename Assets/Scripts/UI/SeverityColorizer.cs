using TMPro;
using UnityEngine;
using UnityEngine.UI;

//---------------------------------------------------------
// Display-only colouring of the AI prediction values.
//
// Reads the values written by DashboardManager and never
// changes them. Recognised levels (ignoring letter case
// and surrounding spaces):
//
// NORMAL   = green
// MILD     = yellow
// MODERATE = orange
// CRITICAL = red
//
// Empty, missing, unknown, unrecognised or stale values
// show "Prediction unavailable" on neutral grey and are
// never treated as CRITICAL.
//---------------------------------------------------------
public class SeverityColorizer : MonoBehaviour
{
    public enum Level { Unknown, Normal, Mild, Moderate, Critical }

    //=========================================================
    // APPROVED COLOURS
    //=========================================================

    static readonly Color NormalColor   = new Color32(0x2E, 0xCC, 0x71, 0xFF);
    static readonly Color MildColor     = new Color32(0xF1, 0xC4, 0x0F, 0xFF);
    static readonly Color ModerateColor = new Color32(0xE6, 0x7E, 0x22, 0xFF);
    static readonly Color CriticalColor = new Color32(0xE7, 0x4C, 0x3C, 0xFF);
    static readonly Color UnknownColor  = new Color32(0x6B, 0x72, 0x80, 0xFF);

    static readonly Color DarkText  = new Color32(0x10, 0x14, 0x1A, 0xFF);
    static readonly Color LightText = Color.white;

    const string UNAVAILABLE_TEXT = "Prediction unavailable";

    //=========================================================
    // UI REFERENCES
    //=========================================================

    [Header("Severity (existing objects)")]
    public GameObject severityRow;
    public TMP_Text severityText;
    public Image severityChip;

    [Header("Condition (existing objects)")]
    public GameObject conditionRow;
    public TMP_Text conditionText;
    public Image conditionChip;

    [Header("Prediction Banner")]
    public Image bannerBackground;
    public TMP_Text bannerText;

    //---------------------------------------------------------
    // Optional. Used only to detect that AI predictions have
    // stopped arriving (stalled requests). Read only.
    //---------------------------------------------------------
    [Header("Prediction Freshness (optional)")]
    public Heartbeat heart;

    void Start()
    {
        if (severityRow == null || severityText == null ||
            conditionRow == null || conditionText == null)
        {
            Debug.LogWarning("SeverityColorizer: references are not fully assigned.", this);
        }
    }

    //---------------------------------------------------------
    // Runs after DashboardManager has updated the values.
    //---------------------------------------------------------
    void LateUpdate()
    {
        bool fresh = heart == null || heart.HasFreshPrediction;

        Level severity = ReadLevel(severityRow, severityText, fresh);
        ApplyChip(severityChip, severityText, severity);

        Level condition = ReadLevel(conditionRow, conditionText, fresh);
        ApplyChip(conditionChip, conditionText, condition);

        UpdateBanner(severity);
    }

    //---------------------------------------------------------
    // A level counts only when DashboardManager is showing
    // the row, the prediction is current and the value is
    // one of the four recognised levels.
    //---------------------------------------------------------
    static Level ReadLevel(GameObject row, TMP_Text text, bool fresh)
    {
        if (!fresh || row == null || !row.activeSelf || text == null)
            return Level.Unknown;

        return ParseLevel(text.text);
    }

    void ApplyChip(Image chip, TMP_Text text, Level level)
    {
        if (chip != null)
            chip.color = LevelColor(level);

        if (text != null)
            text.color = level == Level.Unknown ? LightText : DarkText;
    }

    //---------------------------------------------------------
    // Shows the recognised level, or "Prediction
    // unavailable" on neutral grey.
    //---------------------------------------------------------
    void UpdateBanner(Level severity)
    {
        if (bannerBackground != null)
            bannerBackground.color = LevelColor(severity);

        if (bannerText == null)
            return;

        string message = LevelLabel(severity);

        if (bannerText.text != message)
            bannerText.text = message;

        bannerText.color = severity == Level.Unknown ? LightText : DarkText;
    }

    //=========================================================
    // SHARED HELPERS (also used by DashboardStatusBar)
    //=========================================================

    public static Color LevelColor(Level level)
    {
        switch (level)
        {
            case Level.Normal:   return NormalColor;
            case Level.Mild:     return MildColor;
            case Level.Moderate: return ModerateColor;
            case Level.Critical: return CriticalColor;
            default:             return UnknownColor;
        }
    }

    public static string LevelLabel(Level level)
    {
        switch (level)
        {
            case Level.Normal:   return "NORMAL";
            case Level.Mild:     return "MILD";
            case Level.Moderate: return "MODERATE";
            case Level.Critical: return "CRITICAL";
            default:             return UNAVAILABLE_TEXT;
        }
    }

    //---------------------------------------------------------
    // Anything other than the four recognised levels
    // returns Unknown.
    //---------------------------------------------------------
    public static Level ParseLevel(string value)
    {
        if (TextEquals(value, "normal"))   return Level.Normal;
        if (TextEquals(value, "mild"))     return Level.Mild;
        if (TextEquals(value, "moderate")) return Level.Moderate;
        if (TextEquals(value, "critical")) return Level.Critical;
        return Level.Unknown;
    }

    //---------------------------------------------------------
    // Compares ignoring surrounding spaces and letter case,
    // without allocating memory every frame.
    //---------------------------------------------------------
    public static bool TextEquals(string value, string expected)
    {
        if (value == null)
            return false;

        int start = 0;
        int end = value.Length - 1;

        while (start <= end && char.IsWhiteSpace(value[start])) start++;
        while (end >= start && char.IsWhiteSpace(value[end])) end--;

        int length = end - start + 1;

        return length == expected.Length &&
               string.Compare(value, start, expected, 0, length,
                              System.StringComparison.OrdinalIgnoreCase) == 0;
    }
}
