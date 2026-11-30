using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

//---------------------------------------------------------
// Presentation layer for the Health Anomaly VR dashboard
// (futuristic medical HUD).
//
// The layout is built ONCE and saved in the scene (see
// Assets/Editor/DashboardHudInstaller.cs), so it is visible
// in Edit Mode and Play Mode. It:
//   • restyles the EXISTING panels, titles and AI rows,
//   • shows the existing vital values in large cards,
//   • adds a header with status pills, severity chips, a
//     severity banner, a scan frame and a control bar,
//   • stages the existing 3D heart (size, position,
//     holographic rings, base glow, rim light),
//   • attaches and wires SeverityColorizer and
//     DashboardStatusBar.
//
// In Play Mode it only mirrors the text DashboardManager
// already writes and refreshes the status pills; nothing
// is generated here. It never changes DashboardManager,
// its API requests, its data or its Inspector references.
//
// If a scene has no saved layout, the same layout is built
// temporarily when Play starts (not saved).
//---------------------------------------------------------
[DisallowMultipleComponent]
public class DashboardPresenter : MonoBehaviour
{
    //=========================================================
    // LAYOUT (canvas units: 1 unit = 1 mm)
    //=========================================================

    const float CANVAS_WIDTH = 2000f;
    const float CANVAS_HEIGHT = 1100f;
    const float CANVAS_SCALE = 0.001f;

    const float PANEL_WIDTH = 540f;
    const float PANEL_HEIGHT = 760f;
    const float PANEL_X = 680f;
    const float PANEL_Y = -10f;
    const float PANEL_YAW = 14f;
    const float PANEL_PADDING = 32f;

    const float HEADER_Y = 490f;
    const float FOOTER_Y = -492f;
    const float BANNER_Y = -330f;
    const float HEART_Y = 40f;

    //=========================================================
    // PALETTE (presentation only; severity and monitoring
    // colours live in SeverityColorizer / DashboardStatusBar)
    //=========================================================

    static readonly Color BackgroundColor = new Color32(0x04, 0x07, 0x0D, 0xFF);
    static readonly Color PanelColor      = new Color32(0x0A, 0x12, 0x20, 0xE0);
    static readonly Color CardColor       = new Color32(0x10, 0x1C, 0x2E, 0xF0);
    static readonly Color BorderColor     = new Color32(0x22, 0xD3, 0xEE, 0x55);
    static readonly Color CyanColor       = new Color32(0x22, 0xD3, 0xEE, 0xFF);
    static readonly Color TitleColor      = new Color32(0xE6, 0xF1, 0xFA, 0xFF);
    static readonly Color LabelColor      = new Color32(0x8F, 0xA3, 0xB8, 0xFF);
    static readonly Color MutedColor      = new Color32(0x5E, 0x6E, 0x80, 0xFF);
    static readonly Color ValueColor      = Color.white;
    static readonly Color NeutralColor    = new Color32(0x6B, 0x72, 0x80, 0xFF);
    static readonly Color TrackColor      = new Color32(0x1E, 0x2A, 0x3A, 0xFF);

    static readonly Color HeartRateAccent   = new Color32(0x22, 0xD3, 0xEE, 0xFF);
    static readonly Color OxygenAccent      = new Color32(0x3B, 0x82, 0xF6, 0xFF);
    static readonly Color TemperatureAccent = new Color32(0xA7, 0x8B, 0xFA, 0xFF);

    // Header service pills (separate from severity colours)
    static readonly Color OnlineColor     = new Color32(0x22, 0xD3, 0xEE, 0xFF);
    static readonly Color ConnectingColor = new Color32(0x5B, 0x6B, 0x82, 0xFF);
    static readonly Color OfflineColor    = new Color32(0x3A, 0x40, 0x48, 0xFF);
    static readonly Color OfflineAccent   = new Color32(0xE7, 0x4C, 0x3C, 0xFF);
    static readonly Color DarkText        = new Color32(0x06, 0x10, 0x1A, 0xFF);

    //=========================================================
    // SETTINGS
    //=========================================================

    [Header("Placement")]
    [Tooltip("Re-centre the dashboard in front of the camera when Play starts. Off keeps the saved scene position.")]
    public bool placeInFrontOfCamera = false;
    public float viewingDistance = 1.6f;
    public float verticalOffset = -0.1f;

    [Header("Heart Staging")]
    public float heartHeight = 0.46f;
    public float heartForwardOffset = 0.18f;

    //=========================================================
    // SAVED LAYOUT REFERENCES (assigned when the layout is
    // built; stored in the scene)
    //=========================================================

    // 1: original HUD. 2: readability pass, no Outline
    // effects, sensor condition lines on every vital card.
    const int LAYOUT_VERSION = 2;

    // Smallest text size (mm) used anywhere on the HUD.
    const float MIN_TEXT_SIZE = 20f;

    const string UNAVAILABLE = "Unavailable";

    [Header("Built HUD (assigned automatically)")]
    [SerializeField] private bool layoutBuilt = false;
    [SerializeField] private int layoutVersion = 0;
    [SerializeField] private VitalCard heartRateCard = new VitalCard();
    [SerializeField] private VitalCard oxygenCard = new VitalCard();
    [SerializeField] private VitalCard temperatureCard = new VitalCard();
    [SerializeField] private TMP_Text heartStatusValue;
    [SerializeField] private TMP_Text oxygenStatusValue;
    [SerializeField] private TMP_Text temperatureStatusValue;
    [SerializeField] private RectTransform confidenceBar;
    [SerializeField] private RectTransform confidenceFill;
    [SerializeField] private GameObject aiUnavailableNote;
    [SerializeField] private StatusPill monitoringPill = new StatusPill();
    [SerializeField] private StatusPill backendPill = new StatusPill();
    [SerializeField] private StatusPill aiPill = new StatusPill();
    [SerializeField] private StatusPill simulatorPill = new StatusPill();
    [SerializeField] private Image bannerBackground;
    [SerializeField] private TMP_Text bannerText;
    [SerializeField] private Transform hologram;
    [SerializeField] private Transform tiltedRing;
    [SerializeField] private Transform rimLight;
    [SerializeField] private Button startButton;
    [SerializeField] private Button stopButton;

    public bool LayoutBuilt { get { return layoutBuilt; } }
    public bool NeedsUpgrade { get { return layoutBuilt && layoutVersion < LAYOUT_VERSION; } }
    public Button StartButton { get { return startButton; } }
    public Button StopButton { get { return stopButton; } }

    //=========================================================
    // RUNTIME STATE
    //=========================================================

    private DashboardManager dashboard;
    private TMP_FontAsset font;
    private Sprite roundedSprite;
    private bool ready = false;

    // Marks a condition line that has not been shown yet.
    const string NOT_SHOWN = "\u0001";

    private string lastHeartStatus = NOT_SHOWN;
    private string lastOxygenStatus = NOT_SHOWN;
    private string lastTemperatureStatus = NOT_SHOWN;
    private string lastConfidence;
    private int backendState = -1;
    private int aiState = -1;

    //---------------------------------------------------------
    // One large vital-sign card mirroring an existing
    // DashboardManager text ("72 BPM" → "72" + "BPM").
    //---------------------------------------------------------
    [Serializable]
    public class VitalCard
    {
        public TMP_Text value;
        public TMP_Text unit;
        public string fallbackUnit;

        [NonSerialized] public TMP_Text source;
        [NonSerialized] public string lastSource;
    }

    [Serializable]
    public class StatusPill
    {
        public Image background;
        public Image dot;
        public TMP_Text label;
    }

    //=========================================================
    // FALLBACK INSTALLATION (scenes without a saved layout)
    //=========================================================

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;

