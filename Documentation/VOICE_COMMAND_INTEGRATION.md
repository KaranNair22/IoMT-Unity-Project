# Unity KWS Voice Command Integration

## Integrated architecture

The Unity application in `D:\Unity Integration\backend_unity\mediapipe_gesture` remains the base project. It uses the existing Unity TFLite microphone pipeline and the identical `new_kws_model_float32.tflite` file from `D:\new_iomt_VR\My project-VR`.

`VoiceCommandBootstrap` starts the KWS listener when the active scene loads and finds the existing `PublisherApi` and `DashboardManager` in `Assets\Scenes\MainVR.unity`. `VoiceCommandAdapter` maps recognized labels to those project components. The listener is started only when both existing components are present.

| Voice command | Action |
|---|---|
| ON | Starts the simulator publisher and resumes dashboard polling with normal heart visualization. |
| OFF | Calls the same `PublisherApi.StopPublisher()` used by open palm. |
| GO / FOLLOW | Resumes Unity dashboard polling. |
| STOP | Pauses Unity dashboard polling and stops the heart animation. It does not stop the simulator. |
| VISUAL | Toggles the 3D heart off/on while leaving dashboard requests and monitoring state unchanged. |
| UNKNOWN | Ignored. |

The ON command starts both the simulator publisher and Unity dashboard monitoring. OFF stops the simulator publisher, while STOP pauses dashboard monitoring. `PublisherApi` suppresses duplicate same-state requests, including a voice and gesture request arriving together, and preserves a newer opposite request while a request is still in flight.

## Files

Modified:

- `D:\Unity Integration\backend_unity\mediapipe_gesture\Assets\Scripts\DashboardManager.cs` — explicit monitor controls, visual-only toggle, configurable service URLs, request timeouts and stop-time cancellation.
- `D:\Unity Integration\backend_unity\mediapipe_gesture\Assets\Scripts\PublisherApi.cs` — configurable simulator address and duplicate request coalescing. Existing simulator endpoints and request formats are preserved.
- `D:\Unity Integration\backend_unity\mediapipe_gesture\Assets\KWS\Scripts\KWSMicrophoneTest.cs` — routes labels through the new adapter and loads StreamingAssets correctly on Android/Quest.

Created:

- `D:\Unity Integration\backend_unity\mediapipe_gesture\Assets\Scripts\VoiceCommandAdapter.cs`
- `D:\Unity Integration\backend_unity\mediapipe_gesture\Assets\Scripts\VoiceCommandBootstrap.cs`
- The Unity `.meta` files for both new scripts.
- This integration guide.

The following existing files are reused unchanged:

- `D:\Unity Integration\backend_unity\mediapipe_gesture\Assets\StreamingAssets\new_kws_model_float32.tflite`
- `D:\Unity Integration\backend_unity\mediapipe_gesture\Assets\Scripts\GestureDetector.cs`
- `D:\Unity Integration\backend_unity\mediapipe_gesture\Assets\Scripts\heartbeat1.cs`
- The existing TFLite Unity package in `Packages\manifest.json`.

The model's SHA-256 matches the Project A model. The original Project A files were not changed. A source backup of the three modified files is at `D:\Unity Integration\backend_unity\mediapipe_gesture\ConfigBackup_VoiceIntegration_2026-11-07`.

## Backend services and commands

The existing backend source is at `D:\Unity Integration\backend_unity\ar-vr-smart-health-monitor`. Open separate Windows Command Prompt windows for the three services. Create and install the shared environment once:

```cmd
cd /d "D:\Unity Integration\backend_unity\ar-vr-smart-health-monitor"
python -m venv .venv
.venv\Scripts\activate.bat
python -m pip install --upgrade pip
python -m pip install -r requirements.txt
```

**REST backend, port 5000:**

```cmd
cd /d "D:\Unity Integration\backend_unity\ar-vr-smart-health-monitor"
.venv\Scripts\activate.bat
cd /d "D:\Unity Integration\backend_unity\ar-vr-smart-health-monitor\ar-vr-IOMT\API project"
python app.py
```

**Simulator UI/control service, port 5050:**

```cmd
cd /d "D:\Unity Integration\backend_unity\ar-vr-smart-health-monitor"
.venv\Scripts\activate.bat
cd /d "D:\Unity Integration\backend_unity\ar-vr-smart-health-monitor\ar-vr-IOMT\simulator"
python app.py
```

**ML prediction service, port 7070:**

