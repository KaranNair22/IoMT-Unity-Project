# Health Anomaly VR Dashboard: Redesign Technical Documentation

| Item | Value |
|---|---|
| Unity project | `C:\Users\91859\Unity Projects\mediapipe_gesture` |
| Backend project (active copy) | `C:\Users\91859\Downloads\sem3\Mini project\ar-vr-smart-health-monitor` (contains `AI ML IOMT\usecases\health_anomaly`) |
| Unity version | 6000.0.75f1 (from `ProjectSettings/ProjectVersion.txt`) |
| Render pipeline / XR | URP 17.0.4, OpenXR 1.16.1, XR Interaction Toolkit 3.0.11, XR Hands 1.7.3 |
| Main scene | `Assets/Scenes/MainVR.unity` (the only scene in the build list) |
| Redesign period | 2026-10-21 22:13 to 2026-10-22 01:25 (India Standard Time, UTC+5:30) |
| Status | Frozen. No further changes until the professor requests them. |
| Document prepared | 2026-10-23, by read-only inspection of the project, scene files, Unity Editor logs, VS Code local history and the recorded development sessions |

### How to read this document

- **Confirmed** means the fact was checked directly against a file, a checksum, a compiled assembly or a Unity Editor log entry.
- **Partially verified** means there is supporting evidence, but not a complete or recorded test.
- **Unverified** means no evidence was found. Such items are labelled explicitly rather than assumed.
- The project is **not under Git**. Original file versions were recovered from three sources: the in-project scene backups, VS Code's local history, and the read-only copies saved during the development sessions.

### Evidence sources used

| Source | Location | What it proves |
|---|---|---|
| Original scene backup | `Assets/Scenes/MainVR_PreHUD_Backup.unity` (SHA-256 prefix `cb8fbb59ae0fcd3e`) | The pre-redesign scene, byte-identical to the read-only copy taken before any edit |
| Read-only pre-edit scene copy | `…\25651992-…\scratchpad\vr_dashboard_test\MainVR.before.unity` (outside the project) | Same checksum as above |
| HUD v1 scene backup | `Assets/Scenes/MainVR_HUDv1_Backup.unity` (`bbd3c9a24e3beb4d`) | The scene after the first saved HUD install, before the v2 upgrade |
| VS Code local history | `%APPDATA%\Code\User\History\26140015\osQQ.cs` (DashboardManager, 2026-08-06), `…\1f292279\EkgB.cs` (heartbeat1, 2026-08-06) | Original script contents |
| Review copies | `…\25651992-…\scratchpad\vr_dashboard_test\proposed\` | The reviewed versions of `heartbeat1.cs`, `SeverityColorizer.cs`, `DashboardStatusBar.cs` |
| Unity Editor logs | `%LOCALAPPDATA%\Unity\Editor\Editor-prev.log` (session ending 2026-10-22 01:26) and `Editor.log` (session 2026-10-22 09:35 to 09:43) | Installer runs, compile results, Play Mode API traffic, gesture calls, warnings and errors |
| Development session transcript | `C:\Users\91859\.claude\projects\C--Users-91859-Unity-Projects-mediapipe-gesture\25651992-….jsonl` | Approvals, decisions and the order of changes |
| Compiled assemblies | `Library/ScriptAssemblies/Assembly-CSharp.dll`, `Assembly-CSharp-Editor.dll` (both 2026-10-22 01:17:18) | That Unity itself compiled the final scripts |

---

## 1. Project overview

The Health Anomaly VR project is a Unity application for a virtual-reality patient monitor. It displays physiological readings from a sensor simulator, an AI-based anomaly prediction, and an anatomical 3D heart. The user starts and stops monitoring with MediaPipe hand gestures.

The system has two parts:

1. **The Unity client** (`mediapipe_gesture`). It polls three HTTP endpoints once per second, displays the results on a world-space dashboard, and sends start/stop commands to the simulator.
2. **The Python backend** (`health_anomaly`, active copy listed above). It consists of three Flask services:
   - a sensor API on port 5000,
   - a simulator on port 5050,
   - an AI/ML service on port 7070, which runs an LSTM autoencoder and serves its latest prediction.

The redesign described here changed **only the Unity presentation layer** and a small, additive part of the Unity data-display code. The backend, the API contracts, the prediction logic and the MediaPipe gesture recognition were **not changed**. Section 15 gives the evidence.

**Technical terms used in this document**

| Term | Meaning |
|---|---|
| World-space Canvas | A Unity UI surface placed as a physical object in 3D space, which is required for VR. A Screen-Space canvas is flat on the monitor and invisible in a headset. |
| TextMeshPro (TMP) | Unity's text renderer. It uses *signed distance field* (SDF) fonts, which stay sharp at any size. |
| MonoBehaviour | A C# script attached to a Unity GameObject. Unity calls methods such as `Awake`, `Start`, `Update` and `LateUpdate` on it. |
| Coroutine | A Unity method that can pause (`yield`) and continue later. `DashboardManager` uses one for its polling loop. |
| Serialized field / Inspector reference | A script field saved in the scene file and shown in the Unity Inspector. Links between objects are stored this way. |
| Edit Mode / Play Mode | Edit Mode is the Editor with the scene saved on disk. Play Mode runs the application, and changes made during Play are discarded when it stops. |
| Prefab instance override | A per-scene change to an object that comes from a prefab or model file, such as the heart model's scale. |
| `[InitializeOnLoad]` | An Editor attribute that runs code each time Unity reloads scripts. The installer uses it. |
| `.meta` file | Unity's companion file that stores an asset's unique ID (GUID). Scenes reference scripts and assets by this ID. |

---

## 2. Background and motivation

Before the redesign the dashboard worked: values arrived from the backend and the heart animated. However, it looked unfinished and was hard to read in VR. A read-only audit on 2026-10-15, followed by a full analysis on 2026-10-21, also found behavioural defects:

- The heart animation did not reliably stop when monitoring stopped.
- Edit Mode showed sample values that looked like real readings.
- Two sensor condition fields were received but never displayed.

The redesign had four aims:

1. Produce a professional, readable VR medical interface suitable for an MSc project demonstration.
2. Make the display truthful, so that missing or stale data is never shown as a real measurement or as a critical condition.
3. Keep all protected components untouched: backend APIs, endpoint URLs, request/response formats, AI/ML logic, MediaPipe gesture recognition and gesture mappings.
4. Test in the laptop Unity Editor first, with Meta Quest 3 testing deferred.

The work followed an approval-gated process. Every project edit was preceded by read-only analysis, an exact file list, complete proposed code saved as review copies outside the project, and the user's explicit approval.

---

## 3. Original dashboard limitations

All values below were read from `Assets/Scenes/MainVR_PreHUD_Backup.unity` and the original scripts recovered from VS Code history.

| # | Limitation | Evidence |
|---|---|---|
| L1 | **Plain, grey appearance.** Two translucent dark-grey panels (`VitalsPanel` 475×600, `AIML_Panel` 450×500) contained plain white text with no colour coding. Titles were "Patient Vitals" and "AI Prediction". | All TMP font colours are white `(1,1,1,1)`. The panels use the built-in rounded sprite. |
| L2 | **Inconsistent text sizes.** All 18 text objects had TMP *Auto Size* enabled, so sizes varied between about 35 and 54. | `m_enableAutoSizing: 1` on 18 of 18 texts |
| L3 | **Very large, distant canvas.** The canvas measured 2000×1200 units at scale (0.002, 0.002, 0.001), about 4.0 m × 2.4 m. Panels were placed asymmetrically, at x = 40 and x = 1086. | `Dashboard` RectTransform in the backup scene |
| L4 | **Fragile hierarchy.** Each panel's `Content` (the rows) was a *child of the title text*, so moving or restyling the title also moved the rows. | Hierarchy: `VitalsPanel/Title/Content/...` |
| L5 | **Sample values looked like data.** In Edit Mode the texts showed "72 BPM", "98 %", "36.8 °C", "Normal", "Running", "NORMAL" and "99.9%". | `m_text` values in the backup scene |
| L6 | **No severity colours.** NORMAL, MILD, MODERATE and CRITICAL were all shown as white text. | `DashboardManager.cs` writes text only |
| L7 | **Missing sensor conditions.** The sensor API returns `heart_condition`, `spo2_condition` and `temp_condition`. `DashboardManager` parsed all three but only displayed `heart_condition`. | Original `DashboardManager.cs` (VS Code history `osQQ.cs`) |
| L8 | **Heart did not stop when monitoring stopped.** `heartbeat1.cs` used one variable, `bpm`, for both speed and pause (`StopHeart()` set `bpm = 0`). In the same one-second loop, `DashboardManager` called `StopHeart()` and then `SetHeartRate(72/90/110/140)` from the AI prediction, which overwrote the 0. The heart therefore kept beating unless the AI service was also down. | Original `heartbeat1.cs` (`EkgB.cs`), `DashboardManager.cs` order: status → prediction |
| L9 | **Default 72 BPM shown as if real.** The heart started beating at 72 BPM before any data arrived, and `ResumeHeart()` fell back to 72 BPM. | Original `heartbeat1.cs` |
| L10 | **Artificial-looking heart motion.** The beat was four separate linear scale steps (1.12×, 1.0×, 1.06×, 1.0×) joined by fixed waits. Each step started from wherever the previous one stopped, so motion could jump. The heart *grew* on each beat, whereas a real heart *contracts*. | Original `ScaleHeart()` / `HeartbeatRoutine()` |
| L11 | **No status indication.** Monitoring state appeared only as the word "running" or "stopped" in a table row. A backend outage showed "Disconnected" in the same row, with no visual distinction. | Original scene and `DashboardManager.cs` |
| L12 | **Camera background.** The XR camera used the default skybox (`m_ClearFlags: 1`), giving low contrast behind the panels. | Backup scene, XR `Main Camera` |

Problems discovered **during** the redesign, and how they were handled, are covered in Section 5.10.

---

## 4. Redesign objectives

These objectives were agreed in writing during the approval steps (decisions D1–D5 and E1–E4 in the session record).

| ID | Objective |
|---|---|
| O1 | Centre a prominent 3D heart, with vitals on the left, AI prediction on the right, status on top and controls/instructions at the bottom. |
| O2 | Severity colours: NORMAL green, MILD yellow, MODERATE orange, CRITICAL red. Empty, unknown or stale values are neutral grey with "PREDICTION UNAVAILABLE". |
| O3 | Unavailable data or a communication failure must **never** be shown as a critical medical condition. |
| O4 | A separate colour scheme for monitoring status: running blue, stopped grey, unavailable dark grey. Text labels accompany every colour. |
| O5 | The heart starts paused and silent. It beats only when the existing monitoring logic confirms monitoring is running and a valid prediction is available. It returns immediately to its resting scale when stopped. |
| O6 | Animation speed is not presented as the patient's measured heart rate. |
| O7 | Display `heart_condition` and `spo2_condition` (and `temp_condition`, which the API provides) exactly as received, with "Unavailable" when missing. |
| O8 | No duplicate `Heartbeat` components, no duplicate API polling, no new API client. |
| O9 | The redesign must be saved in the scene, so that it is visible in both Edit Mode and Play Mode. |
| O10 | Improve readability and sharpness without rendering the UI into a low-resolution texture. |
| O11 | Preserve all protected components and existing Inspector references. |

---

## 5. Final dashboard design

### 5.1 Overall design direction

The final design is a **dark "holographic" medical HUD** (head-up display):

- near-black navy background,
- dark translucent "glass" panels,
- cyan and electric-blue accents for structure,
- severity colours used only for clinical meaning.

It keeps the existing anatomical heart model (`Assets/Heart_3dmodel/Heart.fbx`) and stages it in the centre with a scan frame, two holographic rings, an orbit ring, a soft base glow and a cool rim light.

The design rule throughout is **"display, don't invent"**:

- Every number and label comes from text that `DashboardManager` already writes from the backend.
- Where Unity has no information (simulator status, voice commands), the dashboard says so instead of guessing.

### 5.2 Layout and panel arrangement

The canvas is 2000 × 1100 units at scale 0.001, so **1 canvas unit = 1 mm** and the HUD is about **2.0 m × 1.1 m**. It is saved about **1.6 m in front of the XR camera**, with its centre 0.1 m below eye level.

```
┌──────────────────────────── HudHeader (y = +490) ─────────────────────────────┐
│ HEALTH ANOMALY VR              [MONITORING] [BACKEND] [AI] [SIMULATOR]          │
│ AI-ASSISTED CARDIAC MONITORING                                                  │
└────────────────────────────────────────────────────────────────────────────────┘
┌ VitalsPanel (x≈−680, yaw −10°) ┐  ┌─ ScanFrame (y=+40) ─┐  ┌ AIML_Panel (x=+680, yaw +10°) ┐
│ PATIENT VITAL SIGNS            │  │ CARDIAC VISUALISATION│  │ AI PREDICTION                  │
│ ┌ HeartRateCard ────────────┐  │  │                      │  │ SEVERITY     [SeverityChip ]   │
│ │HEART RATE       CONDITION │  │  │   3D heart + rings   │  │ CONDITION    [ConditionChip]   │
│ │ 97  BPM   Mild Tachycardia│  │  │                      │  │ CONFIDENCE          99.9 %     │
│ └───────────────────────────┘  │  └──────────────────────┘  │ ▬▬▬▬▬▬▬▬▬▬▬▬ confidence bar     │
│ ┌ OxygenCard (SpO₂) ────────┐  │  ┌ SeverityBanner (y=−330)┐│                                │
│ └───────────────────────────┘  │  │ AI SEVERITY: CRITICAL  ││ AS RECEIVED FROM THE AI/ML     │
│ ┌ TemperatureCard ──────────┐  │  └────────────────────────┘│ SERVICE                        │
│ └───────────────────────────┘  │                            │                                │
└────────────────────────────────┘                            └────────────────────────────────┘
┌──────────────────────────── HudFooter (y = −492) ─────────────────────────────┐
│ [START MONITORING] [STOP MONITORING]  GESTURES THUMBS UP: START | OPEN PALM: STOP   VOICE: NOT CONFIGURED │
└────────────────────────────────────────────────────────────────────────────────┘
```

Panel geometry is 540 × 760 mm. The vitals panel is yawed −10° and the AI panel +10° (`PANEL_YAW_V2`), so both face the viewer.

> **Observation:** the final saved scene places `VitalsPanel` at x = −677, while the code sets x = −680. This is consistent with a manual 3 mm adjustment in the Editor when the scene was last saved at 01:25. The cause is **unverified** (see Section 11.4).

### 5.3 Patient vital-sign cards

There are three cards, `HeartRateCard`, `OxygenCard` and `TemperatureCard`, inside `VitalsPanel/VitalCards` (a `VerticalLayoutGroup`). Each card has:

| Element | Object | Style |
|---|---|---|
| Accent bar | `Accent` (6 mm wide) | Heart rate cyan `#22D3EE`, SpO₂ blue `#3B82F6`, temperature violet `#A78BFA`. These are deliberately different from the severity colours. |
| Label | `Label` | "HEART RATE", "SpO<sub>2</sub>" (rendered as SpO₂), "TEMPERATURE"; 22 mm bold |
| Value | `Value` | 84 mm bold white, for example "97" |
| Unit | `Unit` | 26 mm, for example "BPM", "%", "°C" |
| Sensor condition | `SensorCondition/Caption` + `SensorCondition/Value` | Caption "CONDITION" (20 mm); value 26 mm in neutral off-white `#E6F1FA`, or muted grey "Unavailable" |

