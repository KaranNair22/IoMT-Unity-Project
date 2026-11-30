# Health Anomaly VR Dashboard — Meta Quest 3 Deployment

| Item | Value |
|---|---|
| Record status | **PROPOSED, NOT FINAL.** Awaiting build evidence and device test results. |
| Milestone status | **IN PROGRESS. Not complete.** |
| Configuration work completed | 2026-10-23, 10:28–10:30 IST |
| Record prepared | 2026-10-23, 10:44 IST |
| Unity project | `C:\Users\91859\Unity Projects\mediapipe_gesture` |
| Backend (active copy) | `C:\Users\91859\Downloads\sem3\Mini project\ar-vr-smart-health-monitor` |
| Target device | Meta Quest 3 (standalone, Android) |
| Application ID | `com.amarnathkurup.healthvr` |
| Related documents (unchanged) | `Health_Anomaly_VR_Dashboard_Redesign_Documentation.md`, `Health_Anomaly_VR_Dashboard_File_Change_Inventory.md`, `Health_Anomaly_VR_Dashboard_Weekly_Presentation_Summary.md` |

> **Evidence notice.** On 2026-10-23 at 10:44 the following was found on the development computer:
> - **no record of a Quest build with the current configuration**: the Unity Editor logs were last written 2026-10-22 09:43, and the project's Android build cache was last written 2026-08-04;
> - **no new APK** (none dated 2026-10-23 or later under `C:\Users\91859`);
> - **no headset connected** (`adb devices` returned an empty list);
> - **no device-test logs or observations** supplied.
>
> Every build and device-test result in this record is therefore **NOT VERIFIED** or **NOT TESTED**. They are to be updated only from a Unity build report, `adb` output, logs or written observations. This record does **not** claim the application works on Quest 3.

---

## 1. Unity and package versions

From `ProjectSettings/ProjectVersion.txt` and `Packages/packages-lock.json`. **No packages were added, removed or upgraded** during the Quest preparation.

| Component | Version | Source |
|---|---|---|
| Unity Editor | 6000.0.75f1 (revision 26349cd2a5c8) | Installed with Android Build Support |
| Android SDK / NDK / JDK | SDK platforms 34, 35, 36; build-tools 36.0.0; platform-tools (`adb`) 36.0.0; NDK r27c (27.2.12479018); Unity-bundled OpenJDK | Unity's built-in copies (no custom External Tools paths) |
| Universal Render Pipeline | 17.0.4 | built-in |
| OpenXR Plugin | 1.16.1 | registry |
| XR Plug-in Management | 4.5.4 | registry |
| XR Interaction Toolkit | 3.0.11 | registry |
| XR Hands | 1.7.3 | registry |
| XR Core Utilities | 2.6.0 | registry |
| Input System | 1.19.0 | registry |
| uGUI (including TextMeshPro) | 2.0.0 | built-in |
| MediaPipe Unity Plugin (homuler) | 0.16.3 | embedded, `Packages/com.github.homuler.mediapipe` |
| MCP for Unity (Editor tooling) | git `#main`, lock hash `aa5fc638d623` | git |

---

## 2. Android build configuration (current state of the project)

| Setting | Value | Changed in this milestone? |
|---|---|---|
| Active build target | Android | No (already set) |
| Scripting backend | IL2CPP | No |
| Target architectures | ARM64 only | No |
| Graphics APIs | Vulkan only (Auto Graphics API off) | No |
| XR render mode | Single Pass Instanced / Multiview | No |
| Application entry point | GameActivity (required by OpenXR 1.16.1 for Unity 6) | No |
| Orientation | Auto-rotation, Landscape Left allowed (passes the Quest rule) | No |
| Colour space / texture compression | Linear / ASTC | No |
| **Minimum API level** | **32** (was 29) | **Yes** |
| **Target API level** | **34** (was Automatic = 36) | **Yes** |
| **Install location** | **Automatic** (was Prefer External) | **Yes** |
| Internet access | Auto (`ForceInternetPermission: 0`); not changed. Whether the permission is in the APK is **not verified**. | No |
| Plain HTTP downloads | Always allowed (`insecureHttpOption: 2`) | No |
| XR plug-in (Android) | OpenXR, Initialize XR on Startup | No |
| OpenXR features (Android) | Meta Quest Support (Quest, Quest 2, Quest Pro, Quest 3, Quest 3S), Oculus Touch Controller Profile, **Hand Tracking Subsystem** | **Yes** (Hand Tracking Subsystem enabled) |
| XR Origin tracking origin mode | **Device** (was Not Specified) | **Yes** (scene) |
| Quality level for Android | Mobile, using `Assets/Settings/Mobile_RPAsset.asset`: MSAA off, render scale 0.8, HDR on | No (recommended changes P1–P3 not approved or applied) |
| Signing | Unity debug keystore (no custom keystore) | No |
| Version | 0.1.0, version code 1 | No |
| Product name (headset label) | `mediapipe_gesture` | No |
| Scenes in build | `Assets/Scenes/MainVR.unity` only | No |