```cmd
cd /d "D:\Unity Integration\backend_unity\ar-vr-smart-health-monitor"
.venv\Scripts\activate.bat
cd /d "D:\Unity Integration\backend_unity\ar-vr-smart-health-monitor\AI ML IOMT"
python -X utf8 app.py
```

Relevant routes, verified in source:

- Unity patient vitals: `GET http://127.0.0.1:5000/api/v1/combined/latest`
- Publisher state: `GET http://127.0.0.1:5000/api/v1/publisher/status`
- ML prediction: `GET http://127.0.0.1:7070/api/v1/ml/latest`
- Simulator start: `POST http://127.0.0.1:5050/start`, JSON `{"selection":"3"}` and `Content-Type: application/json`
- Simulator stop: `POST http://127.0.0.1:5050/stop`, form request with an empty body

The simulator start/stop service informs the REST publisher API. Unity does not call a new endpoint for voice control. The separate `ARVR_Healthcare_Backend` folder is not used by the active Unity dashboard; it is a different port-5000 service with an InfluxDB dependency.

## Unity and Quest setup

Open the Unity project at `D:\Unity Integration\backend_unity\mediapipe_gesture` and run the active build scene, `Assets\Scenes\MainVR.unity`. The scene already contains the `PublisherApi` and `DashboardManager` components; the voice bootstrap discovers them at runtime, so no manual KWS component assignment is required.

On Windows Editor, the default service addresses use localhost. On Meta Quest, localhost points to the headset. In the existing scene component Inspector fields, set:

- `PublisherApi.simulatorBaseUrl` to `http://<PC LAN IPv4 address>:5050`.
- `DashboardManager.backendBaseUrl` to `http://<PC LAN IPv4 address>:5000`.
- `DashboardManager.mlServiceBaseUrl` to `http://<PC LAN IPv4 address>:7070`.

Find the PC address with `ipconfig`; use its IPv4 address on the same network as Quest. Ensure the PC firewall permits Quest-to-PC traffic on ports 5000, 5050, and 7070. The app asks Android for microphone permission at runtime. The existing Android StreamingAssets path is read with UnityWebRequest, and the model input/output shapes are validated before microphone capture starts.

## KWS settings

The existing listener uses `new_kws_model_float32.tflite` and the configured output label order `stop`, `follow`, `go`, `off`, `on`, `visual`, `unknown`. It converts the selected microphone's mono/stereo capture and actual sample rate into a mono 16 kHz window, rejects near-silence before peak normalization, then uses 40 MFCC values, FFT 400, and hop 160. Commands still require confidence strictly above 0.90 and use a 5-second cooldown. The model input `[1, 40, 101, 1]` and output `[1, 7]` are validated at load time.

This model runs inside Unity. There is no Python KWS server, TCP voice port, or KWS Python environment to start. Do not run the old Project A `VoiceCommandReceiver` or its port-5050 TCP configuration; port 5050 belongs to the existing HTTP simulator service in Project B.

## Verification and limits

- **Source build:** Compiled the full Unity C# source set against the installed TensorFlowLite assembly and both new scripts. Result: 0 errors and 76 warnings. Warnings are from existing MediaPipe/sample fields and obsolete APIs. Unity's generated `.csproj` did not automatically list the TFLite assembly or new files, so validation temporarily supplied those entries and restored the generated project file afterward.
- **Model identity:** SHA-256 comparison confirmed Project A and Project B `new_kws_model_float32.tflite` are identical.
- **Code inspection:** Confirmed the target scene has the existing publisher/dashboard components, the gesture detector still calls the same publisher methods, and backend URLs/ports match source.
- **Not executed:** Live microphone recognition, TFLite inference on headset, REST calls against running services, Unity Editor scene play, and Meta Quest build/device checks. The Unity Editor process had the project open, which prevented a separate batch Unity compile; no Unity editor window was available to inspect. These require the running Editor/device and backend services.

## Troubleshooting

- If voice does not start, confirm Android microphone permission is granted and check Unity Console for model load or microphone errors.
- If logs say the model input/output shape is unsupported, verify the active model is `Assets\StreamingAssets\new_kws_model_float32.tflite`; do not replace it with one of the other model files without checking its labels.
- If gesture and voice simulator control cannot connect, confirm the simulator service is running on port 5050 and its `PublisherApi` address points to the PC from Quest.
- If vitals or predictions show errors, confirm REST service port 5000 and ML service port 7070 are running; for Quest, replace localhost in the two dashboard Inspector fields with the PC LAN address.
- If recognition is delayed, account for the configured 5-second cooldown and the one-second microphone window.