**How a card gets its data.** `DashboardPresenter.UpdateVitalCard()` reads the text `DashboardManager` writes into its original fields, which are kept but hidden:

- `heartRateText` → `BPM`
- `spo2Text` → `SPO2_VALUE`
- `temperatureText` → `Temperature_value`

It splits the text at the last space ("97 BPM" → "97" + "BPM"). An empty value or `--` is shown as `--` / "NO DATA" in grey.

### 5.4 Anatomical heart presentation

- **Model:** the existing `Heart.fbx` instance `Heart (1)` under the `Heart` GameObject (which carries the `Heartbeat` component from `heartbeat1.cs`). No new model or texture was added. The model already used its colour, normal, metalness and roughness textures.
- **Staging** (`DashboardPresenter.StageHeart` / `PositionHeart`):
  - The model child is scaled so the heart is **0.46 m** tall (`heartHeight`). Its prefab-instance scale changed from 42.91 to 12.404548.
  - It is re-centred on the `Heart` pivot, so the beat contracts around the heart's own centre.
  - It is placed 0.18 m in front of the canvas, at the scan-frame centre (`HEART_Y = 40` mm).
- **Hologram** (`HeartHologram`, new root object):
  - `BaseRing` and `OuterRing` are thin cyan `LineRenderer` circles below the heart.
  - `OrbitRing` is tilted 72° and rotates slowly (12°/s), while the whole hologram rotates −6°/s.
  - `BaseGlow` is a quad with a radial-gradient texture.
  - All of these have shadows disabled.
- **Rim light** (`HeartRimLight`, new root object): one point light, colour (0.45, 0.8, 1.0), intensity 1.6, range 1.2 m, no shadows.
- **Severity banner** (`SeverityBanner`, below the heart): caption "AI SEVERITY", with the recognised level or "PREDICTION UNAVAILABLE" on the matching colour.

### 5.5 AI prediction panel

The panel re-uses the **existing** rows (`Severity Row`, `Condition Row`, `Confidence Row`) and value objects (`Severity_Value`, `Condition_value`, `Confidence_Value`), so `DashboardManager`'s Inspector references are unchanged. The changes are:

- Rows are reordered to Severity → Condition → Confidence.
- `Severity_Value` and `Condition_value` were moved into new rounded chips (`SeverityChip`, `ConditionChip`) that `SeverityColorizer` colours.
- A cyan `ConfidenceBar`/`Fill` follows the confidence percentage. It is hidden whenever `DashboardManager` hides the confidence row.
- `AiUnavailableNote` ("PREDICTION UNAVAILABLE") appears when `DashboardManager` has hidden all three AI rows, which is its existing behaviour on an AI request failure.
- A `SourceCaption` reads "AS RECEIVED FROM THE AI/ML SERVICE", stating that the values are not generated in Unity.

The backend's `anomaly_score`, `threshold`, `model` and `reason` fields are **not** shown. `DashboardManager` parses them into a local variable that the presentation layer cannot reach. Showing them would require changing protected code or adding a second request, and both were ruled out.

### 5.6 Severity colour scheme

See Section 12 for the full specification. In summary: NORMAL `#2ECC71` green, MILD `#F1C40F` yellow, MODERATE `#E67E22` orange, CRITICAL `#E74C3C` red, and unknown/empty/stale `#6B7280` neutral grey with "PREDICTION UNAVAILABLE".

### 5.7 Monitoring and connection indicators

The header shows four "pills", each with a coloured background, a dot and a text label:

| Pill | Driven by | States |
|---|---|---|
| `MonitoringPill` | `DashboardStatusBar` | LIVE MONITORING (blue `#3BA7FF`), MONITORING STOPPED (grey `#8A939E`), CONNECTING..., BACKEND DISCONNECTED, MONITORING STATUS UNAVAILABLE, VITALS UNAVAILABLE, AI PREDICTION UNAVAILABLE, STATUS UNAVAILABLE (all dark grey `#3A4048`) |
| `BackendPill` | `DashboardPresenter.UpdateServicePills` | BACKEND ONLINE (cyan `#22D3EE`), BACKEND CONNECTING (blue-grey `#5B6B82`), BACKEND OFFLINE (dark grey `#3A4048` with a red dot `#E74C3C`) |
| `AiPill` | `DashboardPresenter.UpdateServicePills` | AI ONLINE (cyan) or AI UNAVAILABLE (neutral grey `#6B7280`) |
| `SimulatorPill` | Fixed text | SIMULATOR NO FEED. The simulator's state is not exposed to Unity (`PublisherApi` only logs its responses), so it is not guessed. |

### 5.8 Typography and readability improvements

| Change | Before | After | Reason |
|---|---|---|---|
| Auto Size | On for all 18 texts | Off for every HUD text (`StyleText` sets `enableAutoSizing = false`) | Consistent, predictable sizes |
| Minimum text height | Effectively 15–22 mm in HUD v1 | **20 mm** minimum (`MIN_TEXT_SIZE`). Labels are 22–30 mm, values 38–84 mm. | v1 text was about 8–12 px tall in a 1080p Game view at 1.8 m |
| Letter spacing | Up to 8 | Capped at 5, and at 3 for text 26 mm or smaller | Wide tracking made small text harder to read |
| Panel borders | UGUI `Outline` effect (7 instances in v1) | **Removed (0 remain)** | `Outline` draws shifted copies of each shape, which looks like soft, doubled edges |
| Thin lines | 1 mm dividers | 3 mm dividers/accent lines, 6 mm corners | Lines thinner than a pixel shimmer |
| Text material | `LiberationSans SDF` default material | `Assets/Art/HUD/HudText_Mobile.mat` (TextMeshPro/Mobile/Distance Field) on **50** HUD texts | A cheaper SDF shader intended for Quest/Android, using the same font atlas |
| Viewing distance and panel angle | 1.8 m, 14–15° | 1.6 m, 10° | Larger angular size with gentler angles |
| Ellipsis | n/a | TMP warns that LiberationSans SDF has no "…" character and switches overflow to *Truncate* (30 warnings during the v2 upgrade) | Cosmetic only (see Section 17) |

**Not changed:** the project render settings. Both URP assets still have MSAA off (`m_MSAA: 1`), and `Assets/Settings/Mobile_RPAsset.asset` renders at `m_RenderScale: 0.8`. Changing them would affect the whole application and needed approval that was not given. Some residual edge softness in the Game view may therefore remain (see Section 17).

### 5.9 Heart animation (summary)

The beat is one continuous curve, recalculated every frame from the position within the beat (0 to 1):

1. a small atrial squeeze (1.5%),
2. the main ventricular contraction (4.5%) with a short hold,
3. smooth relaxation,
4. rest until the next beat.

The squeeze is stronger across the heart than along its vertical axis (ratio 0.6). The heart beats only when monitoring is confirmed and a prediction is current. Otherwise it returns to its resting scale on the same frame. Full details are in Section 14.