---

## 3. Hand-tracking implementation selected

| Item | Status |
|---|---|
| Options assessed | A: keep MediaPipe on Quest. B: native Quest/OpenXR hand tracking only. C: hybrid, with MediaPipe in the Editor and native tracking on the headset. |
| Recommendation | **Option C**, based on the audit evidence |
| Approval | **Not given.** The plan required separate, explicit approval because it changes the gesture input path on the headset. |
| Implemented | **Only the prerequisite**: OpenXR *Hand Tracking Subsystem* enabled for Android. Through XR Hands, this adds the `com.oculus.permission.HAND_TRACKING` permission and the `oculus.software.handtracking` feature to the Android manifest. |
| Not implemented | `QuestHandGestureDetector.cs`, `GestureInputSelector.cs`, the XR Hands *Gestures* sample import, the `OpenPalmStop` pose asset, and the scene wiring |
| Gesture behaviour in the current build | **No working gesture input on the headset.** The existing MediaPipe pipeline doesn't start on a device (see 4.1), and native gestures don't exist yet. Gestures in the Unity Editor (webcam and MediaPipe) are unchanged. |

---

## 4. Compatibility problems discovered

### 4.1 Confirmed (from project files)

| # | Problem | Evidence | Status |
|---|---|---|---|
| C1 | MediaPipe model loading is set to **Local**, which works only inside the Unity Editor. On a device, `Bootstrap` logs an error and stops, the hand runner waits forever, and no gestures are detected. | `Assets/MediaPipeUnity/Samples/Scenes/AppSettings.asset` (`_assetLoaderType: 2`); `Bootstrap.cs:54-63`; `TaskApiRunner.cs:33-35` | **Open.** The fix depends on the A or C decision. |
| C2 | Target API resolved to 36, above Meta's range for immersive apps (32–34) | `AndroidTargetSdkVersion: 0` with SDK platform 36 installed | **Fixed** (R1) |
| C3 | Install location was Prefer External; Meta requires `auto` | `AndroidPreferredInstallLocation: 1` | **Fixed** (R3) |
| C4 | The XR Origin tracking mode was unspecified, so the HUD might not appear at its designed eye height | `m_RequestedTrackingOriginMode: 0` | **Changed** (R5); effect **not verified** on the headset |
| C5 | The backend URLs are hard-coded to `127.0.0.1`, which on a standalone headset means the headset itself | `DashboardManager.cs:72-79`, `PublisherApi.cs` | **Worked around** with `adb reverse` (no code change); not tested |
| C6 | The dashboard START/STOP buttons can't be clicked in VR (no XR UI input or interactors in the scene) | `GraphicRaycaster` and `InputSystemUIInputModule` only | **Open** |
| C7 | Windows Firewall allows all inbound ports to `python.exe` on the **Public** profile while the laptop is on a campus Wi-Fi network, and two Flask services run with `debug=True` bound to `0.0.0.0` | `Get-NetFirewallRule` output; `API project/app.py:235`; `AI ML IOMT/app.py:187-190` | **Open.** Security hardening proposed, not approved or applied. |

### 4.2 Suspected (need device testing)

| # | Risk |
|---|---|
| S1 | Quest 3 headset-camera access for MediaPipe would need Meta's Passthrough Camera API: Horizon OS v74+, the `horizonos.permission.HEADSET_CAMERA` permission and a custom manifest. Only relevant to Option A. |
| S2 | MediaPipe's GPU delegate under Vulkan only; whether IL2CPP code stripping affects MediaPipe or protobuf; the duplicate `System.Runtime.CompilerServices.Unsafe.dll` |
| S3 | Rendering sharpness and frame rate with MSAA off, render scale 0.8 and HDR on |
| S4 | Requests have no timeout, so recovery from a dropped connection may be slow |
| S5 | `android.permission.CAMERA` is probably declared because the MediaPipe webcam code is included, even though nothing requests it on the headset |

---

## 5. Fixes implemented

| ID | Change | Reason | Verification so far |
|---|---|---|---|
| R1 | Target API Level: Automatic (36) → 34 | Meta's immersive-app range is 32–34, with 34 recommended | File diff only |
| R2 | Minimum API Level: 29 → 32 | Meta's recommended minimum for the Quest 3 family | File diff only |
| R3 | Install Location: Prefer External → Automatic | Meta requires `installLocation` to be `auto` | File diff only |
| R4 | OpenXR (Android) Hand Tracking Subsystem: off → on | Prerequisite for native hand tracking (Option C) | File diff only; the Standalone entry stays off |
| R5 | XR Origin Tracking Origin Mode: Not Specified → Device | Keep the HUD at its designed eye height (Camera Y Offset 1.1176 m) | File diff plus scene audit (all references and components identical) |
| R6 | `adb reverse` for ports 5000, 5050, 7070 | Reach the laptop backend from the headset without code changes | Procedure only; not run |

