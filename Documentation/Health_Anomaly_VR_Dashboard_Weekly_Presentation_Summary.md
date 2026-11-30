# Weekly Progress: Health Anomaly VR Dashboard Redesign

**Period:** 2026-10-21 to 2026-10-22 · **Unity:** 6000.0.75f1 (URP, OpenXR) · **Status:** complete in the Unity Editor; frozen pending the professor's feedback

---

## 1. Problem

- The dashboard looked plain and grey: white text on translucent grey panels, no colour coding, inconsistent auto-sized text.
- Sample values ("72 BPM", "NORMAL") looked like real readings in the Editor.
- `spo2_condition` and `temp_condition` were received from the sensor API but never shown.
- **Bug:** the heart kept beating after monitoring stopped, because the AI prediction overwrote the pause.
- The heart animation *grew* in jerky linear steps instead of contracting.

## 2. What was built

- **Layout:**
  - left: three vital cards (heart rate, SpO₂, temperature), each with its sensor condition;
  - centre: the anatomical heart in a holographic scan frame, with an AI severity banner;
  - right: AI prediction (severity, condition, confidence bar);
  - top: four status pills (monitoring, backend, AI, simulator);
  - bottom: START/STOP buttons and gesture instructions.
- **Severity colours:** NORMAL green, MILD yellow, MODERATE orange, CRITICAL red. Missing, unknown or stale data is **neutral grey "PREDICTION UNAVAILABLE"** and is never shown as critical.
- **Status colours (separate):** LIVE blue, STOPPED grey, unavailable dark grey, always with text labels.
- **Heart:** a smooth two-phase contraction (atrial 1.5%, ventricular 4.5%). It starts paused, and beats only while monitoring is confirmed *and* a prediction is current. Its speed reflects AI severity and is not the measured heart rate.
- **Persistent:** an Editor-only installer saved the HUD into `MainVR.unity`, after creating byte-identical backups. It is visible in Edit Mode and Play Mode.
- **Readability pass:** removed soft `Outline` borders, 20 mm minimum text, 3 mm lines, mobile SDF text material, 1.6 m viewing distance.

## 3. Engineering approach

- **Preserved, not rewritten:**
  - backend, endpoints and AI/ML logic unchanged;
  - MediaPipe gestures unchanged;
  - all 12 original Inspector references kept.
- **One data source:** only `DashboardManager` talks to the backend. The three new display scripts only read its output; there is no extra polling.
- **One source of truth for "monitoring running":** the existing API-driven `ResumeHeart()`/`StopHeart()` calls, which must keep arriving within 3 s. Display text can never switch the dashboard to LIVE.
- **Approval-gated workflow:** analyse read-only → exact file list and full code for review → approval → edit.

## 4. Files

| New | Modified |
|---|---|
| `Scripts/UI/DashboardPresenter.cs`, `SeverityColorizer.cs`, `DashboardStatusBar.cs` | `Scenes/MainVR.unity` |
| `Editor/DashboardHudInstaller.cs` (Editor only) | `Scripts/heartbeat1.cs` (rewritten, same interface) |
| `Art/HUD/` 3 materials + 1 texture | `Scripts/DashboardManager.cs` (additive: 2 condition fields) |
| 2 scene backups | — |

## 5. Validation

| ✅ Confirmed | 🟡 Partially verified | ❌ Not yet tested |
|---|---|---|
| Unity Editor compile (assemblies rebuilt 01:17, no errors) | Visual appearance of the final layout (user report) | Backend-disconnection display |
| Installer saved the scene (log); no missing references or duplicate components | Severity colours (only CRITICAL seen live) | On-screen button clicks |
| Live sensor data in Play Mode (32 + 69 responses) | Start/stop effect on status pill and heart | All mock test cases in Unity |
| Gesture START/STOP → HTTP 200 | AI-unavailable path (ran, display not recorded) | **Quest 3 hardware, Android build and shaders** |
| No runtime exceptions | Heart animation quality (user accepted) | Long-run stability, performance |

## 6. Next steps (awaiting the professor)

1. Quest 3 build and headset test. Note: the hard-coded `127.0.0.1` backend URL will need a reachable address or `adb reverse`.
2. With approval: MSAA 4× and render scale 1.0 for sharper text.
3. Record screenshots of every state using the mock backend.
4. Optional: heartbeat audio, a stale-data indicator, simulator status.

**Talking point:** the redesign makes the dashboard *look* clinical and also *behave* safely. Missing data is never presented as a reading or as a critical condition, and the heart only beats when the system can confirm live monitoring.