### 5.10 Edit Mode and Runtime behaviour, and problems solved during the redesign

| Problem | Cause (from code and logs) | Change made | Is it fixed? |
|---|---|---|---|
| **P1. Old grey dashboard still visible after the scripts were added** (user report, 2026-10-22 ~00:18) | The three reviewed scripts were in the project, and Unity compiled them at 00:13, but **no scene object used them**. `MainVR.unity` had zero references to their GUIDs. Attaching and restyling had been left to a manual Editor checklist that had not been carried out. | `DashboardPresenter.cs` was added. It attaches automatically to `DashboardManager`'s GameObject and builds the layout from the existing objects. | Superseded by P2's fix |
| **P2. Redesign appeared only in Play Mode** (user report, ~00:54) | `DashboardPresenter` built everything from `[RuntimeInitializeOnLoadMethod]`, `Awake` and `Start`, which run only in Play Mode. Objects created then exist only in memory and are discarded when Play stops. `MainVR.unity` was unchanged (`cb8fbb59…`). | (1) `DashboardPresenter` was refactored so `BuildLayout()` stores every created object as a serialized reference, and in Play Mode it only binds to the saved objects. (2) The Editor-only `DashboardHudInstaller.cs` builds the layout in the open `MainVR` scene and **saves it**, after backing up the original. | **Confirmed in the scene file:** the saved scene contains the HUD (`layoutBuilt: 1`, `layoutVersion: 2`) and every HUD object. Visual confirmation in the Scene view rests on the user's report. |
| **P3. Blurry, pixelated text and edges** (user report, ~01:09) | Text too small for the distance; `Outline` effects; sub-pixel lines; MSAA off and 0.8 render scale (project settings) | HUD v2 upgrade (Section 5.8) | **Partially.** Layout causes were removed (confirmed in the scene file). Render settings are unchanged. No objective sharpness measurement was recorded. |
| **P4. `heart_condition` / `spo2_condition` not shown** (user report, ~01:09) | `DashboardManager` parsed `spo2_condition` and `temp_condition` but never displayed them. HUD v1 showed only `heart_condition`. | Additive change to `DashboardManager.cs` (two optional fields set from the existing parsing), and a CONDITION line on every vital card | **Confirmed wiring:** fields assigned in the saved scene; responses containing all three conditions logged during Play. Visual display: user report only. |
| **P5. Unrealistic heart animation** (user report, ~01:09) | Uniform *growth* in four linear steps with fixed waits (Section 3, L10). `Heart.fbx` has no bones, blend shapes or animation clips, so mesh deformation was not possible. | `heartbeat1.cs` rewritten as a continuous two-phase contraction curve (Section 14) | **Partially.** Code compiled and reviewed. Visual quality accepted by the user, with no recorded measurement. |
| **P6. Heart did not pause when monitoring stopped** (found during analysis) | Section 3, L8 | Pause, hold, rate freshness and monitoring confirmation kept as separate states in `heartbeat1.cs` (Section 14) | **Partially.** Logic reviewed and compiled; gesture stop requests verified at HTTP level. A visual pause on stop was not recorded. |

**Edit Mode behaviour (final):**

- The saved HUD is visible.
- Every value shows a placeholder (`--`, "NO DATA", "Unavailable", "Prediction unavailable", "CONNECTING...") so no sample value can be mistaken for a reading.
- The heart is at its resting scale.

**Play Mode behaviour (final):**

- `DashboardPresenter.Awake()` resets the placeholders before `DashboardManager.Start()` sends its first request.
- It binds the vital cards to `DashboardManager`'s texts.
- After that it only mirrors text and refreshes the pills in `LateUpdate()`.
- `placeInFrontOfCamera` is **off**, so Play Mode shows the same position as Edit Mode.
- If a scene has no saved layout, the same layout is built temporarily for that Play session only. This is a fallback; it does not happen in `MainVR`.

---

## 6. System architecture

### 6.1 Component overview

```
                 ┌──────────────────── Unity: MainVR.unity ─────────────────────┐
                 │                                                               │
 MediaPipe       │  Solution {HandLandmarkerRunner} ──OnHandResult──► GestureManager {GestureDetector}
 webcam frames ─►│                                                       │ api (Inspector ref)
                 │                                                       ▼
                 │  HudFooter/StartButton, StopButton ──onClick──► BackendAPI {PublisherApi} ──POST──► :5050 /start, /stop
                 │                                                                                      │
                 │  Dashboard (world-space Canvas)                                                      │ forwards
                 │   ├─ DashboardManager  ──GET (1 s loop)──► :5000 /combined/latest, /publisher/status  ◄┘
                 │   │       │                         └────► :7070 /ml/latest
                 │   │       ├─ writes TMP texts / shows-hides AI rows
                 │   │       └─ calls Heartbeat.ResumeHeart / StopHeart / SetHeartRate
                 │   ├─ DashboardPresenter  (reads DashboardManager texts → cards, condition lines, pills)
                 │   ├─ SeverityColorizer   (reads severity/condition texts → chip + banner colours)
                 │   └─ DashboardStatusBar  (reads Heartbeat state + texts → monitoring pill, SetDisplayHold)
                 │                                                                                │
                 │  Heart {Heartbeat (heartbeat1.cs)} ◄─────────── SetDisplayHold ─────────────────┘
                 │   └─ Heart (1)  (Heart.fbx instance)        HeartHologram, HeartRimLight (staging)
                 └───────────────────────────────────────────────────────────────────────────────┘
```

**Two key architectural properties:**

1. **There is one data source.** Only `DashboardManager` (and `PublisherApi` for commands) talk to the network. The three presentation scripts make **no** network calls; they read what `DashboardManager` has already written.
2. **Monitoring state is not duplicated.** "Monitoring is running" is inferred only from `DashboardManager`'s own calls to `Heartbeat`, which happen only after successful API responses. The presentation scripts read that state through read-only properties. They never call `ResumeHeart()`, `StopHeart()` or `SetHeartRate()`.

### 6.2 How the Unity scene contains the redesigned dashboard

- The redesign lives **inside the existing `Dashboard` GameObject** (world-space Canvas, `m_RenderMode: 2`). It re-uses the existing `VitalsPanel` and `AIML_Panel` and adds new child objects.
- `Dashboard` now carries four scripts: the original `DashboardManager` plus the new `DashboardPresenter`, `SeverityColorizer` and `DashboardStatusBar`.
- The original vitals rows (`VitalsPanel/Content`) are **kept but deactivated**. `DashboardManager` still writes to them, and the cards mirror their text. This preserves all twelve original Inspector references.
- Two new top-level objects, `HeartHologram` and `HeartRimLight`, stage the heart.
- The XR camera (`XR Origin (VR)/Camera Offset/Main Camera`) clears to solid navy `#04070D`.

### 6.3 Script execution order within a frame

1. `DashboardManager`'s coroutine (resumed by Unity during the frame) writes texts and calls `Heartbeat` methods when a response arrives.
2. `Heartbeat.Update()` decides whether to beat and sets the heart's scale.
3. In `LateUpdate()`, which runs after all `Update`s and coroutine steps, the three presentation scripts read the values written in steps 1–2. They therefore always display the latest data. `DashboardStatusBar` applies the display hold, which takes effect from the next frame.

### 6.4 Gesture and voice functionality

- **Gestures (preserved, unchanged).**
  - `HandLandmarkerRunner.OnHandResult` (a static event in the MediaPipe sample runner, present before the redesign) feeds `GestureDetector.DetectGesture()`.
  - A thumbs-up held stable for 8 frames calls `PublisherApi.StartPublisher()`; an open palm calls `PublisherApi.StopPublisher()`.
  - Both files are byte-identical to their VS Code history versions (`GestureDetector.cs` dated 2026-08-02, `PublisherApi.cs` dated 2026-08-06).
  - The `GestureDetector.api` reference still points to `BackendAPI`.
- **On-screen buttons (new).** `StartButton` and `StopButton` have saved persistent click listeners on the **same** `PublisherApi.StartPublisher` / `StopPublisher` methods on `BackendAPI` (target fileID `670406164`). They therefore send exactly the same requests as the gestures.
- **Voice commands: none exist in the Unity project.** A search of all C# files in `Assets/` and the embedded MediaPipe package for `Microphone`, `KeywordRecognizer`, `DictationRecognizer`, `PhraseRecognition`, `SpeechRecognizer`, Whisper, Wit.ai and Voice SDK found no implementation. `Packages/manifest.json` contains no speech package. The footer therefore reads "VOICE: NOT CONFIGURED". *If voice control exists outside this Unity project, it was not found and is not documented here.*

### 6.5 Communication with the backend

Unity uses `UnityWebRequest` over plain HTTP to `127.0.0.1`. Plain HTTP is allowed on Android by the existing Player setting `insecureHttpOption: 2`. Endpoints and data formats are covered in Section 7.

---

## 7. Backend-to-Unity data flow

### 7.1 Verified endpoints

Each URL was read from the Unity source and matched to a route definition in the active backend copy on 2026-10-23.

| Purpose | Unity script and method | Method | URL (from source) | Backend route | Port correct? |
|---|---|---|---|---|---|
| Sensor data | `DashboardManager.GetLatestData()` | GET | `http://127.0.0.1:5000/api/v1/combined/latest` | `ar-vr-IOMT/API project/app.py:199`, `get_latest_combined()` | Yes (`app.run(... port=5000)`, line 235) |
| Publisher status | `DashboardManager.GetPublisherStatus()` | GET | `http://127.0.0.1:5000/api/v1/publisher/status` | `ar-vr-IOMT/API project/app.py:31`, `publisher_status()` | Yes |
| AI prediction | `DashboardManager.GetMLPrediction()` | GET | `http://127.0.0.1:7070/api/v1/ml/latest` | `AI ML IOMT/app.py:99-103`, `latest_prediction()` | Yes (`port=7070`, line 189) |
| Start simulator | `PublisherApi.StartSimulator()` (via `StartPublisher()`) | POST, body `{"selection":"3"}`, `Content-Type: application/json` | `http://127.0.0.1:5050/start` | `ar-vr-IOMT/simulator/app.py:194` | Yes (`port=5050`, line 302) |
| Stop simulator | `PublisherApi.StopSimulator()` (via `StopPublisher()`) | POST (empty form) | `http://127.0.0.1:5050/stop` | `ar-vr-IOMT/simulator/app.py:252` | Yes |

**Conclusion:** the five previously identified endpoints are still exactly the endpoints the final project uses. The URLs are hard-coded constants:

- `BACKEND_BASE_URL` and `ML_BASE_URL` in `DashboardManager.cs`, lines 72–79,
- `BASE_URL` in `PublisherApi.cs`.

The redesign did not change them.

**About the port 7070 change.** The ML URL had previously pointed to port 8000, which PostgreSQL now occupies. The user changed it to 7070 on 2026-10-21 at about 23:59 IST (VS Code history entry `Z001.cs`), after the backend's `AI ML IOMT/app.py` had been changed to `port=7070`. That file's timestamp is 2026-10-21 19:13 IST, and `git diff` shows only the port lines and two printed URLs changed. The user made both changes; they are not part of the dashboard redesign. Both changes came before the first redesign edit (2026-10-22 00:10).