**Not implemented (pending decisions):**
- P1–P3: MSAA 4×, render scale 1.0, HDR off.
- Optional items O1–O6.
- Gesture Option C, or the Option A fixes.
- Laptop network hardening.
- U1 (request timeouts) and U2 (Internet Access set to Require).

---

## 6. Files changed

| File | Change | Backup |
|---|---|---|
| `ProjectSettings/ProjectSettings.asset` | 3 lines (R1, R2, R3) | `ConfigBackup_2026-10-23/ProjectSettings/ProjectSettings.asset` |
| `Assets/XR/Settings/OpenXR Package Settings.asset` | 1 line (R4) | `ConfigBackup_2026-10-23/Assets/XR/Settings/OpenXR Package Settings.asset` |
| `Assets/Scenes/MainVR.unity` | 1 line (R5) | `ConfigBackup_2026-10-23/Assets/Scenes/MainVR.unity` |
| `ProjectSettings/QualitySettings.asset`, `Assets/Settings/Mobile_RPAsset.asset` | **Not changed** (backed up in advance for P1–P3) | Same backup folder |
| All C# scripts, the dashboard, MediaPipe, packages, the backend | **Not changed.** Script checksums are identical to the redesign record. | n/a |

The backup folder is `C:\Users\91859\Unity Projects\mediapipe_gesture\ConfigBackup_2026-10-23\`, with SHA-256 checksums in `SHA256SUMS.txt`. Each backup was verified byte-identical to its original before editing. Unity was closed while the edits were made.

---

## 7. APK build and installation procedure (as documented; execution not verified)

1. Open the project in Unity 6000.0.75f1. Check that the Console has no errors and that *Project Settings → XR Plug-in Management → Project Validation* (Android) shows no errors.
2. Turn on Developer Mode for the headset in the Meta Horizon phone app. Connect with a USB data cable and accept *Allow USB debugging*.
3. Run `adb devices` (Unity's `adb.exe` under `…\AndroidPlayer\SDK\platform-tools\`). Expected: the headset is listed as `device`.
4. Open *File → Build Profiles* and confirm Android is active, the headset is listed under *Run Device*, and the scene list contains only `Scenes/MainVR`.
5. Tick *Development Build* for test builds.
6. Start the three backend services and run the three `adb reverse` commands.
7. Press **Build** to a folder outside the project, for example `C:\Users\91859\QuestBuilds\HealthAnomalyVR_0.1.0.apk`. A build counts as successful only when Unity reports "Build completed with a result of 'Succeeded'" **and** the `.apk` exists.
8. Install with `adb install -r <apk>`, or use *Build And Run*.
9. Launch from App Library → Unknown Sources → `mediapipe_gesture`, or with `adb shell monkey -p com.amarnathkurup.healthvr -c android.intent.category.LAUNCHER 1`.
10. Collect logs with `adb logcat -d -s Unity AndroidRuntime DEBUG libc` and `adb logcat -d -b crash`.

---

## 8. Tests passed

| Test | Result | Evidence |
|---|---|---|
| Configuration edits limited to the intended lines | **Passed** | `diff` against the backups: 3 + 1 + 1 lines |
| Scene integrity after R5 | **Passed** | Read-only scene audit identical before and after (14 `DashboardManager` references, gesture reference, button actions, component counts) |
| No scripts, packages or backend files changed | **Passed** | Checksums and file-timestamp scan |
| Unity Editor validation of the edited settings | **Not run** | Unity hasn't been opened since the edits |
| Any device test (A–E) | **None passed yet.** No results supplied. | — |

## 9. Tests failed or still pending

| Area | Tests | Status |
|---|---|---|
| Build | Unity Project Validation; APK build; `aapt2` manifest check (SDK 32/34, `installLocation`, INTERNET, HAND_TRACKING, VR category, `supportedDevices`) | **NOT VERIFIED** |
| A. Launch and rendering | A0 installed-build identity; A1 launch; A2 5-minute stability; A3 stereo and tracking; A4 HUD position; A5 recentre; A6 logs | **NOT TESTED** |
| B. Dashboard | B1–B7 (cards, heart idle and beating, severity colours, prediction unavailable, monitoring stopped, readability) | **NOT TESTED** |
| C. Connectivity | C1 sensor data; C2 predictions; C3 START/STOP via the simulator page; C5 recovery | **NOT TESTED** |
| C. Connectivity | C4 START/STOP from inside the app | **Expected to fail in this build** (C1, C6); NOT TESTED |
| D. Hand tracking | D1 hand switching; D2 thumbs-up START; D3 open-palm STOP | **Expected not to work in this build** (no device gesture implementation); NOT TESTED |
| D. Hand tracking | D4–D6 reliability, false triggers, use during normal operation | **Not applicable** until gestures are implemented |
| E. Performance | E1 frame rate; E2 latency; E3 30-minute stability; E4 memory; E5 thermal and tracking | **NOT TESTED** |

**Critical tests that must pass before the application can be called functional on Quest 3:** A0–A4, B1–B6, C1–C3, C5, E1 and E3, plus D2 and D3 once a gesture implementation exists.

---

## 10. Known limitations

1. **No in-headset START/STOP control:**
   - MediaPipe doesn't start on the device (C1),
   - native gestures aren't implemented,
   - the dashboard buttons have no VR input (C6).
   Monitoring can only be started from the simulator page or by sending its HTTP requests from a computer.
2. **The backend is reachable only through `adb reverse`** (USB or wireless ADB). Wi-Fi access without ADB would need a configurable host address, a private network and firewall scoping, none of which has been approved.
3. **Laptop exposure on the campus Wi-Fi** (C7) remains until the firewall or Flask settings are hardened.
4. **Rendering settings unchanged for Quest:** MSAA off, render scale 0.8, HDR on.
5. **Refresh rate left at the system default** (expected 72 Hz; not verified). Requesting 90/120 Hz would need an additional Meta OpenXR package.
6. **Debug signing** only, so not suitable for store distribution. The headset label shows `mediapipe_gesture`.
7. **Limitations carried over from the redesign record** (Sections 17 and 18 of the redesign documentation):
   - no request timeouts,
   - stale or empty sensor data not marked as stale,
   - no voice commands,
   - the simulator status shows "NO FEED".

---

## 11. How to reproduce the build

1. Use Unity **6000.0.75f1** with Android Build Support (SDK, NDK, OpenJDK), as installed through Unity Hub.
2. Open `C:\Users\91859\Unity Projects\mediapipe_gesture` with the package versions in Section 1. Don't upgrade packages.
3. Confirm the settings in Section 2. In particular:
   - Android, IL2CPP, ARM64, Vulkan,
   - minimum API 32, target API 34, install location Automatic,
   - OpenXR with Meta Quest Support and Hand Tracking Subsystem on the Android tab,
   - XR Origin tracking mode Device,
   - the scene list containing only `MainVR`.
4. Follow Section 7, steps 1–10.
5. Record the build output (Console result and APK path), the `aapt2 dump badging` output and the device-test results in Sections 8 and 9 of this record.

---

## 12. How to restore the project from backups

**Undo the Quest configuration (R1–R5)** with the Unity Editor closed:

| Backup file in `ConfigBackup_2026-10-23\` | Copy back to |
|---|---|
| `ProjectSettings\ProjectSettings.asset` | `ProjectSettings\ProjectSettings.asset` |
| `Assets\XR\Settings\OpenXR Package Settings.asset` | `Assets\XR\Settings\OpenXR Package Settings.asset` |
| `Assets\Scenes\MainVR.unity` | `Assets\Scenes\MainVR.unity` (the `.meta` file stays as it is) |

Check each restored file against `SHA256SUMS.txt`, for example with `Get-FileHash <file> -Algorithm SHA256`.

**Alternatively, revert in the Unity UI:**
- *Player → Android → Other Settings*: Target API "Automatic", Minimum API "29", Install Location "Prefer External".
- *XR Plug-in Management → OpenXR → Android*: untick *Hand Tracking Subsystem*.
- *XR Origin*: Tracking Origin Mode "Not Specified".

**Undo the dashboard redesign** (see Section 5 of the file-change inventory):
- `Assets/Scenes/MainVR_PreHUD_Backup.unity` is the original scene.
- `Assets/Scenes/MainVR_HUDv1_Backup.unity` is HUD v1.
- The original `heartbeat1.cs` and `DashboardManager.cs` are in VS Code local history.

**Full project:** the external SSD backup.

---

## Completed vs pending

| Completed (verified from files) | Pending |
|---|---|
| Quest compatibility audit (MediaPipe, XR, Android, rendering, networking) | Unity Project Validation of the edited settings |
| Gesture options compared; Option C recommended | Approval and implementation of a device gesture solution (C, or A) |
| R1–R5 applied with backups and diffs; scene integrity checked | APK build with Unity reporting success |
| Networking analysis and `adb reverse` procedure | Installation and launch on Quest 3 |
| Build, install and test procedures documented | Device tests A–E with recorded evidence |
| — | Decisions on P1–P3, network hardening, U1/U2 |

**Overall status:** the project has been *configured toward* Quest 3 deployment. Deployment and device functionality have **not been verified**. The milestone stays open until the critical tests in Section 9 have passed on the headset.