        AttachToDashboards();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        AttachToDashboards();
    }

    //---------------------------------------------------------
    // Adds a presenter only where none is saved in the scene.
    //---------------------------------------------------------
    static void AttachToDashboards()
    {
        DashboardManager[] managers =
            FindObjectsByType<DashboardManager>(FindObjectsSortMode.None);

        foreach (DashboardManager manager in managers)
        {
            if (manager.GetComponent<DashboardPresenter>() == null)
                manager.gameObject.AddComponent<DashboardPresenter>();
        }
    }

    //=========================================================
    // UNITY LIFECYCLE (Play Mode)
    //=========================================================

    //---------------------------------------------------------
    // Runs before DashboardManager.Start() sends its first
    // request, so no placeholder is shown as data.
    //---------------------------------------------------------
    void Awake()
    {
        dashboard = GetComponent<DashboardManager>();

        if (!HasRequiredReferences())
        {
            Debug.LogWarning("DashboardPresenter: DashboardManager references missing; layout not applied.", this);
            enabled = false;
            return;
        }

        // Scenes without a saved (or current) layout get it
        // temporarily for this Play session.
        if (!layoutBuilt)
            BuildLayout(null, null, null, FindViewCamera());
        else if (layoutVersion < LAYOUT_VERSION)
            UpgradeLayout(null, FindViewCamera());

        SetPlaceholders();

        heartRateCard.source = dashboard.heartRateText;
        oxygenCard.source = dashboard.spo2Text;
        temperatureCard.source = dashboard.temperatureText;

        AttachDisplayScripts();
        WireButtonsAtRuntime();

        ready = true;
    }

    void Start()
    {
        if (!ready || !placeInFrontOfCamera)
            return;

        Camera view = FindViewCamera();

        if (view == null)
            return;

        PlaceCanvas(view);
        PositionHeart(view);
    }

    //---------------------------------------------------------
    // Mirrors existing values and refreshes header pills.
    // Text is only reassigned when the source text changes.
    //---------------------------------------------------------
    void LateUpdate()
    {
        if (!ready)
            return;

        UpdateVitalCard(heartRateCard);
        UpdateVitalCard(oxygenCard);
        UpdateVitalCard(temperatureCard);
        UpdateCondition(dashboard.heartConditionText, heartStatusValue, ref lastHeartStatus);
        UpdateCondition(dashboard.spo2ConditionText, oxygenStatusValue, ref lastOxygenStatus);
        UpdateCondition(dashboard.temperatureConditionText, temperatureStatusValue, ref lastTemperatureStatus);
        UpdateConfidence();
        UpdateAiNote();
        UpdateServicePills();

        if (tiltedRing != null)
            tiltedRing.Rotate(0f, 12f * Time.deltaTime, 0f, Space.Self);

        if (hologram != null)
            hologram.Rotate(0f, -6f * Time.deltaTime, 0f, Space.World);
    }

    bool HasRequiredReferences()
    {
        return dashboard != null &&
               dashboard.heartRateText != null && dashboard.spo2Text != null &&
               dashboard.temperatureText != null && dashboard.severityText != null &&
               dashboard.conditionText != null && dashboard.publisherText != null;
    }

    //=========================================================
    // BUILD (Editor installer, or Play fallback)
    //=========================================================

    //---------------------------------------------------------
    // Builds the complete HUD once (version 1), then applies
    // later upgrades. Called by the Editor installer (result
    // saved in the scene) or, if no layout was saved, at the
    // start of Play.
    //
    // lineMaterial / glowMaterial: hologram material assets
    // (created at runtime when null).
    // textMaterial: optional mobile TextMeshPro material.
    //---------------------------------------------------------
    public void BuildLayout(Material lineMaterial, Material glowMaterial,
        Material textMaterial, Camera view)
    {
        if (layoutBuilt)
            return;

        if (dashboard == null)
            dashboard = GetComponent<DashboardManager>();

        if (!HasRequiredReferences())
            return;

        font = dashboard.heartRateText.font;

        Image anyPanel = FindPanel(dashboard.heartRateText.transform).GetComponent<Image>();

        if (anyPanel != null)
            roundedSprite = anyPanel.sprite;

        SetPlaceholders();
        BuildCanvas();
        BuildHeader();
        BuildVitalsPanel();
        BuildPredictionPanel();
        BuildCentre();
        BuildFooter();

        if (view != null)
        {
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = BackgroundColor;
            PlaceCanvas(view);
        }

        StageHeart(view, lineMaterial, glowMaterial);
        AttachDisplayScripts();

        layoutBuilt = true;
        layoutVersion = 1;

        UpgradeLayout(textMaterial, view);
    }

    //=========================================================
    // UPGRADE (saved layouts from earlier versions)
    //=========================================================

    //---------------------------------------------------------
    // Version 2:
    //   • removes UGUI Outline effects (they draw offset copies
    //     of each shape, which reads as soft, doubled edges),
    //   • raises small text to a VR-readable minimum and
    //     reduces wide letter spacing,
    //   • thickens 1 mm lines that shimmer below pixel size,
    //   • adds a CONDITION line to every vital card, bound to
    //     heart_condition / spo2_condition / temp_condition
    //     through DashboardManager's existing parsing,
    //   • optionally switches text to a mobile SDF material,
    //   • brings the dashboard to 1.6 m with gentler panel
    //     angles.
    //---------------------------------------------------------
    public void UpgradeLayout(Material textMaterial, Camera view)
    {
        if (!layoutBuilt || layoutVersion >= LAYOUT_VERSION)
            return;

        if (dashboard == null)
            dashboard = GetComponent<DashboardManager>();

        if (!HasRequiredReferences())
            return;

        font = dashboard.heartRateText.font;

        Image anyPanel = FindPanel(dashboard.heartRateText.transform).GetComponent<Image>();

        if (anyPanel != null && roundedSprite == null)
            roundedSprite = anyPanel.sprite;

        foreach (Outline outline in GetComponentsInChildren<Outline>(true))
            DestroyComponent(outline);

        CreateConditionSources();
        RebuildConditionLines();
        ApplyTypography(textMaterial);
        ApplyLineWeights();

        RectTransform vitalsPanel = FindPanel(dashboard.heartRateText.transform);
        RectTransform aiPanel = FindPanel(dashboard.severityText.transform);
        vitalsPanel.localRotation = Quaternion.Euler(0f, -PANEL_YAW_V2, 0f);
        aiPanel.localRotation = Quaternion.Euler(0f, PANEL_YAW_V2, 0f);

        viewingDistance = 1.6f;

        if (view != null)
        {
            PlaceCanvas(view);
            PositionHeart(view);
        }

        SetPlaceholders();

        layoutVersion = LAYOUT_VERSION;
    }

    const float PANEL_YAW_V2 = 10f;

    //---------------------------------------------------------
    // Hidden texts for DashboardManager's optional
    // spo2ConditionText / temperatureConditionText fields,
    // placed next to its existing heartConditionText (inside
    // the original, hidden vitals rows). The cards display
    // their values.
    //---------------------------------------------------------
    void CreateConditionSources()
    {
        Transform holder = dashboard.heartConditionText != null
            ? dashboard.heartConditionText.transform.parent
            : null;

        if (holder == null)
            return;

        if (dashboard.spo2ConditionText == null)
            dashboard.spo2ConditionText = CreateText("Spo2Condition_value", holder, "--",
                24f, FontStyles.Normal, ValueColor, TextAlignmentOptions.MidlineLeft);

        if (dashboard.temperatureConditionText == null)
            dashboard.temperatureConditionText = CreateText("TempCondition_value", holder, "--",
                24f, FontStyles.Normal, ValueColor, TextAlignmentOptions.MidlineLeft);
    }

    //---------------------------------------------------------
    // One "CONDITION" line, top right of each vital card.
    //---------------------------------------------------------
    void RebuildConditionLines()
    {
        heartStatusValue = ReplaceConditionLine(FindCard("HeartRateCard"));
        oxygenStatusValue = ReplaceConditionLine(FindCard("OxygenCard"));
        temperatureStatusValue = ReplaceConditionLine(FindCard("TemperatureCard"));

        lastHeartStatus = NOT_SHOWN;
        lastOxygenStatus = NOT_SHOWN;
        lastTemperatureStatus = NOT_SHOWN;
    }

    RectTransform FindCard(string cardName)
    {
        foreach (RectTransform rect in GetComponentsInChildren<RectTransform>(true))
        {
            if (rect.name == cardName)
                return rect;
        }

        return null;
    }

    TMP_Text ReplaceConditionLine(RectTransform card)
    {
        if (card == null)
            return null;

        for (int i = card.childCount - 1; i >= 0; i--)
        {
            Transform child = card.GetChild(i);

            if (child.name == "SensorStatus" || child.name == "SensorCondition")
                DestroyGameObject(child.gameObject);
        }

        RectTransform group = CreateRect("SensorCondition", card);
        SetAnchors(group, new Vector2(0.55f, 1f), new Vector2(1f, 1f));
        group.pivot = new Vector2(1f, 1f);
        group.sizeDelta = new Vector2(-20f, 64f);
        group.anchoredPosition = new Vector2(-20f, -16f);

        TMP_Text caption = CreateText("Caption", group, "CONDITION", 20f,
            FontStyles.Bold, MutedColor, TextAlignmentOptions.TopRight);
        caption.characterSpacing = 2f;
        SetAnchors(caption.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f));
        caption.rectTransform.pivot = new Vector2(1f, 1f);
        caption.rectTransform.sizeDelta = new Vector2(0f, 24f);
        caption.rectTransform.anchoredPosition = Vector2.zero;

        TMP_Text value = CreateText("Value", group, UNAVAILABLE, 26f,
            FontStyles.Bold, MutedColor, TextAlignmentOptions.TopRight);
        SetAnchors(value.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f));
        value.rectTransform.pivot = new Vector2(1f, 1f);
        value.rectTransform.sizeDelta = new Vector2(0f, 34f);
        value.rectTransform.anchoredPosition = new Vector2(0f, -26f);

        return value;
    }

    //---------------------------------------------------------
    // Readable sizes and tighter spacing for the HUD texts.
    //---------------------------------------------------------
    void ApplyTypography(Material textMaterial)
    {
        SetTextStyle("AppTitle", 30f, 4f);
        SetTextStyle("AppSubtitle", 20f, 3f);
        SetTextStyle("FrameLabel", 22f, 4f);
        SetTextStyle("BannerCaption", 22f, 4f);
        SetTextStyle("GestureHint", 24f, 2f);

        TMP_Text source = FindText("SourceCaption");

        if (source != null)
        {
            source.text = "AS RECEIVED FROM THE AI/ML SERVICE";
            source.fontSize = 20f;
            source.characterSpacing = 1f;
        }

        GrowHeight("FrameLabel", 30f);
        GrowHeight("BannerCaption", 30f);

        RectTransform title = FindRect("AppTitle");
        RectTransform subtitle = FindRect("AppSubtitle");
        RectTransform pills = FindRect("StatusPills");

        if (title != null) title.anchorMax = new Vector2(0.26f, 1f);
        if (subtitle != null) subtitle.anchorMax = new Vector2(0.26f, 1f);
        if (pills != null) pills.anchorMin = new Vector2(0.26f, 0f);

        StylePillLabel(monitoringPill);
        StylePillLabel(backendPill);
        StylePillLabel(aiPill);
        StylePillLabel(simulatorPill);

        foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.fontSize < MIN_TEXT_SIZE)
                text.fontSize = MIN_TEXT_SIZE;

            if (text.characterSpacing > 5f)
                text.characterSpacing = 5f;

            if (text.fontSize <= 26f && text.characterSpacing > 3f)
                text.characterSpacing = 3f;

            if (textMaterial != null && text.font == font)
                text.fontSharedMaterial = textMaterial;
        }
    }

    static void StylePillLabel(StatusPill pill)
    {
        if (pill == null || pill.label == null)
            return;

        pill.label.fontSize = 20f;
        pill.label.characterSpacing = 1f;
    }

    //---------------------------------------------------------
    // 1 mm lines shimmer below pixel size; use 3 mm.
    //---------------------------------------------------------
    void ApplyLineWeights()
    {
        foreach (RectTransform rect in GetComponentsInChildren<RectTransform>(true))
        {
            if (rect.name == "Divider" || rect.name == "AccentLine")
                rect.sizeDelta = new Vector2(rect.sizeDelta.x, 3f);
            else if (rect.name == "Corner")
                rect.sizeDelta = new Vector2(
                    rect.sizeDelta.x < 10f ? 6f : rect.sizeDelta.x,
                    rect.sizeDelta.y < 10f ? 6f : rect.sizeDelta.y);
        }
    }

    void SetTextStyle(string objectName, float size, float spacing)
    {
        TMP_Text text = FindText(objectName);

        if (text == null)
            return;

        text.fontSize = size;
        text.characterSpacing = spacing;
    }

    void GrowHeight(string objectName, float height)
    {
        RectTransform rect = FindRect(objectName);

        if (rect != null && rect.sizeDelta.y < height)
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, height);
    }

    TMP_Text FindText(string objectName)
    {
        RectTransform rect = FindRect(objectName);
        return rect != null ? rect.GetComponent<TMP_Text>() : null;
    }

    RectTransform FindRect(string objectName)
    {
        foreach (RectTransform rect in GetComponentsInChildren<RectTransform>(true))
        {
            if (rect.name == objectName)
                return rect;
        }

        return null;
    }

    //---------------------------------------------------------
    // Values show "--" until DashboardManager writes real
    // data, so nothing is presented as a reading.
    //---------------------------------------------------------
    void SetPlaceholders()
    {
        SetText(dashboard.heartRateText, "--");
        SetText(dashboard.spo2Text, "--");
        SetText(dashboard.temperatureText, "--");
        SetText(dashboard.heartConditionText, "--");
        SetText(dashboard.publisherText, "--");
        SetText(dashboard.conditionText, "--");
        SetText(dashboard.severityText, "--");
        SetText(dashboard.confidenceText, "--");
        SetText(dashboard.spo2ConditionText, "--");
        SetText(dashboard.temperatureConditionText, "--");
    }

    void BuildCanvas()
    {
        RectTransform canvasRect = (RectTransform)transform;
        canvasRect.sizeDelta = new Vector2(CANVAS_WIDTH, CANVAS_HEIGHT);
        canvasRect.localScale = Vector3.one * CANVAS_SCALE;
    }

    //=========================================================
    // HEADER
    //=========================================================

    //---------------------------------------------------------
    // Title on the left; monitoring, backend, AI and simulator
    // status on the right.
    //---------------------------------------------------------
    void BuildHeader()
    {
        RectTransform header = CreateRect("HudHeader", transform);
        header.anchoredPosition = new Vector2(0f, HEADER_Y);
        header.sizeDelta = new Vector2(CANVAS_WIDTH - 60f, 96f);
        AddPanelImage(header, PanelColor, 0.5f, true);

        RectTransform accent = CreateRect("AccentLine", header);
        SetAnchors(accent, new Vector2(0f, 0f), new Vector2(1f, 0f));
        accent.pivot = new Vector2(0.5f, 0f);
        accent.sizeDelta = new Vector2(-40f, 2f);
        accent.anchoredPosition = Vector2.zero;
        AddImage(accent, CyanColor);

        TMP_Text title = CreateText("AppTitle", header, "HEALTH ANOMALY VR",
            32f, FontStyles.Bold, TitleColor, TextAlignmentOptions.MidlineLeft);
        title.characterSpacing = 8f;
        SetAnchors(title.rectTransform, new Vector2(0f, 0f), new Vector2(0.3f, 1f));
        title.rectTransform.offsetMin = new Vector2(36f, 22f);
        title.rectTransform.offsetMax = new Vector2(0f, 0f);

        TMP_Text subtitle = CreateText("AppSubtitle", header, "AI-ASSISTED CARDIAC MONITORING",
            18f, FontStyles.Normal, CyanColor, TextAlignmentOptions.MidlineLeft);
        subtitle.characterSpacing = 6f;
        SetAnchors(subtitle.rectTransform, new Vector2(0f, 0f), new Vector2(0.3f, 1f));
        subtitle.rectTransform.offsetMin = new Vector2(38f, 0f);
        subtitle.rectTransform.offsetMax = new Vector2(0f, -58f);

        RectTransform pills = CreateRect("StatusPills", header);
        SetAnchors(pills, new Vector2(0.3f, 0f), new Vector2(1f, 1f));
        pills.offsetMin = new Vector2(0f, 0f);
        pills.offsetMax = new Vector2(-28f, 0f);

        HorizontalLayoutGroup row = pills.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 14f;
        row.childAlignment = TextAnchor.MiddleRight;
        row.childControlWidth = true;
        row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = false;

        monitoringPill = CreatePill("MonitoringPill", pills, "CONNECTING...");
        SetPill(monitoringPill, "CONNECTING...", OfflineColor, Color.white, Color.white);

        backendPill = CreatePill("BackendPill", pills, "BACKEND  CONNECTING");
        SetPill(backendPill, "BACKEND  CONNECTING", ConnectingColor, Color.white, Color.white);

        aiPill = CreatePill("AiPill", pills, "AI  UNAVAILABLE");
        SetPill(aiPill, "AI  UNAVAILABLE", NeutralColor, Color.white, Color.white);

        // The simulator's state is not exposed to Unity
        // (PublisherApi only logs its responses), so it is
        // shown as having no status feed rather than guessed.
        simulatorPill = CreatePill("SimulatorPill", pills, "SIMULATOR  NO FEED");
        SetPill(simulatorPill, "SIMULATOR  NO FEED", OfflineColor, MutedColor, Color.white);
    }

    StatusPill CreatePill(string name, Transform parent, string text)
    {
        RectTransform pill = CreateRect(name, parent);

        StatusPill result = new StatusPill();
        result.background = AddPanelImage(pill, ConnectingColor, 2.5f, false);

        HorizontalLayoutGroup layout = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(16, 18, 10, 10);
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        RectTransform dot = CreateRect("Dot", pill);
        result.dot = AddPanelImage(dot, Color.white, 6f, false);
        LayoutElement dotSize = dot.gameObject.AddComponent<LayoutElement>();
        dotSize.minWidth = dotSize.preferredWidth = 14f;
        dotSize.minHeight = dotSize.preferredHeight = 14f;

        result.label = CreateText("Label", pill, text, 18f, FontStyles.Bold,
            Color.white, TextAlignmentOptions.Center);
        result.label.characterSpacing = 2f;

        return result;
    }

    static void SetPill(StatusPill pill, string text, Color background, Color dot, Color textColor)
    {
        if (pill == null || pill.label == null)
            return;

        if (pill.label.text != text)
            pill.label.text = text;

        if (pill.background != null)
            pill.background.color = background;

        if (pill.dot != null)
            pill.dot.color = dot;

        pill.label.color = textColor;
    }

    //---------------------------------------------------------
    // Backend and AI pills use only state confirmed by the
    // existing DashboardManager → Heartbeat calls and rows.
    //---------------------------------------------------------
    void UpdateServicePills()
    {
        Heartbeat heart = dashboard.heart;

        int backend;

        if (heart == null)
            backend = 0;
        else if (SeverityColorizer.TextEquals(dashboard.publisherText.text, "Disconnected") ||
                 (heart.HasStatusReport && !heart.IsStatusFresh))
            backend = 2;
        else if (heart.HasStatusReport)
            backend = 1;
        else
            backend = 0;

        if (backend != backendState)
        {
            backendState = backend;

            if (backend == 1)
                SetPill(backendPill, "BACKEND  ONLINE", OnlineColor, DarkText, DarkText);
            else if (backend == 2)
                SetPill(backendPill, "BACKEND  OFFLINE", OfflineColor, OfflineAccent, Color.white);
            else
                SetPill(backendPill, "BACKEND  CONNECTING", ConnectingColor, Color.white, Color.white);
        }

        bool aiOnline =
            heart != null && heart.HasFreshPrediction &&
            dashboard.severityRow != null && dashboard.severityRow.activeSelf &&
            SeverityColorizer.ParseLevel(dashboard.severityText.text) != SeverityColorizer.Level.Unknown;

        int ai = aiOnline ? 1 : 0;

        if (ai != aiState)
        {
            aiState = ai;

            if (aiOnline)
                SetPill(aiPill, "AI  ONLINE", OnlineColor, DarkText, DarkText);
            else
                SetPill(aiPill, "AI  UNAVAILABLE", NeutralColor, Color.white, Color.white);
        }
    }

    //=========================================================
    // LEFT PANEL: PATIENT VITAL SIGNS
    //=========================================================

    void BuildVitalsPanel()
    {
        RectTransform panel = FindPanel(dashboard.heartRateText.transform);
        Transform oldContent = StylePanel(panel, -PANEL_X, -PANEL_YAW, "PATIENT VITAL SIGNS");

        // The original rows stay in the scene (DashboardManager
        // keeps writing to them); the cards display their text.
        if (oldContent != null)
            oldContent.gameObject.SetActive(false);

        RectTransform cards = CreateRect("VitalCards", panel);
        SetAnchors(cards, Vector2.zero, Vector2.one);
        cards.offsetMin = new Vector2(PANEL_PADDING, PANEL_PADDING);
        cards.offsetMax = new Vector2(-PANEL_PADDING, -(PANEL_PADDING + 96f));

        VerticalLayoutGroup column = cards.gameObject.AddComponent<VerticalLayoutGroup>();
        column.spacing = 20f;
        column.childAlignment = TextAnchor.UpperCenter;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = true;

        // Condition lines are added by UpgradeLayout (v2).
        heartRateCard = CreateVitalCard(cards, "HeartRateCard", "HEART RATE", "BPM",
            HeartRateAccent);

        oxygenCard = CreateVitalCard(cards, "OxygenCard", "SpO<sub>2</sub>", "%",
            OxygenAccent);

        temperatureCard = CreateVitalCard(cards, "TemperatureCard", "TEMPERATURE", "°C",
            TemperatureAccent);
    }

    VitalCard CreateVitalCard(Transform parent, string name, string labelText,
        string fallbackUnit, Color accent)
    {
        RectTransform card = CreateRect(name, parent);
        AddPanelImage(card, CardColor, 0.7f, true);

        RectTransform bar = CreateRect("Accent", card);
        SetAnchors(bar, new Vector2(0f, 0f), new Vector2(0f, 1f));
        bar.pivot = new Vector2(0f, 0.5f);
        bar.sizeDelta = new Vector2(6f, -36f);
        bar.anchoredPosition = new Vector2(14f, 0f);
        AddImage(bar, accent);

        TMP_Text label = CreateText("Label", card, labelText, 22f, FontStyles.Bold,
            accent, TextAlignmentOptions.TopLeft);
        label.characterSpacing = 6f;
        SetAnchors(label.rectTransform, new Vector2(0f, 1f), new Vector2(0.6f, 1f));
        label.rectTransform.pivot = new Vector2(0f, 1f);
        label.rectTransform.sizeDelta = new Vector2(-44f, 34f);
        label.rectTransform.anchoredPosition = new Vector2(44f, -20f);

        VitalCard result = new VitalCard();
        result.fallbackUnit = fallbackUnit;

        result.value = CreateText("Value", card, "--", 84f, FontStyles.Bold,
            MutedColor, TextAlignmentOptions.BottomLeft);
        SetAnchors(result.value.rectTransform, new Vector2(0f, 0f), new Vector2(0.66f, 1f));
        result.value.rectTransform.offsetMin = new Vector2(44f, 22f);
        result.value.rectTransform.offsetMax = new Vector2(0f, -52f);

        // The unit column also shows "NO DATA" while no
        // reading is available.
        result.unit = CreateText("Unit", card, "NO DATA", 26f, FontStyles.Bold,
            MutedColor, TextAlignmentOptions.BottomLeft);
        SetAnchors(result.unit.rectTransform, new Vector2(0.66f, 0f), new Vector2(1f, 1f));
        result.unit.rectTransform.offsetMin = new Vector2(0f, 36f);
        result.unit.rectTransform.offsetMax = new Vector2(-20f, -52f);

        return result;
    }

    //---------------------------------------------------------
    // Splits "72 BPM" into "72" and "BPM". "--" or empty
    // readings show as no data.
    //---------------------------------------------------------
    static void UpdateVitalCard(VitalCard card)
    {
        if (card == null || card.source == null || card.value == null || card.unit == null)
            return;

        string text = card.source.text;

        if (ReferenceEquals(text, card.lastSource))
            return;

        card.lastSource = text;

        bool missing = string.IsNullOrWhiteSpace(text) ||
                       SeverityColorizer.TextEquals(text, "--");

        if (missing)
        {
            card.value.text = "--";
            card.value.color = MutedColor;
            card.unit.text = "NO DATA";
            card.unit.color = MutedColor;
            return;
        }

        string trimmed = text.Trim();
        int split = trimmed.LastIndexOf(' ');

        card.value.text = split > 0 ? trimmed.Substring(0, split) : trimmed;
        card.unit.text = split > 0 ? trimmed.Substring(split + 1) : card.fallbackUnit;
        card.value.color = ValueColor;
        card.unit.color = LabelColor;
    }

    //---------------------------------------------------------
    // Shows a sensor condition exactly as received from the
    // sensor API; missing, null or failed values show
    // "Unavailable". Neutral colours only, kept separate from
    // the AI severity colours.
    //---------------------------------------------------------
    static void UpdateCondition(TMP_Text source, TMP_Text target, ref string last)
    {
        if (target == null)
            return;

        string text = source != null ? source.text : null;

        if (ReferenceEquals(text, last))
            return;

        last = text;

        bool missing = string.IsNullOrWhiteSpace(text) ||
                       SeverityColorizer.TextEquals(text, "--");

        target.text = missing ? UNAVAILABLE : text.Trim();
        target.color = missing ? MutedColor : TitleColor;
    }

    //=========================================================
    // RIGHT PANEL: AI PREDICTION
    //=========================================================

    void BuildPredictionPanel()
    {
        RectTransform panel = FindPanel(dashboard.severityText.transform);
        Transform content = StylePanel(panel, PANEL_X, PANEL_YAW, "AI PREDICTION");

        if (content == null)
            return;

        RectTransform contentRect = (RectTransform)content;
        SetAnchors(contentRect, Vector2.zero, Vector2.one);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.offsetMin = new Vector2(PANEL_PADDING, PANEL_PADDING + 60f);
        contentRect.offsetMax = new Vector2(-PANEL_PADDING, -(PANEL_PADDING + 110f));
        contentRect.localRotation = Quaternion.identity;
        contentRect.localScale = Vector3.one;

        VerticalLayoutGroup column = GetOrAdd<VerticalLayoutGroup>(content.gameObject);
        column.padding = new RectOffset(0, 0, 0, 0);
        column.spacing = 26f;
        column.childAlignment = TextAnchor.UpperLeft;
        column.childControlWidth = true;
        column.childControlHeight = true;
        column.childForceExpandWidth = true;
        column.childForceExpandHeight = false;

        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();

        if (fitter != null)
        {
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;
        }

        StylePredictionRow(dashboard.severityText, "SEVERITY", 92f, true);
        StylePredictionRow(dashboard.conditionText, "CONDITION", 92f, true);
        StylePredictionRow(dashboard.confidenceText, "CONFIDENCE", 64f, false);

        OrderRows(content, dashboard.severityText, dashboard.conditionText,
            dashboard.confidenceText);

        // Confidence bar directly below the confidence row
        confidenceBar = CreateRect("ConfidenceBar", content);
        LayoutElement barLayout = confidenceBar.gameObject.AddComponent<LayoutElement>();
        barLayout.minHeight = barLayout.preferredHeight = 10f;
        AddPanelImage(confidenceBar, TrackColor, 6f, false);

        confidenceFill = CreateRect("Fill", confidenceBar);
        SetAnchors(confidenceFill, Vector2.zero, new Vector2(0f, 1f));
        confidenceFill.offsetMin = Vector2.zero;
        confidenceFill.offsetMax = Vector2.zero;
        AddPanelImage(confidenceFill, CyanColor, 6f, false);
        confidenceBar.gameObject.SetActive(false);

        TMP_Text source = CreateText("SourceCaption", panel,
            "VALUES AS RECEIVED FROM THE AI/ML SERVICE", 15f, FontStyles.Bold,
            MutedColor, TextAlignmentOptions.Center);
        source.characterSpacing = 3f;
        SetAnchors(source.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f));
        source.rectTransform.pivot = new Vector2(0.5f, 0f);
        source.rectTransform.sizeDelta = new Vector2(-2f * PANEL_PADDING, 30f);
        source.rectTransform.anchoredPosition = new Vector2(0f, PANEL_PADDING);

        aiUnavailableNote = CreateText("AiUnavailableNote", panel,
            "PREDICTION UNAVAILABLE", 30f, FontStyles.Bold,
            LabelColor, TextAlignmentOptions.Center).gameObject;
        RectTransform note = (RectTransform)aiUnavailableNote.transform;
        note.anchoredPosition = new Vector2(0f, -10f);
        note.sizeDelta = new Vector2(PANEL_WIDTH - 2f * PANEL_PADDING, 60f);
        aiUnavailableNote.SetActive(false);
    }

    //---------------------------------------------------------
    // Label left, value right. Severity and condition values
    // move into chips coloured by SeverityColorizer.
    //---------------------------------------------------------
    void StylePredictionRow(TMP_Text value, string labelText, float height, bool chip)
    {
        if (value == null)
            return;

        Transform row = value.transform.parent;
        TMP_Text label = FindLabel(row, value);

        HorizontalLayoutGroup line = GetOrAdd<HorizontalLayoutGroup>(row.gameObject);
        line.padding = new RectOffset(0, 0, 0, 0);
        line.spacing = 16f;
        line.childAlignment = TextAnchor.MiddleLeft;
        line.childControlWidth = true;
        line.childControlHeight = true;
        line.childForceExpandWidth = false;
        line.childForceExpandHeight = true;

        LayoutElement rowLayout = GetOrAdd<LayoutElement>(row.gameObject);
        rowLayout.minHeight = rowLayout.preferredHeight = height;
        rowLayout.flexibleHeight = 0f;

        if (label != null)
        {
            label.text = labelText;
            StyleText(label, 22f, FontStyles.Bold, LabelColor, TextAlignmentOptions.MidlineLeft);
            label.characterSpacing = 6f;
            GetOrAdd<LayoutElement>(label.gameObject).flexibleWidth = 1f;
            label.transform.SetSiblingIndex(0);
        }

        StyleText(value, chip ? 38f : 40f, FontStyles.Bold, ValueColor,
            chip ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineRight);
        GetOrAdd<LayoutElement>(value.gameObject).flexibleWidth = 0f;

        if (chip)
            WrapInChip(value, value == dashboard.severityText ? "SeverityChip" : "ConditionChip");
        else
            value.transform.SetAsLastSibling();
    }

    void WrapInChip(TMP_Text value, string chipName)
    {
        Transform row = value.transform.parent;

        RectTransform chip = CreateRect(chipName, row);
        chip.SetAsLastSibling();
        AddPanelImage(chip, NeutralColor, 1.2f, false);

        HorizontalLayoutGroup layout = chip.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(26, 26, 8, 8);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;

        LayoutElement size = chip.gameObject.AddComponent<LayoutElement>();
        size.minWidth = 230f;
        size.flexibleWidth = 0f;

        value.transform.SetParent(chip, false);
        value.rectTransform.localRotation = Quaternion.identity;
        value.rectTransform.localScale = Vector3.one;
    }

    //---------------------------------------------------------
    // Confidence bar follows the existing confidence text
    // ("91.2 %"); hidden whenever that row is hidden.
    //---------------------------------------------------------
    void UpdateConfidence()
    {
        if (confidenceBar == null || confidenceFill == null)
            return;

        bool shown = IsShown(dashboard.confidenceRow);

        if (confidenceBar.gameObject.activeSelf != shown)
            confidenceBar.gameObject.SetActive(shown);

        if (!shown || dashboard.confidenceText == null)
            return;

        string text = dashboard.confidenceText.text;

        if (ReferenceEquals(text, lastConfidence))
            return;

        lastConfidence = text;

        float percent;
        float fill = TryParsePercent(text, out percent) ? Mathf.Clamp01(percent / 100f) : 0f;

        confidenceFill.anchorMax = new Vector2(fill, 1f);
    }

    static bool TryParsePercent(string text, out float percent)
    {
        percent = 0f;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        string number = text.Replace("%", "").Trim();

        return float.TryParse(number, NumberStyles.Float, CultureInfo.CurrentCulture, out percent) ||
               float.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out percent);
    }

    void UpdateAiNote()
    {
        if (aiUnavailableNote == null)
            return;

        bool anyRowShown =
            IsShown(dashboard.conditionRow) ||
            IsShown(dashboard.severityRow) ||
            IsShown(dashboard.confidenceRow);

        if (aiUnavailableNote.activeSelf == anyRowShown)
            aiUnavailableNote.SetActive(!anyRowShown);
    }

    //=========================================================
    // CENTRE: SCAN FRAME AND SEVERITY BANNER
    //=========================================================

    void BuildCentre()
    {
        RectTransform frame = CreateRect("ScanFrame", transform);
        frame.anchoredPosition = new Vector2(0f, HEART_Y);
        frame.sizeDelta = new Vector2(600f, 620f);

        CreateCorner(frame, new Vector2(0f, 1f), 1f, -1f);
        CreateCorner(frame, new Vector2(1f, 1f), -1f, -1f);
        CreateCorner(frame, new Vector2(0f, 0f), 1f, 1f);
        CreateCorner(frame, new Vector2(1f, 0f), -1f, 1f);

        TMP_Text frameLabel = CreateText("FrameLabel", frame, "CARDIAC VISUALISATION",
            16f, FontStyles.Bold, CyanColor, TextAlignmentOptions.Center);
        frameLabel.characterSpacing = 6f;
        SetAnchors(frameLabel.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f));
        frameLabel.rectTransform.pivot = new Vector2(0.5f, 0f);
        frameLabel.rectTransform.sizeDelta = new Vector2(0f, 26f);
        frameLabel.rectTransform.anchoredPosition = new Vector2(0f, 8f);

        RectTransform banner = CreateRect("SeverityBanner", transform);
        banner.anchoredPosition = new Vector2(0f, BANNER_Y);
        banner.sizeDelta = new Vector2(620f, 96f);
        bannerBackground = AddPanelImage(banner, NeutralColor, 0.8f, false);

        bannerText = CreateText("BannerText", banner, "Prediction unavailable",
            40f, FontStyles.Bold | FontStyles.UpperCase, Color.white,
            TextAlignmentOptions.Center);
        bannerText.characterSpacing = 6f;
        SetAnchors(bannerText.rectTransform, Vector2.zero, Vector2.one);
        bannerText.rectTransform.offsetMin = new Vector2(16f, 0f);
        bannerText.rectTransform.offsetMax = new Vector2(-16f, 0f);

        TMP_Text caption = CreateText("BannerCaption", banner, "AI SEVERITY",
            16f, FontStyles.Bold, LabelColor, TextAlignmentOptions.Center);
        caption.characterSpacing = 6f;
        SetAnchors(caption.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f));
        caption.rectTransform.pivot = new Vector2(0.5f, 0f);
        caption.rectTransform.sizeDelta = new Vector2(0f, 24f);
        caption.rectTransform.anchoredPosition = new Vector2(0f, 6f);
    }

    void CreateCorner(RectTransform frame, Vector2 anchor, float dirX, float dirY)
    {
        const float LENGTH = 64f;
        const float THICKNESS = 4f;

        RectTransform horizontal = CreateRect("Corner", frame);
        SetAnchors(horizontal, anchor, anchor);
        horizontal.pivot = new Vector2(dirX > 0 ? 0f : 1f, dirY > 0 ? 0f : 1f);
        horizontal.sizeDelta = new Vector2(LENGTH, THICKNESS);
        horizontal.anchoredPosition = Vector2.zero;
        AddImage(horizontal, CyanColor);

        RectTransform vertical = CreateRect("Corner", frame);
        SetAnchors(vertical, anchor, anchor);
        vertical.pivot = horizontal.pivot;
        vertical.sizeDelta = new Vector2(THICKNESS, LENGTH);
        vertical.anchoredPosition = Vector2.zero;
        AddImage(vertical, CyanColor);
    }

    //=========================================================
    // FOOTER: CONTROLS AND INSTRUCTIONS
    //=========================================================

    //---------------------------------------------------------
    // Start / Stop buttons call the existing PublisherApi
    // methods (the same ones the gestures use), so they send
    // exactly the same requests and cannot conflict.
    // The Editor installer saves these as persistent
    // listeners; WireButtonsAtRuntime covers the fallback.
    //---------------------------------------------------------
    void BuildFooter()
    {
        RectTransform footer = CreateRect("HudFooter", transform);
        footer.anchoredPosition = new Vector2(0f, FOOTER_Y);
        footer.sizeDelta = new Vector2(CANVAS_WIDTH - 60f, 92f);
        AddPanelImage(footer, PanelColor, 0.5f, true);

        startButton = CreateButton(footer, "StartButton", "START MONITORING", 30f, 300f,
            CyanColor, DarkText);

        stopButton = CreateButton(footer, "StopButton", "STOP MONITORING", 350f, 300f,
            TrackColor, TitleColor);

        TMP_Text gestures = CreateText("GestureHint", footer,
            "GESTURES   THUMBS UP: START   |   OPEN PALM: STOP",
            20f, FontStyles.Bold, LabelColor, TextAlignmentOptions.Center);
        gestures.characterSpacing = 3f;
        SetAnchors(gestures.rectTransform, new Vector2(0.36f, 0f), new Vector2(0.84f, 1f));
        gestures.rectTransform.offsetMin = Vector2.zero;
        gestures.rectTransform.offsetMax = Vector2.zero;
    }

    Button CreateButton(RectTransform footer, string name, string text, float x, float width,
        Color background, Color textColor)
    {
        RectTransform rect = CreateRect(name, footer);
        SetAnchors(rect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(x, 0f);
        rect.sizeDelta = new Vector2(width, 60f);

        Image image = AddPanelImage(rect, background, 1.5f, false);
        image.raycastTarget = true;

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.85f, 0.95f, 1f, 1f);
        colors.pressedColor = new Color(0.7f, 0.8f, 0.9f, 1f);
        button.colors = colors;

        TMP_Text label = CreateText("Label", rect, text, 22f, FontStyles.Bold,
            textColor, TextAlignmentOptions.Center);
        label.characterSpacing = 4f;
        SetAnchors(label.rectTransform, Vector2.zero, Vector2.one);
        label.rectTransform.offsetMin = Vector2.zero;
        label.rectTransform.offsetMax = Vector2.zero;

        return button;
    }

    //---------------------------------------------------------
    // Only used when the buttons have no saved listeners.
    //---------------------------------------------------------
    void WireButtonsAtRuntime()
    {
        PublisherApi publisher = FindPublisherApi();

        if (publisher == null)
            return;

        if (startButton != null && startButton.onClick.GetPersistentEventCount() == 0)
            startButton.onClick.AddListener(publisher.StartPublisher);

        if (stopButton != null && stopButton.onClick.GetPersistentEventCount() == 0)
            stopButton.onClick.AddListener(publisher.StopPublisher);
    }

    public static PublisherApi FindPublisherApi()
    {
        GestureDetector gestures = FindFirstObjectByType<GestureDetector>();

        if (gestures != null && gestures.api != null)
            return gestures.api;

        return FindFirstObjectByType<PublisherApi>();
    }

    //=========================================================
    // DISPLAY SCRIPTS
    //=========================================================

    //---------------------------------------------------------
    // Attaches the reviewed display scripts once, keeping any
    // reference already assigned in the Inspector.
    //---------------------------------------------------------
    void AttachDisplayScripts()
    {
        SeverityColorizer colorizer = GetOrAdd<SeverityColorizer>(gameObject);

        if (colorizer.severityRow == null) colorizer.severityRow = dashboard.severityRow;
        if (colorizer.severityText == null) colorizer.severityText = dashboard.severityText;
        if (colorizer.severityChip == null) colorizer.severityChip = FindChip(dashboard.severityText);
        if (colorizer.conditionRow == null) colorizer.conditionRow = dashboard.conditionRow;
        if (colorizer.conditionText == null) colorizer.conditionText = dashboard.conditionText;
        if (colorizer.conditionChip == null) colorizer.conditionChip = FindChip(dashboard.conditionText);
        if (colorizer.bannerBackground == null) colorizer.bannerBackground = bannerBackground;
        if (colorizer.bannerText == null) colorizer.bannerText = bannerText;
        if (colorizer.heart == null) colorizer.heart = dashboard.heart;

        DashboardStatusBar status = GetOrAdd<DashboardStatusBar>(gameObject);

        if (status.publisherText == null) status.publisherText = dashboard.publisherText;
        if (status.heartRateText == null) status.heartRateText = dashboard.heartRateText;
        if (status.severityRow == null) status.severityRow = dashboard.severityRow;
        if (status.severityText == null) status.severityText = dashboard.severityText;
        if (status.heart == null) status.heart = dashboard.heart;
        if (status.statusBackground == null) status.statusBackground = monitoringPill.background;
        if (status.statusDot == null) status.statusDot = monitoringPill.dot;
        if (status.statusLabel == null) status.statusLabel = monitoringPill.label;
    }

    static Image FindChip(TMP_Text value)
    {
        if (value == null || value.transform.parent == null)
            return null;

        return value.transform.parent.GetComponent<Image>();
    }

    //=========================================================
    // PANEL HELPERS
    //=========================================================

    RectTransform FindPanel(Transform t)
    {
        while (t.parent != null && t.parent != transform)
            t = t.parent;

        return (RectTransform)t;
    }

    //---------------------------------------------------------
    // Positions and styles an existing panel as a glass card,
    // separates its title from its content and returns the
    // content transform.
    //---------------------------------------------------------
    Transform StylePanel(RectTransform panel, float x, float yaw, string titleText)
    {
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(x, PANEL_Y);
        panel.sizeDelta = new Vector2(PANEL_WIDTH, PANEL_HEIGHT);
        panel.localRotation = Quaternion.Euler(0f, yaw, 0f);
        panel.localScale = Vector3.one;

        Image background = panel.GetComponent<Image>();

        if (background != null)
        {
            background.color = PanelColor;

            if (background.sprite != null)
            {
                background.type = Image.Type.Sliced;
                background.pixelsPerUnitMultiplier = 0.5f;
            }

            Outline border = GetOrAdd<Outline>(panel.gameObject);
            border.effectColor = BorderColor;
            border.effectDistance = new Vector2(2f, -2f);
        }

        Transform content = FindContent(panel);
        TMP_Text title = null;

        if (content != null && content.parent != panel)
        {
            title = content.parent.GetComponent<TMP_Text>();
            content.SetParent(panel, false);
        }

        if (title == null)
            title = FindDirectText(panel, content);

        if (title != null)
        {
            RectTransform titleRect = title.rectTransform;
            SetAnchors(titleRect, new Vector2(0f, 1f), new Vector2(1f, 1f));
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -PANEL_PADDING);
            titleRect.sizeDelta = new Vector2(-2f * PANEL_PADDING, 56f);
            titleRect.localRotation = Quaternion.identity;
            titleRect.localScale = Vector3.one;

            title.text = titleText;
            StyleText(title, 28f, FontStyles.Bold, TitleColor, TextAlignmentOptions.MidlineLeft);
            title.characterSpacing = 8f;
        }

        RectTransform accent = CreateRect("TitleAccent", panel);
        SetAnchors(accent, new Vector2(0f, 1f), new Vector2(0f, 1f));
        accent.pivot = new Vector2(0f, 1f);
        accent.anchoredPosition = new Vector2(PANEL_PADDING, -(PANEL_PADDING + 64f));
        accent.sizeDelta = new Vector2(72f, 4f);
        AddImage(accent, CyanColor);

        RectTransform divider = CreateRect("Divider", panel);
        SetAnchors(divider, new Vector2(0f, 1f), new Vector2(1f, 1f));
        divider.pivot = new Vector2(0.5f, 1f);
        divider.anchoredPosition = new Vector2(0f, -(PANEL_PADDING + 66f));
        divider.sizeDelta = new Vector2(-2f * PANEL_PADDING, 1f);
        AddImage(divider, BorderColor);

        return content;
    }

    //---------------------------------------------------------
    // The content object is the parent of the rows, i.e. the
    // grandparent of any value text inside this panel.
    //---------------------------------------------------------
    Transform FindContent(RectTransform panel)
    {
        TMP_Text[] values =
        {
            dashboard.heartRateText, dashboard.spo2Text,
            dashboard.temperatureText, dashboard.heartConditionText,
            dashboard.publisherText, dashboard.conditionText,
            dashboard.severityText, dashboard.confidenceText
        };

        foreach (TMP_Text value in values)
        {
            if (value == null || FindPanel(value.transform) != panel)
                continue;

            Transform row = value.transform.parent;

            if (row != null && row.parent != null)
                return row.parent;
        }

        return null;
    }

    static TMP_Text FindDirectText(Transform panel, Transform exclude)
    {
        foreach (Transform child in panel)
        {
            if (child == exclude)
                continue;

            TMP_Text text = child.GetComponent<TMP_Text>();

            if (text != null)
                return text;
        }

        return null;
    }

    static TMP_Text FindLabel(Transform row, TMP_Text value)
    {
        foreach (Transform child in row)
        {
            TMP_Text text = child.GetComponent<TMP_Text>();

            if (text != null && text != value)
                return text;
        }

        return null;
    }

    static void OrderRows(Transform content, params TMP_Text[] values)
    {
        int index = 0;

        foreach (TMP_Text value in values)
        {
            if (value == null)
                continue;

            Transform row = value.transform;

            while (row.parent != null && row.parent != content)
                row = row.parent;

            if (row.parent == content)
                row.SetSiblingIndex(index++);
        }
    }

    static bool IsShown(GameObject row)
    {
        return row != null && row.activeSelf;
    }

    //=========================================================
    // PLACEMENT AND HEART STAGING
    //=========================================================

    //---------------------------------------------------------
    // Centres the dashboard in front of the viewer, level
    // with the horizon, slightly below eye height.
    //---------------------------------------------------------
    void PlaceCanvas(Camera view)
    {
        Vector3 forward = FlatForward(view.transform);

        transform.position =
            view.transform.position +
            forward * viewingDistance +
            Vector3.up * verticalOffset;

        transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
    }

    //---------------------------------------------------------
    // Sizes and centres the existing heart model inside the
    // scan frame. Only the model child is scaled and
    // re-centred; the Heartbeat object keeps its own scale,
    // so the contraction pulses around the heart's centre.
    //---------------------------------------------------------
    void StageHeart(Camera view, Material lineMaterial, Material glowMaterial)
    {
        Heartbeat heart = dashboard.heart;

        if (heart == null)
            return;

        Transform root = heart.transform;
        Transform model = FindModel(root);

        if (model != null)
        {
            Bounds bounds;

            if (TryGetBounds(root, out bounds) && bounds.size.y > 0.0001f)
            {
                model.localScale *= heartHeight / bounds.size.y;

                if (TryGetBounds(root, out bounds))
                    model.position += root.position - bounds.center;
            }
        }

        if (hologram == null)
            BuildHologram(lineMaterial, glowMaterial);

        if (rimLight == null)
            BuildRimLight();

        PositionHeart(view);
    }

    //---------------------------------------------------------
    // Places the heart, its hologram and rim light in front of
    // the scan frame.
    //---------------------------------------------------------
    void PositionHeart(Camera view)
    {
        Heartbeat heart = dashboard != null ? dashboard.heart : null;

        if (heart == null)
            return;

        Vector3 forward = view != null ? FlatForward(view.transform) : transform.forward;

        Vector3 centre =
            transform.TransformPoint(new Vector3(0f, HEART_Y, 0f)) -
            forward * heartForwardOffset;

        heart.transform.position = centre;

        if (hologram != null)
            hologram.position = centre;

        if (rimLight != null)
        {
            rimLight.position =
                centre + forward * 0.35f + Vector3.up * 0.25f -
                Vector3.Cross(Vector3.up, forward) * 0.25f;
        }
    }

    //---------------------------------------------------------
    // Two thin cyan rings, an orbit ring and a soft base glow
    // around the heart. Built once; only rotated each frame.
    //---------------------------------------------------------
    void BuildHologram(Material lineMaterial, Material glowMaterial)
    {
        if (lineMaterial == null || glowMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");

            if (shader == null)
                return;

            if (lineMaterial == null)
                lineMaterial = new Material(shader);

            if (glowMaterial == null)
            {
                glowMaterial = new Material(shader);
                glowMaterial.mainTexture = CreateRadialTexture();
                glowMaterial.color = new Color(0.13f, 0.83f, 0.93f, 0.45f);
            }
        }

        GameObject root = new GameObject("HeartHologram");
        hologram = root.transform;

        CreateRing(hologram, "BaseRing", lineMaterial,
            new Vector3(0f, -heartHeight * 0.55f, 0f), Quaternion.identity,
            heartHeight * 0.48f, new Color(0.13f, 0.83f, 0.93f, 0.7f));

        CreateRing(hologram, "OuterRing", lineMaterial,
            new Vector3(0f, -heartHeight * 0.55f, 0f), Quaternion.identity,
            heartHeight * 0.58f, new Color(0.13f, 0.83f, 0.93f, 0.25f));

        tiltedRing = CreateRing(hologram, "OrbitRing", lineMaterial,
            Vector3.zero, Quaternion.Euler(72f, 0f, 0f),
            heartHeight * 0.56f, new Color(0.23f, 0.51f, 0.96f, 0.35f));

        GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glow.name = "BaseGlow";
        DestroyComponent(glow.GetComponent<Collider>());
        glow.transform.SetParent(hologram, false);
        glow.transform.localPosition = new Vector3(0f, -heartHeight * 0.56f, 0f);
        glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        glow.transform.localScale = Vector3.one * heartHeight * 1.3f;

        MeshRenderer glowRenderer = glow.GetComponent<MeshRenderer>();
        glowRenderer.sharedMaterial = glowMaterial;
        glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
        glowRenderer.receiveShadows = false;
    }

    static Transform CreateRing(Transform parent, string name, Material material,
        Vector3 localPosition, Quaternion localRotation, float radius, Color color)
    {
        const int SEGMENTS = 96;

        GameObject ring = new GameObject(name);
        ring.transform.SetParent(parent, false);
        ring.transform.localPosition = localPosition;
        ring.transform.localRotation = localRotation;

        LineRenderer line = ring.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = SEGMENTS;
        line.widthMultiplier = 0.003f;
        line.sharedMaterial = material;
        line.startColor = color;
        line.endColor = color;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;

        for (int i = 0; i < SEGMENTS; i++)
        {
            float angle = i * Mathf.PI * 2f / SEGMENTS;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }

        return ring.transform;
    }

    //---------------------------------------------------------
    // Soft radial gradient used by the base glow.
    //---------------------------------------------------------
    public static Texture2D CreateRadialTexture()
    {
        const int SIZE = 64;

        Texture2D texture = new Texture2D(SIZE, SIZE, TextureFormat.RGBA32, false);
        texture.name = "HudRadialGlow";
        texture.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < SIZE; y++)
        {
            for (int x = 0; x < SIZE; x++)
            {
                float dx = (x + 0.5f) / SIZE * 2f - 1f;
                float dy = (y + 0.5f) / SIZE * 2f - 1f;
                float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha * alpha));
            }
        }

        texture.Apply();
        return texture;
    }

    //---------------------------------------------------------
    // One cool rim light behind the heart for depth.
    // No shadows; limited range.
    //---------------------------------------------------------
    void BuildRimLight()
    {
        GameObject lightObject = new GameObject("HeartRimLight");
        rimLight = lightObject.transform;

        Light rim = lightObject.AddComponent<Light>();
        rim.type = LightType.Point;
        rim.color = new Color(0.45f, 0.8f, 1f);
        rim.intensity = 1.6f;
        rim.range = 1.2f;
        rim.shadows = LightShadows.None;
    }

    static Transform FindModel(Transform root)
    {
        foreach (Transform child in root)
        {
            if (child.GetComponentInChildren<Renderer>() != null)
                return child;
        }

        return null;
    }

    static bool TryGetBounds(Transform root, out Bounds bounds)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        bounds = new Bounds(root.position, Vector3.zero);

        if (renderers.Length == 0)
            return false;

        bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return true;
    }

    public static Camera FindViewCamera()
    {
        Camera view = Camera.main;

        if (view == null)
            view = FindFirstObjectByType<Camera>();

        return view;
    }

    static Vector3 FlatForward(Transform t)
    {
        Vector3 forward = Vector3.ProjectOnPlane(t.forward, Vector3.up);

        return forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
    }

    //=========================================================
    // UI HELPERS
    //=========================================================

    RectTransform CreateRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;

        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = Vector3.one;

        return rect;
    }

    TMP_Text CreateText(string name, Transform parent, string text, float size,
        FontStyles style, Color color, TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(name, parent);
        TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();

        if (font != null)
            tmp.font = font;

        tmp.text = text;
        StyleText(tmp, size, style, color, alignment);

        return tmp;
    }

    static void StyleText(TMP_Text text, float size, FontStyles style,
        Color color, TextAlignmentOptions alignment)
    {
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.raycastTarget = false;
    }

    Image AddPanelImage(RectTransform rect, Color color, float pixelsPerUnitMultiplier, bool border)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;

        if (roundedSprite != null)
        {
            image.sprite = roundedSprite;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
        }

        if (border)
        {
            Outline outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = BorderColor;
            outline.effectDistance = new Vector2(2f, -2f);
        }

        return image;
    }

    static Image AddImage(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static void SetAnchors(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
    }

    static void SetText(TMP_Text text, string value)
    {
        if (text != null)
            text.text = value;
    }

    static void DestroyGameObject(GameObject target)
    {
        if (target == null)
            return;

        if (Application.isPlaying)
            Destroy(target);
        else
            DestroyImmediate(target);
    }

    static void DestroyComponent(Component component)
    {
        if (component == null)
            return;

        if (Application.isPlaying)
            Destroy(component);
        else
            DestroyImmediate(component);
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T component = go.GetComponent<T>();

        if (component == null)
            component = go.AddComponent<T>();

        return component;
    }
}