**How a start command reaches the sensor API.** The simulator's `/start` handler calls the sensor API's `POST /api/v1/publisher/start`, and `/stop` calls `POST /api/v1/publisher/stop`. This changes the `publisher_running` flag that `/api/v1/publisher/status` reports. Unity never calls the `/api/v1/publisher/start|stop` routes directly.

### 7.2 Polling loop

`DashboardManager.UpdateDashboard()` runs one coroutine for the whole lifetime of the scene:

```
loop forever:
    GetLatestData()        // GET :5000/api/v1/combined/latest
    GetPublisherStatus()   // GET :5000/api/v1/publisher/status
    GetMLPrediction()      // GET :7070/api/v1/ml/latest
    wait 1 second
```

The requests run one after another and have no explicit timeout. This polling loop is unchanged.

### 7.3 Sensor response → vital signs and conditions

`/api/v1/combined/latest` returns the most recent record the simulator posted (`combined_store[-1]`), or `{}` if none has been stored. An example captured in the Unity log during Play Mode:

```json
{"heart_condition": "Severe Tachycardia", "heart_rate": 200, "spo2": 80.0,
 "spo2_condition": "Moderate Hypoxemia", "temp_condition": "High Fever", "temperature": 39.1}
```

All six fields are **top-level** JSON keys, parsed by `JsonUtility.FromJson<CombinedData>()`.

| Field | `CombinedData` member | Written by `DashboardManager` to | Displayed by the HUD as |
|---|---|---|---|
| `heart_rate` | `float heart_rate` | `heartRateText` (`BPM` object) as `heart_rate.ToString("F0") + " BPM"` | `HeartRateCard` value "200" + unit "BPM" |
| `spo2` | `float spo2` | `spo2Text` (`SPO2_VALUE`) as `ToString("F1") + " %"` | `OxygenCard` "80.0" + "%" |
| `temperature` | `float temperature` | `temperatureText` (`Temperature_value`) as `ToString("F1") + " °C"` | `TemperatureCard` "39.1" + "°C" |
| `heart_condition` | `string heart_condition` | `heartConditionText` (`VitalsPanel/.../PredictionRow/Condition`), as received | `HeartRateCard/SensorCondition/Value` |
| `spo2_condition` | `string spo2_condition` | **new** `spo2ConditionText` (`Spo2Condition_value`), as received | `OxygenCard/SensorCondition/Value` |
| `temp_condition` | `string temp_condition` | **new** `temperatureConditionText` (`TempCondition_value`), as received | `TemperatureCard/SensorCondition/Value` |

On a request failure, `DashboardManager` writes `--` to all six texts. The cards then show `--` / "NO DATA" and the condition lines show "Unavailable".

The condition values observed in the logs after the redesign included:

- `heart_condition`: Normal, Mild Tachycardia, Mild Bradycardia, Severe Tachycardia, VFib Zone
- `spo2_condition`: Normal, Acceptable Low, Mild Hypoxemia, Moderate Hypoxemia, Severe Hypoxemia
- `temp_condition`: Normal, Low-grade Fever, Fever, High Fever

The dashboard displays these strings **exactly as received**. It does not derive them from the numbers.

### 7.4 Publisher status response → monitoring state

`/api/v1/publisher/status` returns `{"status": "running"}` or `{"status": "stopped"}`. `DashboardManager.GetPublisherStatus()`:

- writes the status string to `publisherText` (`Publisher_status`, now hidden),
- calls `heart.ResumeHeart()` if it equals `"running"`, otherwise `heart.StopHeart()`,
- on a request failure, writes `"Disconnected"` and calls **neither** method.

The redesign uses these existing calls as its only source of truth for monitoring (Section 8.3).

### 7.5 AI prediction response → prediction and severity

`/api/v1/ml/latest` returns the contents of `AI ML IOMT/latest_result.json`, written by the AI service's prediction worker. If that file is missing or being rewritten, it returns HTTP 404, 503 or 500. A current example (2026-10-22 09:43, `cycle` 85):

```json
{"anomaly_detected": true, "anomaly_score": 3.153354, "threshold": 0.095876,
 "severity_ratio": 32.890033, "condition": "CRITICAL", "predicted_severity": "CRITICAL",
 "confidence_score": 99.9, "model": "LSTM Autoencoder", "reason": "…", "timestamp": "…", "cycle": 85,
 "heart_rate": 97.4, "spo2": 95.1, "temperature": 37.2}
```

`DashboardManager.GetMLPrediction()` behaviour is **unchanged by the redesign**:

| Field | Existing behaviour |
|---|---|
| `condition` | If non-empty: show `Condition Row` and write `conditionText` (`Condition_value`). Otherwise hide the row. |
| `predicted_severity` | If non-empty: show `Severity Row`, write `severityText` (`Severity_Value`), and call `heart.SetHeartRate(72/90/110/140)` for normal/mild/moderate/critical (case-insensitive), or 72 for anything else. Otherwise hide the row. |
| `confidence_score` | If > 0: show `Confidence Row` and write `"{F1} %"`. Otherwise hide it. |
| Request failure (including 404/503/500) | Log a warning; hide all three rows. |
| `anomaly_detected`, `anomaly_score`, `severity_ratio`, `threshold`, `model` | Parsed into the local `MLPrediction` object but not displayed (unchanged) |

The redesign then reads these rows and texts:

- `SeverityColorizer` colours the chips and the banner.
- `DashboardPresenter` shows the confidence bar, the "PREDICTION UNAVAILABLE" note and the AI pill.
- `DashboardStatusBar` decides whether monitoring is fully LIVE.

**The redesign did not change the backend or the prediction logic.** Every backend file's modification time is earlier than the first redesign edit. The uncommitted backend changes shown by `git status` (in `app.py`, `adapter.py`, `dataset.py`, `definition.py`, `model.py`, `processor.py`, `requirements.txt`) are dated between 2026-09-23 and 2026-10-21 19:13 IST. The redesign sessions began at 2026-10-21 22:13 IST.

---

## 8. Detailed implementation of each relevant script

### 8.1 `Assets/Scripts/DashboardManager.cs` (modified, additive only)

**Role:** the single network client for the dashboard and the owner of all displayed data. Class `DashboardManager : MonoBehaviour`, with data classes `CombinedData`, `PublisherStatus` and `MLPrediction`.

**Change (2026-10-22 ~01:12), confirmed by diff against VS Code history `osQQ.cs`:**

```csharp
[Header("Sensor Conditions")]
public TMP_Text spo2ConditionText;
public TMP_Text temperatureConditionText;
// in the failure branch of GetLatestData():
if (spo2ConditionText != null) spo2ConditionText.text = "--";
if (temperatureConditionText != null) temperatureConditionText.text = "--";
// after successful parsing:
if (spo2ConditionText != null) spo2ConditionText.text = data.spo2_condition;
if (temperatureConditionText != null) temperatureConditionText.text = data.temp_condition;
```

Both fields are optional; the null checks keep scenes without them working. They are filled from the **existing** request and parsing, with no new request, endpoint or loop.

The only other difference from the August version is the port 7070 line, which the user changed (Section 7.1).

**Interfaces relied upon:**

- `Heartbeat.ResumeHeart()`, `StopHeart()`, `SetHeartRate(float)`
- 14 Inspector references: the original 12 plus the 2 new ones

### 8.2 `Assets/Scripts/heartbeat1.cs` (rewritten; class name `Heartbeat` unchanged)

**Role:** animates the heart and holds the monitoring-confirmation state. The full design is in Section 14. The public interface is:

| Member | Kind | Purpose |
|---|---|---|
| `bpm` | public field | Animation speed only. A severity indicator (72/90/110/140), **not** the measured heart rate. |
| `contractionDepth` (0.045), `atrialDepth` (0.015), `longAxisRatio` (0.6) | public, `[Range]` | Contraction shape |
| `confirmationTimeout` (3 s) | public | How long a status report or prediction counts as current |
| `heartbeatAudio`, `lubClip`, `dubClip` | public, optional | Audio hooks. None assigned; no audio asset exists in the project. |
| `firstBeatScale`, `secondBeatScale`, `beatDuration`, `gapBetweenBeats` | public, under "Legacy" | Kept so existing serialized data still loads; **not used** |
| `SetHeartRate(float)`, `StopHeart()`, `ResumeHeart()` | public methods | **Same names and signatures** as the original |
| `SetDisplayHold(bool)` | public method (new) | Lets the display hold the heart still; it can never resume it |
| `HasStatusReport`, `IsStatusFresh`, `IsMonitoringConfirmed`, `IsStopReported`, `HasFreshPrediction` | read-only properties (new) | Expose the confirmation state to the display scripts |

### 8.3 `Assets/Scripts/UI/DashboardStatusBar.cs` (new)

**Role:** the monitoring status pill, and the decision whether the heart may beat. Class `DashboardStatusBar : MonoBehaviour`, on `Dashboard`. It makes **no network calls**, stores no monitoring state of its own, and never calls `ResumeHeart`, `StopHeart` or `SetHeartRate`. Its file is byte-identical to the reviewed copy (SHA-256 prefix `8cdefaa67672d286`).

In `LateUpdate()`, `EvaluateState()` checks these conditions in order. The first match wins, and **every state except LIVE MONITORING holds the heart**:

| # | Condition | Label | Colour |
|---|---|---|---|
| 1 | `heart` reference missing | STATUS UNAVAILABLE | dark grey `#3A4048` |
| 2 | `publisherText` equals "Disconnected" (existing failure output) | BACKEND DISCONNECTED | dark grey |
| 3 | `!heart.HasStatusReport` (no status report yet) | CONNECTING... | dark grey |
| 4 | `!heart.IsStatusFresh` (no report for more than 3 s) | MONITORING STATUS UNAVAILABLE | dark grey |
| 5 | `heart.IsStopReported` (latest fresh report was a stop) | MONITORING STOPPED | grey `#8A939E` |
| 6 | `!heart.IsMonitoringConfirmed` | MONITORING STATUS UNAVAILABLE | dark grey |
| 7 | `heartRateText` empty or `--` | VITALS UNAVAILABLE | dark grey |
| 8 | prediction stale, severity row hidden, or severity not one of the four levels | AI PREDICTION UNAVAILABLE | dark grey |
| 9 | otherwise | LIVE MONITORING | blue `#3BA7FF` |

It then calls `heart.SetDisplayHold(hold)`, but only when the hold value changes.

**Safety property:** text can only make the dashboard *more cautious*. "Running" is never read from text. It comes only from `Heartbeat.IsMonitoringConfirmed`, which requires a `ResumeHeart()` call from `DashboardManager` within the last 3 seconds, and `DashboardManager` makes that call only after a successful `"running"` response. So changing the `Publisher_status` label by hand cannot make the dashboard report LIVE or restart the heart.

**References (all assigned in the saved scene):** `publisherText` → `Publisher_status`, `heartRateText` → `BPM`, `severityRow` → `Severity Row`, `severityText` → `Severity_Value`, `heart` → `Heart`, and `statusBackground` / `statusDot` / `statusLabel` → `MonitoringPill` / `Dot` / `Label`.

### 8.4 `Assets/Scripts/UI/SeverityColorizer.cs` (new)

**Role:** display-only colouring of the AI severity and condition values and of the centre banner. Class `SeverityColorizer : MonoBehaviour` with `public enum Level { Unknown, Normal, Mild, Moderate, Critical }`, on `Dashboard`. Byte-identical to the reviewed copy (`5d968f4bfbe810ed`).

- `LateUpdate()`:
  - `fresh = heart == null || heart.HasFreshPrediction`.
  - Each value is read with `ReadLevel()`, which returns `Unknown` unless the prediction is fresh, `DashboardManager` is showing the row, and the text is a recognised level.
  - The chip is coloured with `LevelColor()`. Text on a coloured chip is dark `#10141A`; on grey it is white.
  - The banner shows `LevelLabel()`: "NORMAL", "MILD", "MODERATE", "CRITICAL" or "Prediction unavailable". The banner's TMP *UpperCase* style displays this as "PREDICTION UNAVAILABLE".
- `ParseLevel()` / `TextEquals()`: a case-insensitive comparison that ignores surrounding spaces and does not allocate memory. Anything other than the four words returns `Unknown`.
- `LevelColor`, `LevelLabel`, `ParseLevel` and `TextEquals` are `public static` and shared with `DashboardStatusBar` and `DashboardPresenter`. This keeps one definition of "recognised severity".

**References (all assigned):** `severityRow`, `severityText` (`Severity_Value`), `severityChip` (`SeverityChip`), `conditionRow`, `conditionText` (`Condition_value`), `conditionChip` (`ConditionChip`), `bannerBackground` (`SeverityBanner`), `bannerText` (`BannerText`), `heart` (`Heart`).

### 8.5 `Assets/Scripts/UI/DashboardPresenter.cs` (new, 1,903 lines)

**Role:** builds the HUD once, saves it in the scene through the installer, and in Play Mode mirrors `DashboardManager`'s values into the HUD. Class `DashboardPresenter : MonoBehaviour`, `[DisallowMultipleComponent]`, on `Dashboard`, with nested serializable classes `VitalCard` and `StatusPill`.

| Area | Methods | What it does |
|---|---|---|
| Build (once) | `BuildLayout()` → `BuildCanvas`, `BuildHeader`, `BuildVitalsPanel`, `BuildPredictionPanel`, `BuildCentre`, `BuildFooter`, `StageHeart`, `AttachDisplayScripts` | Restyles existing panels and rows, creates new HUD objects, sets the camera background, places the canvas, stages the heart, attaches and wires the two display scripts. Sets `layoutBuilt = true`, `layoutVersion = 1`, then calls `UpgradeLayout`. |
| Upgrade v1 → v2 | `UpgradeLayout()` → `CreateConditionSources`, `RebuildConditionLines`, `ApplyTypography`, `ApplyLineWeights` | Removes all `Outline` effects, adds the hidden `Spo2Condition_value`/`TempCondition_value` source texts and assigns them to `DashboardManager`, adds a CONDITION line to each card, applies the typography rules and the mobile text material, thickens lines, sets 10° panel yaw and 1.6 m distance. Sets `layoutVersion = 2`. |
| Play Mode start | `Awake()` | Checks required references (`HasRequiredReferences`), builds or upgrades only if needed, sets placeholders, binds cards to sources, `AttachDisplayScripts()`, `WireButtonsAtRuntime()` (only if a button has no saved listener) |
| Every frame | `LateUpdate()` → `UpdateVitalCard` ×3, `UpdateCondition` ×3, `UpdateConfidence`, `UpdateAiNote`, `UpdateServicePills`; rotates the hologram rings | Reassigns text only when the source string object changes (`ReferenceEquals`), so it does not allocate memory every frame |
| Fallback | `[RuntimeInitializeOnLoadMethod(AfterSceneLoad)] Install()` / `AttachToDashboards()` | Adds a presenter at Play start to any `DashboardManager` without one. In `MainVR` it is already saved, so nothing is added. |
| Safety helpers | `DestroyGameObject`, `DestroyComponent` | Use `DestroyImmediate` in the Editor and `Destroy` in Play Mode |

**How it handles existing references:** it never reassigns `DashboardManager`'s original 12 references. It only *fills* the two new optional fields, and only when they are empty. In `AttachDisplayScripts()` it fills colorizer and status-bar fields only if they are null, so manual Inspector assignments win.

**Saved state (from the scene file):** `layoutBuilt: 1`, `layoutVersion: 2`, `placeInFrontOfCamera: 0`, `viewingDistance: 1.6`, `verticalOffset: -0.1`, `heartHeight: 0.46`, `heartForwardOffset: 0.18`. All 30 serialized object references (cards, condition values, confidence bar, note, four pills, banner, hologram, orbit ring, rim light, two buttons) are assigned.

### 8.6 `Assets/Editor/DashboardHudInstaller.cs` (new, Editor only)

**Role:** writes the HUD into the saved scene. A `static class DashboardHudInstaller` marked `[InitializeOnLoad]`. It is in an `Editor` folder, so it compiles into `Assembly-CSharp-Editor` and is **excluded from builds**.

- `AutoInstall()` runs once after each script reload, through `EditorApplication.delayCall`. It acts only if **all** of these hold:
  - the Editor is not playing or about to play, compiling or updating,
  - the active scene is `Assets/Scenes/MainVR.unity`,
  - a `DashboardManager` exists,
  - the HUD is missing or out of date,
  - the scene has **no unsaved changes** (otherwise it logs a warning and stops).
- `Install()`:
  1. copies `MainVR.unity` to `MainVR_PreHUD_Backup.unity` if no backup exists,
  2. creates the hologram assets (`CreateHologramAssets`),
  3. adds the presenter and calls `BuildLayout()`,
  4. records the heart model's prefab-instance overrides,
  5. saves the button listeners (`WireButtons`, using `UnityEventTools.AddPersistentListener`),
  6. saves the scene.
- `Upgrade()`: copies the scene to `MainVR_HUDv1_Backup.unity` if no copy exists, calls `UpgradeLayout()` with `CreateTextMaterial()`, and saves.
- `CreateTextMaterial()`: copies the dashboard font's material and switches it to the `TextMeshPro/Mobile/Distance Field` shader. The result is `Assets/Art/HUD/HudText_Mobile.mat`.
- A menu item, **Tools → Health Dashboard → Install HUD In Open Scene**, runs the same steps manually.

**Run evidence (Editor-prev.log):**

- Line 59220: `[Dashboard HUD] HUD installed and saved in Assets/Scenes/MainVR.unity. Original kept at Assets/Scenes/MainVR_PreHUD_Backup.unity.`
- Line 64199: `[Dashboard HUD] HUD upgraded and saved in Assets/Scenes/MainVR.unity. Previous version kept at Assets/Scenes/MainVR_HUDv1_Backup.unity.`

**Current effect:** the HUD is installed at version 2, so `AutoInstall()` now returns immediately on every reload and changes nothing.

### 8.7 Unchanged scripts that remain connected

| File | Class | Role | Verified unchanged |
|---|---|---|---|
| `Assets/Scripts/PublisherApi.cs` | `PublisherApi` | POST `/start` and `/stop` to port 5050 | Identical to VS Code history (`jx57.cs`); timestamp 2026-08-06 |
| `Assets/Scripts/GestureDetector.cs` | `GestureDetector` | MediaPipe gesture → `PublisherApi` | Identical to VS Code history (`7SWZ.cs`); timestamp 2026-08-02 |
| `Assets/MediaPipeUnity/**`, `Packages/com.github.homuler.mediapipe` | MediaPipe | Hand landmark detection | No file modified after 2026-10-21 12:00 |

---

## 9. Complete list of new files

Only files with **direct evidence** of creation during the redesign are listed: absence from the original scene and project state, the session record of their creation, the Unity installer log, and timestamps of 2026-10-22. Full detail and checksums are in `Health_Anomaly_VR_Dashboard_File_Change_Inventory.md`.

| # | Project-relative path | Purpose | Main classes / contents | Integration | Runtime or Editor |
|---|---|---|---|---|---|
| N1 | `Assets/Scripts/UI/SeverityColorizer.cs` | Severity colours for chips and banner | `SeverityColorizer`, `SeverityColorizer.Level` | Component on `Dashboard`; reads `DashboardManager`'s AI texts and rows | **Runtime** |
| N2 | `Assets/Scripts/UI/DashboardStatusBar.cs` | Monitoring pill; heart display hold | `DashboardStatusBar` | Component on `Dashboard`; reads `Heartbeat` state; calls `SetDisplayHold` | **Runtime** |
| N3 | `Assets/Scripts/UI/DashboardPresenter.cs` | HUD builder, upgrader and value mirror | `DashboardPresenter`, `VitalCard`, `StatusPill` | Component on `Dashboard`; holds all saved HUD references | **Runtime** (build methods also called from the Editor) |
| N4 | `Assets/Editor/DashboardHudInstaller.cs` | Saves the HUD into `MainVR.unity` | `DashboardHudInstaller` (static, `[InitializeOnLoad]`) | Calls `DashboardPresenter.BuildLayout` / `UpgradeLayout`; menu item | **Editor only** (not in builds) |
| N5 | `Assets/Art/HUD/HudHologramLine.mat` | Material for the three hologram rings | Shader `Sprites/Default` (built-in) | Used by 3 `LineRenderer`s in `HeartHologram` | **Runtime** (scene reference) |
| N6 | `Assets/Art/HUD/HudHologramGlow.mat` | Material for the base glow quad | `Sprites/Default`, texture N7, colour (0.13, 0.83, 0.93, 0.45) | `HeartHologram/BaseGlow` | **Runtime** |
| N7 | `Assets/Art/HUD/HudRadialGlow.asset` | 64×64 RGBA32 radial-gradient texture | `Texture2D` generated by `CreateRadialTexture()` | Used by N6 | **Runtime** |
| N8 | `Assets/Art/HUD/HudText_Mobile.mat` | Mobile SDF text material | Shader `TextMeshPro/Mobile/Distance Field`, LiberationSans SDF atlas | Used by 50 HUD texts | **Runtime** |
| N9 | `Assets/Scenes/MainVR_PreHUD_Backup.unity` | Byte-identical backup of the original scene | Scene (`cb8fbb59…`) | Not in build list; reference only | Neither (backup) |
| N10 | `Assets/Scenes/MainVR_HUDv1_Backup.unity` | Backup of the HUD v1 scene before the v2 upgrade | Scene (`bbd3c9a2…`) | Not in build list; reference only | Neither (backup) |
| N11 | `.meta` files for N1–N10, plus the folder metas `Assets/Scripts/UI.meta`, `Assets/Editor.meta`, `Assets/Art.meta`, `Assets/Art/HUD.meta` | Unity asset IDs (GUIDs) | n/a | Scene references depend on the script and material GUIDs | Required for N1–N8 |

**No fonts, TMP font assets, textures (other than N7), models, audio clips, prefabs or packages were added.** The HUD re-uses the existing `LiberationSans SDF` font asset and `Heart.fbx`.

---

## 10. Complete list of modified files

| # | Path | Modified? | What changed | Why | Affects | Relies on |
|---|---|---|---|---|---|---|
| M1 | `Assets/Scenes/MainVR.unity` | **Yes** (confirmed: 153,634 B `cb8fbb59…` → 410,012 B `9b36e14a…`) | HUD objects, components, references, heart staging, camera background (Section 11) | Make the redesign persistent (O9) | Appearance, scene configuration, data display wiring | All script GUIDs; `DashboardManager` references; `PublisherApi` on `BackendAPI` |
| M2 | `Assets/Scripts/heartbeat1.cs` | **Yes** (confirmed: original from VS Code history `EkgB.cs`; final `209c744d…`) | Rewritten: separate pause, hold, rate and confirmation state; continuous contraction curve; optional audio hooks | Fix L8–L10; meet O5/O6 | Animation, status handling | Called by `DashboardManager`; read by the display scripts |
| M3 | `Assets/Scripts/DashboardManager.cs` | **Yes** (confirmed by diff against `osQQ.cs`) | (a) Redesign: two optional condition fields plus six lines. (b) **User's own change, not part of the redesign:** ML port 8000 → 7070 | (a) O7; (b) the AI service moved to 7070 | Data display (sensor conditions) | `Heartbeat` public methods; TMP texts |
| M4 | `Assembly-CSharp.csproj`, `Assembly-CSharp-Editor.csproj` (project root) | Yes (regenerated by Unity at 00:25 / 01:01) | IDE project files listing the new scripts | Generated automatically | Code editor only | n/a |
| M5 | `Library/…` (including `ScriptAssemblies/*.dll`) | Yes (Unity cache) | Compiled assemblies, import cache | Generated automatically | n/a | n/a |

**Inspected but not modified:**

- `Assets/Scripts/PublisherApi.cs`, `Assets/Scripts/GestureDetector.cs`
- `Assets/MediaPipeUnity/**` (including `HandLandmarkerRunner.cs`)
- `Assets/Heart_3dmodel/Heart.fbx` and its `.meta`
- `Assets/Settings/Mobile_RPAsset.asset` and `PC_RPAsset.asset` (dated 2026-08-04 and 2025-10-14)
- `Assets/Scenes/MainVR.unity.meta` (dated 2026-08-01, so the scene GUID is unchanged)
- every file under `ProjectSettings/` and `Packages/` (none modified after 2026-10-21 12:00)
- all backend files

**Proposed but not applied:**

- MSAA 4× and render scale 1.0 in `Mobile_RPAsset.asset` (awaiting approval)
- heartbeat audio clips (deferred)
- a fix for the TMP ellipsis warning (offered, not requested)

---

## 11. Unity scene and Inspector changes

All values were read from the saved scene files on 2026-10-23.

### 11.1 `Dashboard` canvas and components

| Property | Original | Final |
|---|---|---|
| Size × scale | 2000 × 1200, scale (0.002, 0.002, 0.001), about 4.0 × 2.4 m | 2000 × 1100, scale 0.001, about 2.0 × 1.1 m |
| Local position | (0.695, −0.415, −1.579) | (0, 0, −1.83) in front of the XR camera |
| Components | Canvas (World Space), CanvasScaler, GraphicRaycaster, `DashboardManager` | the same, plus `DashboardPresenter`, `SeverityColorizer`, `DashboardStatusBar` (one each) |
| `VitalsPanel` | (40, −40), 475 × 600, no rotation, title "Patient Vitals" | (−677, −10), 540 × 760, yaw −10°, title "PATIENT VITAL SIGNS", 3 vital cards |
| `AIML_Panel` | (1086, −40), 450 × 500, title "AI Prediction" | (680, −10), 540 × 760, yaw +10°, title "AI PREDICTION", chips, confidence bar |
| `VitalsPanel/Content` (original rows) | active, nested under `Title` | moved under the panel, **deactivated**, still written by `DashboardManager` |

### 11.2 Objects added inside `Dashboard`

`HudHeader` (`AccentLine`, `AppTitle`, `AppSubtitle`, `StatusPills` → `MonitoringPill`, `BackendPill`, `AiPill`, `SimulatorPill`, each with `Dot` and `Label`); `VitalCards` (`HeartRateCard`, `OxygenCard`, `TemperatureCard`, each with `Accent`, `Label`, `Value`, `Unit`, `SensorCondition/Caption`, `SensorCondition/Value`); `TitleAccent` and `Divider` per panel; `SeverityChip`, `ConditionChip`, `ConfidenceBar/Fill`, `SourceCaption`, `AiUnavailableNote`; `ScanFrame` (8 `Corner` images and `FrameLabel`); `SeverityBanner` (`BannerText`, `BannerCaption`); `HudFooter` (`StartButton`, `StopButton`, `GestureHint`, `VoiceHint`); and the hidden source texts `Spo2Condition_value` and `TempCondition_value` in `PredictionRow`.

### 11.3 Changes outside `Dashboard`

| Object | Change |
|---|---|
| `Heart` | Position (1.141, 0.494, −1.059) → (0.22, −0.142, −2.01). Scale unchanged at 1. The `Heartbeat` component's new fields are serialized with their defaults. Legacy `firstBeatScale` is 1.07 (written by an earlier presenter version; unused). |
| `Heart/Heart (1)` (`Heart.fbx` prefab instance) | Override scale 42.91 → 12.404548; local position re-centred to about (0.0097, 0.0008, 0.0102) |
| `HeartHologram` (new root) | `BaseRing`, `OuterRing`, `OrbitRing` (`LineRenderer`, `HudHologramLine.mat`), `BaseGlow` (quad, `HudHologramGlow.mat`) |
| `HeartRimLight` (new root) | Point light, intensity 1.6, range 1.2, shadows off |
| `XR Origin (VR)/Camera Offset/Main Camera` | Clear flags Skybox (1) → Solid Color (2); background `(0.0157, 0.0275, 0.0510, 1)` = `#04070D` |
| `Main Camera` (the inactive, leftover one) | Unchanged |
| `Main Canvas` (MediaPipe prefab instance) | 12 RectTransform override values (`AnchorMin.y`, `AnchorMax.y`, `AnchoredPosition`) on three child elements were re-recorded when the scene was saved. Unity's layout system recalculates these on any save. No component, setting or reference changed. (Recorded in the comparison after the v1 install; not re-run on the final scene.) |

### 11.4 Inspector references in the final scene

| Component | Field | Points to |
|---|---|---|
| `DashboardManager` | `heart` | `Heart` (`Heartbeat`) |
| | `heartRateText`, `spo2Text`, `temperatureText` | `BPM`, `SPO2_VALUE`, `Temperature_value` |
| | `heartConditionText` | `VitalsPanel/.../PredictionRow/Condition` |
| | **`spo2ConditionText`** (new) | `Spo2Condition_value` |
| | **`temperatureConditionText`** (new) | `TempCondition_value` |
| | `publisherText` | `Publisher_status` |
| | `conditionRow`, `severityRow`, `confidenceRow` | `Condition Row`, `Severity Row`, `Confidence Row` |
| | `conditionText`, `severityText`, `confidenceText` | `Condition_value`, `Severity_Value`, `Confidence_Value` |
| `GestureDetector` (on `GestureManager`) | `api` | `BackendAPI` (`PublisherApi`), unchanged |
| `StartButton` / `StopButton` | `onClick` (persistent) | `BackendAPI` → `PublisherApi.StartPublisher` / `StopPublisher` |
| `SeverityColorizer`, `DashboardStatusBar`, `DashboardPresenter` | all fields | assigned (Sections 8.3–8.5); **no null or broken references** |

**Counts in the final scene:**

- exactly **one** each of `DashboardManager`, `Heartbeat`, `DashboardPresenter`, `SeverityColorizer`, `DashboardStatusBar`, `GestureDetector`, `PublisherApi` and `HandLandmarkerRunner`
- 2 `Button`s, 50 `TextMeshProUGUI`s, 38 `Image`s, 3 `LineRenderer`s, 0 `Outline`s, 0 `AudioSource`s, 0 `Animator`s

**Final save (uncertain cause).** The installer reported saving v2 at about 01:18 (410,330 B, `f0563597…`). The scene on disk was last written at **01:25** (410,012 B, `9b36e14a…`), after the last recorded development session ended (01:18:59) and before the Editor closed (01:26). This is consistent with a manual save in the Editor. The only observed difference from the code-defined layout is `VitalsPanel` x = −677 instead of −680. No copy of the 01:18 file exists, so the full difference **cannot be verified**. All checks in this section were run against the final 01:25 file.

---

## 12. Severity colour system

### 12.1 Specification

Implemented in `SeverityColorizer.cs` as `static readonly`, so the colours cannot be changed from the Inspector.

| Level | Recognised input (case-insensitive, surrounding spaces ignored) | Colour | Text on chip | Banner text |
|---|---|---|---|---|
| Normal | `normal` | `#2ECC71` green | dark `#10141A` | NORMAL |
| Mild | `mild` | `#F1C40F` yellow | dark | MILD |
| Moderate | `moderate` | `#E67E22` orange | dark | MODERATE |
| Critical | `critical` | `#E74C3C` red | dark | CRITICAL |
| Unknown | anything else, empty, null, hidden row, or prediction older than 3 s | `#6B7280` neutral grey | white | PREDICTION UNAVAILABLE |

### 12.2 Where it is applied

- **`SeverityChip`**, behind `Severity_Value` (`predicted_severity`).
- **`ConditionChip`**, behind `Condition_value` (the AI `condition` field). It is coloured only when the condition text is itself one of the four level words. The current backend sends the same word for both fields (for example `"CRITICAL"`). Any other condition string shows on grey.
- **`SeverityBanner`**, below the heart. It follows the severity value.

### 12.3 Why missing data can never be shown as critical

1. `ParseLevel()` maps only the four exact words. Everything else becomes `Unknown`, which is grey.
2. `ReadLevel()` returns `Unknown` when `DashboardManager` has hidden the row (its behaviour on AI request failure or an empty field), or when `Heartbeat.HasFreshPrediction` is false.
3. The colour for an unavailable service (`#3A4048`, status bar) and the "unknown" severity grey (`#6B7280`) are both distinct from red. The offline red dot (`#E74C3C`) appears only on the **BACKEND** pill, next to the word "OFFLINE", never on a severity element.

### 12.4 Separation from status colours

| Purpose | Palette |
|---|---|
| Clinical severity | green / yellow / orange / red / neutral grey |
| Monitoring status | blue `#3BA7FF` / grey `#8A939E` / dark grey `#3A4048` |
| Service pills | cyan `#22D3EE` / blue-grey `#5B6B82` / dark grey with red dot |
| Vital-card accents | cyan / blue / violet (structural only) |

Every coloured element also carries a text label, so meaning never depends on colour alone. This also helps colour-vision-deficient users.

---

## 13. Sensor condition display

| Card | Source JSON field | `DashboardManager` field | HUD object | Missing or failed |
|---|---|---|---|---|
| Heart rate | `heart_condition` | `heartConditionText` (existing) | `HeartRateCard/SensorCondition/Value` | "Unavailable" |
| SpO₂ | `spo2_condition` | `spo2ConditionText` (new) | `OxygenCard/SensorCondition/Value` | "Unavailable" |
| Temperature | `temp_condition` | `temperatureConditionText` (new) | `TemperatureCard/SensorCondition/Value` | "Unavailable" |

**Display rules** (`DashboardPresenter.UpdateCondition()`):

- The value is shown **exactly as received**, trimmed of surrounding spaces, in neutral off-white `#E6F1FA`.
- Null, empty, whitespace-only or `--` (the existing failure output) shows "Unavailable" in muted grey `#5E6E80`.
- Sensor conditions **never** use the severity colours. This keeps the sensor API's classification (for example "Mild Tachycardia") visually separate from the AI model's severity.
- Conditions are not inferred from the numbers.

**Temperature condition:** the sensor API does provide `temp_condition`, so it is displayed, as the requirement allowed.

**Binding chain:**

1. The sensor JSON is parsed into `CombinedData`.
2. `DashboardManager` writes the hidden TMP text (`Condition`, `Spo2Condition_value` or `TempCondition_value`).
3. `DashboardPresenter.LateUpdate` copies it to the card's condition line.

No new request, parser or polling loop is involved.

---

## 14. Heart animation implementation

### 14.1 Model capabilities

`Heart.fbx` contains **no** deformers, skin clusters, bones, blend shapes or animation stacks (0 matches for `Deformer`, `Skin`, `Cluster`, `BlendShape`, `AnimationStack`). The scene has no `Animator` or `SkinnedMeshRenderer`. Anatomical deformation is therefore impossible without new assets. The honest technique is a **restrained, non-uniform scale contraction** of the whole model around its centre.

### 14.2 State model: five values kept separate

| State | Variable / property | Set by | Meaning |
|---|---|---|---|
| Speed | `bpm` | `SetHeartRate()` | Animation speed only; it never resumes a paused heart |
| Explicit pause | `isPaused` (starts **true**) | `StopHeart()` sets it; `ResumeHeart()` clears it | The latest publisher report |
| Monitoring confirmation | `lastStatusTime`, giving `IsStatusFresh`, `IsMonitoringConfirmed` | Every `ResumeHeart()` / `StopHeart()` | Running only while "running" reports keep arriving (within 3 s) |
| Prediction freshness | `lastRateTime`, giving `HasFreshPrediction` | Every `SetHeartRate()` | A prediction arrived within 3 s |
| Display hold | `displayHold` | `DashboardStatusBar` via `SetDisplayHold()` | The display has no valid data; it can only hold |

The heart beats only when:

```csharp
bool CanBeat() => IsMonitoringConfirmed && HasFreshPrediction && !displayHold && bpm > 0;
```

**Consequences:**

- **Startup (O5):** the heart starts paused, with no status report and no prediction, so it is still and silent until monitoring is confirmed and a prediction arrives. The default `bpm = 72` is never animated on its own.
- **Stop:** `StopHeart()` sets `isPaused` and calls `Rest()`, which resets the phase, stops any audio and restores the original scale on the same call.
- **The original bug (L8) is fixed by design:** `SetHeartRate()` no longer touches `isPaused`, so the AI prediction can no longer restart a stopped heart.
- **Request failure or stall:** `DashboardManager` stops calling the methods, so after 3 s `IsStatusFresh` or `HasFreshPrediction` becomes false and the heart rests.
- **Display hold:** while the status bar shows anything other than LIVE MONITORING, `SetDisplayHold(true)` rests the heart. Releasing the hold does not resume a paused heart.
- **Unrecognised severity:** `DashboardManager` still calls `SetHeartRate(72)`, but the status bar shows AI PREDICTION UNAVAILABLE and holds the heart.
- **No duplicate loops:** the animation runs in `Update()`, not in a coroutine started by `ResumeHeart()`, so there is never more than one animation loop.

### 14.3 Contraction curve

Every frame, `phase += Time.deltaTime × bpm / 60` (wrapping at 1). The scale is computed **from the phase only**, never from the previous frame, so there are no step jumps. A BPM change alters only the speed.

| Phase (fraction of one beat) | Event | Squeeze |
|---|---|---|
| 0.00 → 0.06 → 0.14 | Atrial contraction | rises to 1.5% (`atrialDepth`), returns to 0 |
| 0.14 → 0.30 | Ventricular systole | rises to 4.5% (`contractionDepth`) |
| 0.30 → 0.36 | Hold | 4.5% |
| 0.36 → 0.62 | Relaxation | returns to 0 |
| 0.62 → 1.00 | Diastole (rest) | 0 |

- Each rise and fall uses **smootherstep**, `6x⁵ − 15x⁴ + 10x³`, which has zero velocity and acceleration at both ends, so motion starts and stops gently.
- The scale is `originalScale × (1 − s, 1 − 0.6·s, 1 − s)`: stronger across the heart than along its vertical (long) axis (`longAxisRatio = 0.6`).
- The original scale is captured in `Awake()`. `RestoreScale()` is skipped if it was never captured, so the scale can never become zero.
- Beat duration at each severity:

| Severity | BPM | Beat duration |
|---|---|---|
| NORMAL | 72 | 0.83 s |
| MILD | 90 | 0.67 s |
| MODERATE | 110 | 0.55 s |
| CRITICAL | 140 | 0.43 s |

**Interpretation (O6):** BPM is chosen by `DashboardManager` from the AI severity label. It is an *illustrative severity indicator*, not the patient's measured heart rate (which is shown separately on the heart-rate card). The code comments state this.

### 14.4 Audio (prepared, not active)

- `PlayBeatSound()` plays `lubClip` at phase 0.14 and `dubClip` at phase 0.40 on a **single** `AudioSource`, restarting the clip each time, so sounds cannot overlap or stack.
- `Start()` disables looping and stops any *Play On Awake* sound.
- `Rest()` and `OnDisable()` stop the sound.
- A missing source or clip is a silent no-op.
- **No audio asset exists in the project and none is assigned** (`heartbeatAudio: {fileID: 0}`), so the heart is currently silent. Audio was explicitly deferred.

### 14.5 No conflict over the heart Transform

- `Heartbeat` scales the `Heart` root.
- `DashboardPresenter` sizes the **child** model and positions the root only when building or upgrading (Edit Mode). At Play it does so only if `placeInFrontOfCamera` is enabled, which it is not.
- The hologram rotates a separate object.

No two scripts write the heart's scale.

---

## 15. Existing functionality preserved

| Protected component | Status | Evidence |
|---|---|---|
| Backend APIs, endpoint URLs, ports, request/response formats | Unchanged by the redesign | Section 7.1; backend file timestamps earlier than the redesign; Unity URL constants unchanged apart from the user's own port fix |
| AI/ML prediction logic | Unchanged | No backend edit during the redesign; Unity does not compute predictions |
| `DashboardManager` polling, parsing, severity → BPM mapping, row show/hide | Unchanged | Diff: only additive condition fields |
| MediaPipe recognition and gesture mappings | Unchanged | `GestureDetector.cs` and MediaPipe files byte-identical or untouched; `GestureDetector.api` reference intact |
| Start/stop monitoring | Preserved (gestures) and extended (buttons calling the same methods) | Gesture-triggered calls returned HTTP 200 on 2026-10-22 (Section 16) |
| Voice commands | Not present in the project, so nothing to preserve | Section 6.4 |
| Inspector references | All 12 original `DashboardManager` references unchanged | Scene audit (Section 11.4) |
| `Heartbeat` public interface | `SetHeartRate`, `StopHeart`, `ResumeHeart` unchanged; old serialized fields kept | Section 8.2 |
| Single polling loop, single heart | One `DashboardManager`, one `Heartbeat`, no new network code in the presentation scripts | Scene component counts; source review |
| ProjectSettings, Packages, render settings, the build scene list | Unchanged | Timestamps; `EditorBuildSettings.asset` still lists only `MainVR.unity` |
| External SSD backup | Not accessed | Not referenced by any command in the sessions |

---

## 16. Testing and validation

### 16.1 Confirmed successful

| Test | Evidence |
|---|---|
| **Standalone compilation** with Unity 6000.0.75f1's own C# compiler (`csc`) against the Unity, TMP, UGUI and MediaPipe assemblies | Session record: 0 errors and 0 project warnings for the runtime scripts, and 0 errors for the Editor installer. Output DLLs are kept in `…\25651992-…\scratchpad\vr_dashboard_test\compile_check\`. *This is separate from, and weaker than, Unity Editor compilation.* |
| **Unity Editor compilation** of the final scripts | `Library/ScriptAssemblies/Assembly-CSharp.dll` and `Assembly-CSharp-Editor.dll` were written at **2026-10-22 01:17:18**, after the last script edit (01:15). Unity writes these files only after a successful compile. They contain the new types and members (`DashboardPresenter`, `SeverityColorizer`, `DashboardStatusBar`, `SetDisplayHold`, `spo2ConditionText`, `contractionDepth`, `UpgradeLayout`, `DashboardHudInstaller`). Neither Editor log contains an `error CS` for a project script. |
| **Installer execution and scene save** | Log lines 59220 and 64199 (Section 8.6); no errors around them |
| **Saved scene integrity** (file analysis, 2026-10-23) | `layoutBuilt: 1`, `layoutVersion: 2`; one of each dashboard component; 0 `Outline`; 50 texts on `HudText_Mobile.mat`; all HUD objects present once |
| **Inspector references** | 14 of 14 `DashboardManager` references, all presenter, colorizer and status-bar fields, the `GestureDetector.api` reference and both button listeners are assigned and resolve to existing objects |
| **Original scene preserved** | `MainVR_PreHUD_Backup.unity` checksum equals the read-only pre-edit copy (`cb8fbb59…`) |
| **Live sensor data reaching Unity in Play Mode** with the redesigned scene | 32 sensor responses in the Play session after the v2 upgrade (2026-10-22 01:19–01:25), and 69 in the second Play session on 2026-10-22 09:3x. No `Combined API Error`. Responses contained all three condition fields with varied values. |
| **Gesture start/stop requests** | 2026-10-22 09:3x: 5 gesture-triggered calls (from `GestureDetector.Update`) returned HTTP 200 with `{"status":"started"}`, `{"status":"already_running"}` (×3) and `{"status":"stopped"}` |
| **No runtime exceptions** from project scripts | No `NullReferenceException`, `MissingReferenceException` or other exception from project scripts in any Play session in either log. (The only errors are OpenXR `XR_ERROR_FORM_FACTOR_UNAVAILABLE`, expected on a laptop without a headset.) |
| **Protected files unchanged** | Checksums/diffs and timestamps (Section 15) |

### 16.2 Partially verified

| Test | What is known | What is missing |
|---|---|---|
| Redesign visible in Edit Mode and Play Mode | The scene file contains the full layout. The user reported the v1 HUD visible in Play Mode, and reports the final redesign "complete and working in Unity". | No recorded screenshot or visual check of the final v2 scene |
| Live values on the cards | Data arrived (16.1); the bindings are saved | Display of correct values not independently recorded |
| Sensor condition labels | References assigned; responses contained the fields | Visual display not independently recorded |
| AI prediction display | ML requests succeeded in the later sessions: a failure always logs `ML API Error`, and none appeared in the post-upgrade session or in the second 2026-10-22 session. The service's latest result was CRITICAL. | No recorded check of chip, banner and confidence values |
| Severity colours | Logic reviewed and compiled. CRITICAL is the only level the live backend was observed producing. | NORMAL, MILD, MODERATE, mixed-case, empty and unknown values were **not** run through Unity. The mock backend (`mock_backend.py`) was self-tested on offset ports but **not used with Unity**. |
| Monitoring start and stop | HTTP requests verified (16.1) | The status pill changing to LIVE/STOPPED and the heart starting/stopping were not recorded |
| Heart animation | Code compiled; behaviour derived from code; accepted by the user | No recorded visual or timing measurement |
| AI service unavailability | In the first Play session on 2026-10-22, two `ML API Error : Cannot connect to destination host` warnings occurred and the code path ran without exceptions | Displayed result (grey banner, AI UNAVAILABLE, heart held) not recorded |
| Readability / sharpness | Outline effects removed, minimum sizes enforced, mobile SDF material applied (confirmed in the scene file) | No measurement; render settings unchanged |
| Changes outside `Dashboard` | Compared after the v1 install (`compare_after_install.txt`): only the expected heart staging, camera background and Unity's own `Main Canvas` layout values | Not repeated for the final 01:25 scene |

### 16.3 Not yet tested

| Test | Notes |
|---|---|
| **Backend (port 5000) disconnection** | No `Combined API Error` or "Disconnected" appears in any log after the redesign, so the BACKEND DISCONNECTED / OFFLINE path was never exercised |
| **On-screen START/STOP buttons** | Every logged start/stop call came from `GestureDetector`; no button click is recorded. Clicking world-space UI on Quest 3 also requires an XR ray interactor, which was not verified. |
| **Empty sensor response `{}`** | Observed six times in the first 2026-10-22 Play session (backend running before any data was stored). What the HUD showed was not recorded (see Section 17, item 3). |
| **Long-duration runtime stability** | The recorded Play sessions lasted minutes |
| **Quest 3 hardware** | **Not tested.** No Android build was made and no headset run is recorded. |
| **Android shader compatibility** | **Not verified on a device.** `Sprites/Default` (fileID 10753) is in *Always Included Shaders*, so it is included in builds. `TextMeshPro/Mobile/Distance Field` is included through `HudText_Mobile.mat`'s scene reference. Rendering on Quest 3 is unverified. |
| **Quest 3 performance** (frame rate, overdraw from translucent panels, the point light) | Not measured |
| **Heartbeat audio** | No clip exists; audio path not exercised |
| **XR head-height placement** | The HUD was placed relative to the Editor camera at install time; real head height on the headset is untested |

---

## 17. Known limitations

1. **Simulator status not available:** the header shows "SIMULATOR NO FEED" permanently. `PublisherApi` only logs simulator responses, and the simulator's `/status` route is not polled by Unity.
2. **No voice commands** exist in the Unity project (Section 6.4).
3. **Stale or empty sensor data is not marked as stale.**
   - `/api/v1/combined/latest` returns the **last stored record** even after monitoring stops, so the cards keep showing the last values. The status pill does show MONITORING STOPPED.
   - Before any data is stored the API returns `{}`. `JsonUtility` then yields zeros, so `DashboardManager` would write "0 BPM", "0.0 %" and "0.0 °C" (the conditions become "Unavailable").
   - Both behaviours belong to the existing `DashboardManager`/backend and were not changed. The second could appear as a reading; it was observed in the logs but its display was not recorded.
4. **Animation BPM is severity-derived** (72/90/110/140), not the measured heart rate.
5. **Static heart mesh:** scale-only contraction; no anatomical deformation.
6. **Render settings unchanged:** MSAA is off in both URP assets, and the Mobile asset renders at 80% resolution. Some softness may remain until these are changed (proposed: MSAA 4×, render scale 1.0).
7. **TMP ellipsis warning:** LiberationSans SDF has no "…" character, so TMP switches overflowing texts to *Truncate* and logs a warning. This is cosmetic.
8. **Hard-coded `127.0.0.1` URLs:** on a standalone Quest 3, `127.0.0.1` refers to the headset itself, not the laptop running the backend. Headset testing will require the backend address to be reachable from the headset. That would mean changing the protected URL constants, or using port forwarding such as `adb reverse`. This was not addressed because the URLs are protected.
9. **No request timeouts:** inherited from `DashboardManager`. A hung request delays the whole loop; the dashboard then shows MONITORING STATUS UNAVAILABLE after 3 s, which is safe.
10. **Duplicated text objects:** the original value texts are hidden and mirrored into new card texts. This preserves references at the cost of extra objects.
11. **Scene backups inside `Assets/Scenes`:** they are imported by Unity (not built) and enlarge the project. Opening a backup scene does not trigger the installer, which acts only on `MainVR.unity`.
12. **Fallback auto-attach:** `DashboardPresenter`'s `[RuntimeInitializeOnLoadMethod]` adds a presenter at Play start to any `DashboardManager` in any scene that lacks one.
13. **Final scene save not fully traceable:** the 01:25 save differs from the installer's 01:18 output in at least `VitalsPanel` x; the full difference is unverifiable (Section 11.4).
14. **AI condition chip colour:** coloured only when the AI `condition` text is one of the four level words.

---

## 18. Future work

1. **Quest 3 deployment test:** Android build, headset run, shader check, readability at real head height, frame rate, and controller/hand-ray interaction with the START/STOP buttons.
2. **Backend reachability from the headset:** a configurable backend address or `adb reverse`, decided with the professor, since it touches protected URLs.
3. **Render quality:** with approval, MSAA 4× and render scale 1.0 on `Mobile_RPAsset.asset`; then re-measure performance.
4. **Complete the state-coverage tests in the Editor** using `mock_backend.py`: NORMAL, MILD, MODERATE, CRITICAL, mixed case, empty, unknown, AI down, backend down, running/stopped. Record screenshots for the report.
5. **Stale-data indication:** show "LAST RECEIVED" or grey out the vitals when monitoring is stopped, and treat `{}` as no data. This needs a small, approved change to `DashboardManager` or a timestamp from the backend.
6. **Heartbeat audio:** add licensed lub/dub clips and assign them to the existing `heartbeatAudio`, `lubClip` and `dubClip` fields.
7. **Simulator status:** if wanted, have `PublisherApi` expose the last response, or poll the simulator's `/status` route, with approval.
8. **Font:** a font asset with an ellipsis glyph, or set overflow to *Truncate* explicitly, to remove the warning.
9. **Voice commands:** if required by the project scope, they must be implemented. None exist today.
10. **Version control:** put the Unity project under Git so future changes are traceable without relying on backups and editor history.

---

## 19. Conclusion

The redesign turned a plain, grey, partly misleading dashboard into a dark, structured VR medical HUD:

- vitals on the left, AI prediction on the right, the staged anatomical heart in the centre, monitoring and service status on top, and controls with gesture instructions at the bottom;
- severity shown in a fixed green/yellow/orange/red scheme, with unavailable data always neutral grey and never critical;
- the two sensor condition fields that were previously received but hidden now displayed exactly as the API sends them;
- a heart animation that uses a smooth two-phase contraction, starts paused, and beats only while the existing monitoring logic confirms live monitoring and a current prediction. This also fixes the original bug where the AI prediction restarted a stopped heart.

The redesign is persistent: it is saved in `MainVR.unity` by an Editor-only installer, after byte-identical backups of the original and intermediate scenes. Unity compiled the final scripts, the saved scene has no missing references or duplicate components, and live sensor data and gesture start/stop requests flowed during Play Mode with no runtime exceptions.

All protected components remain unchanged: backend services, endpoints, prediction logic, MediaPipe gesture recognition and the existing Inspector references. The only change to protected code is a small, additive display extension to `DashboardManager.cs`.

Two areas need further work before the system can be described as fully validated:

- recorded visual verification of every state in the Editor, and
- **all Quest 3 and Android testing, which has not been done.**

---

## 20. Complete file-change inventory

| Path (project-relative unless noted) | Status | Runtime / Editor | Evidence |
|---|---|---|---|
| `Assets/Scripts/UI/SeverityColorizer.cs` (+ `.meta`) | **New** | Runtime | Created 2026-10-22 00:10; identical to reviewed copy (`5d968f4b…`) |
| `Assets/Scripts/UI/DashboardStatusBar.cs` (+ `.meta`) | **New** | Runtime | Created 00:10; identical to reviewed copy (`8cdefaa6…`) |
| `Assets/Scripts/UI/DashboardPresenter.cs` (+ `.meta`) | **New** | Runtime | Created 00:19, final 01:14 (`5871c607…`) |
| `Assets/Scripts/UI.meta` | **New** | Folder meta | 00:13 |
| `Assets/Editor/DashboardHudInstaller.cs` (+ `.meta`) | **New** | Editor only | Created 00:59, final 01:15 |
| `Assets/Editor.meta` | **New** | Folder meta | 01:01 |
| `Assets/Art.meta`, `Assets/Art/HUD.meta` | **New** | Folder metas | 01:01 |
| `Assets/Art/HUD/HudHologramLine.mat` (+ `.meta`) | **New** | Runtime | Created by installer 01:01 |
| `Assets/Art/HUD/HudHologramGlow.mat` (+ `.meta`) | **New** | Runtime | 01:01 |
| `Assets/Art/HUD/HudRadialGlow.asset` (+ `.meta`) | **New** | Runtime | 01:01 |
| `Assets/Art/HUD/HudText_Mobile.mat` (+ `.meta`) | **New** | Runtime | Created by installer upgrade 01:18 |
| `Assets/Scenes/MainVR_PreHUD_Backup.unity` (+ `.meta`) | **New** (backup) | Not built | `cb8fbb59…` = original |
| `Assets/Scenes/MainVR_HUDv1_Backup.unity` (+ `.meta`) | **New** (backup) | Not built | `bbd3c9a2…` = v1 HUD |
| `Assets/Scenes/MainVR.unity` | **Modified** | Runtime | `cb8fbb59…` → `9b36e14a…` |
| `Assets/Scripts/heartbeat1.cs` | **Modified** (rewritten) | Runtime | Original 2026-08-06 → final 01:13 (`209c744d…`) |
| `Assets/Scripts/DashboardManager.cs` | **Modified** (additive, redesign) + port change (user, not redesign) | Runtime | Diff against `osQQ.cs`; final 01:12 (`93dc4d01…`) |
| `Assembly-CSharp.csproj`, `Assembly-CSharp-Editor.csproj` | Regenerated by Unity | IDE only | 00:25 / 01:01 |
| `Library/**` | Regenerated by Unity | Cache | n/a |
| `Assets/Scripts/PublisherApi.cs`, `Assets/Scripts/GestureDetector.cs` | Unchanged | Runtime | Identical to VS Code history |
| `Assets/Scenes/MainVR.unity.meta` | Unchanged | n/a | 2026-08-01 |
| `Assets/MediaPipeUnity/**`, `Packages/**`, `ProjectSettings/**`, `Assets/Settings/**` | Unchanged | n/a | No modification after 2026-10-21 12:00 |
| Backend (`ar-vr-smart-health-monitor`) | Unchanged by the redesign | n/a | All file times earlier than 2026-10-22 00:10 |

A per-file inventory with checksums, sizes, GUIDs and timestamps is in **`Health_Anomaly_VR_Dashboard_File_Change_Inventory.md`** (same folder).
