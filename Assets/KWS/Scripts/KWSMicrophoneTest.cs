using UnityEngine;
using System;
using System.Collections;
using System.IO;
using TensorFlowLite;
using UnityEngine.Networking;
using UnityEngine.XR;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

public class KWSMicrophoneTest : MonoBehaviour
{
    // ======================================================
    // MICROPHONE
    // ======================================================

    private AudioClip microphoneClip;

    private const int SAMPLE_RATE = 16000;
    private const int RECORD_SECONDS = 1;

    private string microphoneName;
    private int lastMicPosition = 0;

    private bool microphoneReady = false;
    private bool processingAudio = false;

    // ======================================================
    // COMMAND COOLDOWN
    // ======================================================

    private const float COMMAND_COOLDOWN_SECONDS = 1f;
    private const float COMMAND_CONFIDENCE_THRESHOLD = 0.90f;
    // Do not peak-normalize near-silence: it turns room/microphone noise into
    // full-scale input and can produce confident false command predictions.
    private const float MIN_AUDIO_RMS = 0.002f;
    private const float MIN_AUDIO_PEAK = 0.01f;
    private float commandCooldown = 0f;

    // ======================================================
    // MFCC SETTINGS
    // ======================================================

    private const int N_MFCC = 40;
    private const int N_FFT = 400;
    private const int HOP_LENGTH = 160;
    private const int N_MELS = 128;

    // ======================================================
    // TFLITE
    // ======================================================

    private Interpreter interpreter;
    private InterpreterOptions interpreterOptions;

    [Header("IoMT Control")]
    public VoiceCommandAdapter commandAdapter;

    private const string MODEL_FILE_NAME =
        "new_kws_model_float32.tflite";

    private readonly string[] LABELS =
    {
        "stop",
        "follow",
        "go",
        "off",
        "on",
        "visual",
        "unknown"
    };

    // ======================================================
    // START
    // ======================================================

    private IEnumerator Start()
    {
        Debug.Log("========== KWS TFLITE CONTINUOUS MODE ==========");

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            Permission.RequestUserPermission(Permission.Microphone);
            float waitSeconds = 0f;
            while (!Permission.HasUserAuthorizedPermission(Permission.Microphone) && waitSeconds < 30f)
            {
                waitSeconds += Time.unscaledDeltaTime;
                yield return null;
            }

            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                Debug.LogError("Microphone permission was not granted; KWS voice commands are unavailable.");
                yield break;
            }
        }
#endif

        if (commandAdapter == null)
            commandAdapter = FindFirstObjectByType<VoiceCommandAdapter>();

        // ----------------------------------------------
        // Load TFLite model
        // ----------------------------------------------

        yield return LoadModel();
        if (interpreter == null)
        {
            Debug.LogError("KWS MODEL LOAD FAILED!");
            yield break;
        }

        // ----------------------------------------------
        // Microphone
        // ----------------------------------------------

        string[] availableMicrophones = Microphone.devices;
        Debug.Log("Available microphones: " +
                  (availableMicrophones.Length == 0
                      ? "(Unity reports no named devices)"
                      : string.Join(" | ", availableMicrophones)));
        MicrophoneConfig microphoneConfig = MicrophoneConfig.Load();
        string configuredMicrophone = microphoneConfig != null
            ? microphoneConfig.SelectedDeviceName
            : "";
        bool systemDefaultSelected = configuredMicrophone == MicrophoneConfig.SystemDefaultDevice;
        microphoneName = SelectMicrophone(availableMicrophones, configuredMicrophone);

        if (Application.isEditor && string.IsNullOrEmpty(microphoneName) && !systemDefaultSelected)
        {
            Debug.LogWarning("Meta Quest microphone was not listed by Unity in Play Mode. " +
                             "Quest Link must expose its Oculus/Meta microphone as a Windows input device; " +
                             "the system default microphone will be used until it is available.");
        }

        Debug.Log("Using microphone: " + (string.IsNullOrEmpty(microphoneName)
            ? (systemDefaultSelected
                ? "system default (manually selected)"
                : (IsMetaQuestRuntime() ? "platform default (Meta Quest headset)" : "system default"))
            : microphoneName));

        // Continuous microphone recording
        microphoneClip = Microphone.Start(
            microphoneName,
            true,
            RECORD_SECONDS,
            SAMPLE_RATE
        );

        if (microphoneClip == null)
        {
            Debug.LogError("FAILED TO START MICROPHONE!");
            yield break;
        }

        // Quest can take a short time to expose a recording position after
        // Microphone.Start. Wait for actual audio capture before processing.
        float microphoneStartWait = 0f;
        while (Microphone.GetPosition(microphoneName) <= 0 && microphoneStartWait < 5f)
        {
            microphoneStartWait += Time.unscaledDeltaTime;
            yield return null;
        }

        if (Microphone.GetPosition(microphoneName) <= 0)
        {
            Debug.LogError("Microphone did not begin recording. Check the app's microphone permission " +
                           "and the selected device's privacy/settings.");
            Microphone.End(microphoneName);
            yield break;
        }

        Debug.Log("Microphone format: " + microphoneClip.frequency + " Hz, " +
                  microphoneClip.channels + " channel(s), " + microphoneClip.samples + " frames.");

        lastMicPosition = 0;
        microphoneReady = true;

        Debug.Log("MICROPHONE ALWAYS ON");
        Debug.Log("KWS READY - Listening continuously...");
    }

    private static string SelectMicrophone(string[] devices, string configuredMicrophone)
    {
        if (configuredMicrophone == MicrophoneConfig.SystemDefaultDevice)
            return null;

        if (!string.IsNullOrWhiteSpace(configuredMicrophone))
        {
            if (devices != null)
            {
                for (int i = 0; i < devices.Length; i++)
                {
                    if (string.Equals(devices[i], configuredMicrophone, StringComparison.OrdinalIgnoreCase))
                        return devices[i];
                }
            }

            Debug.LogWarning("Selected microphone is not currently available: " + configuredMicrophone +
                             ". Falling back to automatic microphone selection.");
        }

        // Quest Link exposes the headset mic to the Editor as a Windows audio
        // device, commonly named "Headset Microphone (Oculus Virtual Audio
        // Device)". Match Quest vendor names explicitly so another generic
        // headset or virtual input is not selected by mistake.
        if (devices != null)
        {
            for (int i = 0; i < devices.Length; i++)
            {
                if (IsQuestMicrophone(devices[i]))
                    return devices[i];
            }
        }

        // On standalone Quest, null selects Android's platform microphone.
        // On desktop, retain the default-input fallback if Quest Link is not
        // exposing its virtual microphone to Windows.
        return null;
    }

    private static bool IsMetaQuestRuntime()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        // This project targets Quest as its standalone Android XR device.
        return XRSettings.isDeviceActive;
#else
        return false;
#endif
    }

    private static bool IsQuestMicrophone(string deviceName)
    {
        if (string.IsNullOrEmpty(deviceName))
            return false;

        string name = deviceName.ToLowerInvariant();
        return name.Contains("oculus") || name.Contains("meta quest") ||
               name.Contains("quest 2") || name.Contains("quest2") ||
               name.Contains("quest");
    }

    // ======================================================
    // UPDATE
    // ======================================================

    private void Update()
    {
        if (!microphoneReady)
            return;

        if (microphoneClip == null)
            return;

        // --------------------------------------------------
        // 5-second command cooldown
        // --------------------------------------------------

        if (commandCooldown > 0f)
        {
            commandCooldown -= Time.deltaTime;

            return;
        }

        // --------------------------------------------------
        // Do not process another audio window while the
        // current one is being processed
        // --------------------------------------------------

        if (processingAudio)
            return;

        int currentPosition =
            Microphone.GetPosition(microphoneName);

        // --------------------------------------------------
        // Detect microphone buffer loop
        //
        // Because the microphone is recording continuously
        // into a 1-second looping AudioClip, the position
        // becomes smaller when the buffer wraps around.
        // --------------------------------------------------

        if (currentPosition < lastMicPosition)
        {
            ProcessCurrentAudio();
        }

        lastMicPosition = currentPosition;
    }

    // ======================================================
    // PROCESS CURRENT AUDIO
    // ======================================================

    private void ProcessCurrentAudio()
    {
        if (processingAudio)
            return;

        processingAudio = true;

        Debug.Log(
            "========== PROCESSING 1-SECOND AUDIO =========="
        );

        Debug.Log("1-second audio window captured.");

        try
        {
            // ----------------------------------------------
            // Get audio
            // ----------------------------------------------

            float[] capturedAudio =
                new float[microphoneClip.samples * microphoneClip.channels];

            if (!microphoneClip.GetData(capturedAudio, 0))
            {
                Debug.LogWarning("KWS audio capture failed for the current microphone window.");
                return;
            }

            float[] audio = ResampleToMono16Khz(
                capturedAudio,
                microphoneClip.channels,
                microphoneClip.frequency);

            if (audio.Length != SAMPLE_RATE)
            {
                Debug.LogWarning("KWS expected a 1-second 16 kHz input window but got " +
                                 audio.Length + " samples.");
                return;
            }

            Debug.Log(
                "Audio samples: " + audio.Length
            );

            float rms;
            float peak;
            MeasureAudioLevel(audio, out rms, out peak);
            if (rms < MIN_AUDIO_RMS || peak < MIN_AUDIO_PEAK)
            {
                Debug.Log("KWS window ignored as silence/low-level noise (RMS=" +
                          rms.ToString("F5") + ", peak=" + peak.ToString("F5") + ").");
                return;
            }

            // ==================================================
            // STEP 1: PEAK NORMALIZATION
            // ==================================================

            PeakNormalize(audio);

            Debug.Log(
                "Peak normalization completed."
            );

            // ==================================================
            // STEP 2: MFCC
            // ==================================================

            float[,] mfcc =
                CalculateMFCC(audio);

            Debug.Log(
                "MFCC calculated: [" +
                mfcc.GetLength(0) +
                ", " +
                mfcc.GetLength(1) +
                "]"
            );

            // ==================================================
            // STEP 3: STANDARDIZATION
            // ==================================================

            StandardizeMFCC(mfcc);

            Debug.Log(
                "MFCC standardization completed."
            );

            // ==================================================
            // STEP 4: CHECK SHAPE
            // ==================================================

            Debug.Log(
                "FINAL MFCC SHAPE: [1, " +
                mfcc.GetLength(0) +
                ", " +
                mfcc.GetLength(1) +
                ", 1]"
            );

            Debug.Log(
                "Expected shape: [1, 40, 101, 1]"
            );

            if (
                mfcc.GetLength(0) != 40 ||
                mfcc.GetLength(1) != 101
            )
            {
                Debug.LogError(
                    "MFCC SHAPE DOES NOT MATCH MODEL!"
                );

                return;
            }

            Debug.Log(
                "SUCCESS: MFCC SHAPE MATCHES MODEL!"
            );

            // ==================================================
            // STEP 5: TFLITE INFERENCE
            // ==================================================

            RunInference(mfcc);
        }
        catch (Exception e)
        {
            Debug.LogError(
                "AUDIO PROCESSING ERROR: " + e
            );
        }
        finally
        {
            processingAudio = false;

            Debug.Log(
                "Ready for next audio window..."
            );
        }
    }

    // ======================================================
    // LOAD TFLITE MODEL
    // ======================================================

    private IEnumerator LoadModel()
    {
        string modelPath = Path.Combine(Application.streamingAssetsPath, MODEL_FILE_NAME);
        Debug.Log("Loading KWS model from: " + modelPath);

        byte[] modelData = null;
#if UNITY_ANDROID && !UNITY_EDITOR
        using (UnityWebRequest request = UnityWebRequest.Get(modelPath))
        {
            request.timeout = 30;
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Could not read KWS model from Android StreamingAssets: " + request.error);
                yield break;
            }
            modelData = request.downloadHandler.data;
        }
#else
        if (!File.Exists(modelPath))
        {
            Debug.LogError("KWS model file not found: " + modelPath);
            yield break;
        }
        modelData = File.ReadAllBytes(modelPath);
#endif

        if (modelData == null || modelData.Length == 0)
        {
            Debug.LogError("KWS model file was empty.");
            yield break;
        }

        try
        {
            Debug.Log("KWS model size: " + modelData.Length + " bytes");
            interpreterOptions = new InterpreterOptions();
            interpreter = new Interpreter(modelData, interpreterOptions);
            interpreter.AllocateTensors();

            int inputCount = interpreter.GetInputTensorCount();
            if (inputCount != 1)
                throw new System.InvalidOperationException("KWS model must have exactly one input tensor.");

            var inputInfo = interpreter.GetInputTensorInfo(0);
            Debug.Log("KWS input " + inputInfo.name + " " + inputInfo.type + " [" +
                      string.Join(", ", inputInfo.shape) + "]");
            if (inputInfo.shape.Length != 4 || inputInfo.shape[0] != 1 ||
                inputInfo.shape[1] != N_MFCC || inputInfo.shape[2] != 101 || inputInfo.shape[3] != 1)
                throw new System.InvalidOperationException("KWS input must have shape [1, 40, 101, 1].");

            int outputCount = interpreter.GetOutputTensorCount();
            if (outputCount != 1)
                throw new System.InvalidOperationException("KWS model must have exactly one output tensor.");

            var outputInfo = interpreter.GetOutputTensorInfo(0);
            Debug.Log("KWS output " + outputInfo.name + " " + outputInfo.type + " [" +
                      string.Join(", ", outputInfo.shape) + "]");
            if (outputInfo.shape.Length != 2 || outputInfo.shape[0] != 1 || outputInfo.shape[1] != LABELS.Length)
                throw new System.InvalidOperationException("KWS output must have shape [1, " + LABELS.Length + "].");

            Debug.Log("KWS model loaded successfully. Labels: " + string.Join(", ", LABELS));
        }
        catch (Exception e)
        {
            Debug.LogError("TFLite load error: " + e);
            if (interpreter != null)
            {
                interpreter.Dispose();
                interpreter = null;
            }
        }
    }

    // ======================================================
    // RUN TFLITE INFERENCE
    // ======================================================

    private void RunInference(float[,] mfcc)
    {
        try
        {
            Debug.Log(
                "========== TFLITE INFERENCE =========="
            );

            // ------------------------------------------
            // Create model input
            //
            // Shape:
            // [1, 40, 101, 1]
            // ------------------------------------------

            float[,,,] input =
                new float[1, N_MFCC, 101, 1];

            for (int i = 0; i < N_MFCC; i++)
            {
                for (int j = 0; j < 101; j++)
                {
                    input[0, i, j, 0] =
                        mfcc[i, j];
                }
            }

            Debug.Log(
                "Input tensor prepared: [1, 40, 101, 1]"
            );

            // ------------------------------------------
            // Send input to TFLite
            // ------------------------------------------

            interpreter.SetInputTensorData(
                0,
                input
            );

            // ------------------------------------------
            // Run model
            // ------------------------------------------

            interpreter.Invoke();

            Debug.Log(
                "TFLite inference completed."
            );

            // ------------------------------------------
            // Output order matches LABELS.
            // ------------------------------------------

            float[,] output =
                new float[1, LABELS.Length];

            interpreter.GetOutputTensorData(
                0,
                output
            );

            int predictedIndex = 0;
            float highestProbability = output[0, 0];

            Debug.Log(
                "----------------------------------"
            );

            for (int i = 0; i < LABELS.Length; i++)
            {
                Debug.Log(
                    LABELS[i].ToUpper() +
                    " : " +
                    output[0, i].ToString("F6")
                );

                if (output[0, i] > highestProbability)
                {
                    highestProbability = output[0, i];
                    predictedIndex = i;
                }
            }

            if (highestProbability <= COMMAND_CONFIDENCE_THRESHOLD)
            {
                Debug.Log(
                    "KWS command ignored: confidence " +
                    (highestProbability * 100f).ToString("F1") +
                    "% is not above 90%."
                );
                return;
            }

            string predictedLabel =
                LABELS[predictedIndex];

            Debug.Log(
                "PREDICTION: " +
                predictedLabel
            );

            if (commandAdapter != null && commandAdapter.HandleVoiceCommand(predictedLabel))
                StartCommandCooldown();
            else if (commandAdapter == null)
                Debug.LogWarning("Voice command was recognized, but VoiceCommandAdapter is missing.");

            Debug.Log(
                "CONFIDENCE: " +
                (highestProbability * 100f).ToString("F1") + "%"
            );

            Debug.Log(
                "========== INFERENCE END =========="
            );
        }
        catch (Exception e)
        {
            Debug.LogError(
                "TFLITE INFERENCE ERROR: " +
                e
            );
        }
    }

    private void StartCommandCooldown()
    {
        commandCooldown = COMMAND_COOLDOWN_SECONDS;
        Debug.Log("KWS: 5-second cooldown started.");
    }

    // ======================================================
    // PEAK NORMALIZATION
    // ======================================================

    private void PeakNormalize(float[] audio)
    {
        float maxValue = 0f;

        for (int i = 0; i < audio.Length; i++)
        {
            float value =
                Mathf.Abs(audio[i]);

            if (value > maxValue)
                maxValue = value;
        }

        if (maxValue > 0f)
        {
            for (int i = 0; i < audio.Length; i++)
            {
                audio[i] /= maxValue;
            }
        }
    }

    private static void MeasureAudioLevel(float[] audio, out float rms, out float peak)
    {
        double sumSquares = 0.0;
        peak = 0f;

        for (int i = 0; i < audio.Length; i++)
        {
            float sample = audio[i];
            float magnitude = Mathf.Abs(sample);
            if (magnitude > peak)
                peak = magnitude;
            sumSquares += (double)sample * sample;
        }

        rms = audio.Length == 0 ? 0f : (float)Math.Sqrt(sumSquares / audio.Length);
    }

    private static float[] ResampleToMono16Khz(float[] interleavedAudio, int channels, int sourceRate)
    {
        if (interleavedAudio == null || channels <= 0 || sourceRate <= 0)
            return new float[0];

        int sourceFrames = interleavedAudio.Length / channels;
        int targetFrames = Mathf.RoundToInt(sourceFrames * (float)SAMPLE_RATE / sourceRate);
        if (sourceFrames <= 0 || targetFrames <= 0)
            return new float[0];

        float[] mono = new float[targetFrames];
        float sourceStep = (float)sourceRate / SAMPLE_RATE;

        for (int targetIndex = 0; targetIndex < targetFrames; targetIndex++)
        {
            float sourcePosition = targetIndex * sourceStep;
            int leftFrame = Mathf.Min((int)sourcePosition, sourceFrames - 1);
            int rightFrame = Mathf.Min(leftFrame + 1, sourceFrames - 1);
            float blend = sourcePosition - leftFrame;
            float mixedSample = 0f;

            for (int channel = 0; channel < channels; channel++)
            {
                float left = interleavedAudio[leftFrame * channels + channel];
                float right = interleavedAudio[rightFrame * channels + channel];
                mixedSample += Mathf.Lerp(left, right, blend);
            }

            mono[targetIndex] = mixedSample / channels;
        }

        return mono;
    }

    // ======================================================
    // MFCC
    // ======================================================

    private float[,] CalculateMFCC(float[] audio)
    {
        int pad =
            N_FFT / 2;

        float[] paddedAudio =
            new float[
                audio.Length +
                (2 * pad)
            ];

        Array.Copy(
            audio,
            0,
            paddedAudio,
            pad,
            audio.Length
        );

        int frameCount =
            1 +
            (paddedAudio.Length - N_FFT)
            / HOP_LENGTH;

        float[,] mfcc =
            new float[
                N_MFCC,
                frameCount
            ];

        float[,] melFilters =
            CreateMelFilterBank();

        float[] window =
            CreateHannWindow();

        float[,] dct =
            CreateDCTTable();

        float[] frame =
            new float[N_FFT];

        float[] powerSpectrum =
            new float[(N_FFT / 2) + 1];

        float[] melEnergy =
            new float[N_MELS];

        float[] logMelEnergy =
            new float[N_MELS];

        for (
            int frameIndex = 0;
            frameIndex < frameCount;
            frameIndex++
        )
        {
            int start =
                frameIndex * HOP_LENGTH;

            // ------------------------------------------
            // Window
            // ------------------------------------------

            for (
                int n = 0;
                n < N_FFT;
                n++
            )
            {
                frame[n] =
                    paddedAudio[start + n]
                    * window[n];
            }

            // ------------------------------------------
            // Power spectrum
            // ------------------------------------------

            CalculatePowerSpectrum(
                frame,
                powerSpectrum
            );

            // ------------------------------------------
            // Mel filter bank
            // ------------------------------------------

            for (
                int m = 0;
                m < N_MELS;
                m++
            )
            {
                float energy = 0f;

                for (
                    int k = 0;
                    k < powerSpectrum.Length;
                    k++
                )
                {
                    energy +=
                        powerSpectrum[k]
                        * melFilters[m, k];
                }

                melEnergy[m] =
                    Mathf.Max(
                        energy,
                        1e-10f
                    );

                logMelEnergy[m] =
                    10f *
                    Mathf.Log10(
                        melEnergy[m]
                    );
            }

            // ------------------------------------------
            // DCT → MFCC
            // ------------------------------------------

            for (
                int c = 0;
                c < N_MFCC;
                c++
            )
            {
                float value = 0f;

                for (
                    int m = 0;
                    m < N_MELS;
                    m++
                )
                {
                    value +=
                        logMelEnergy[m]
                        * dct[c, m];
                }

                mfcc[c, frameIndex] =
                    value;
            }
        }

        return mfcc;
    }

    // ======================================================
    // POWER SPECTRUM
    // ======================================================

    private void CalculatePowerSpectrum(
        float[] frame,
        float[] powerSpectrum
    )
    {
        int half =
            N_FFT / 2;

        for (
            int k = 0;
            k <= half;
            k++
        )
        {
            double real = 0.0;
            double imag = 0.0;

            for (
                int n = 0;
                n < N_FFT;
                n++
            )
            {
                double angle =
                    -2.0 *
                    Math.PI *
                    k *
                    n /
                    N_FFT;

                real +=
                    frame[n] *
                    Math.Cos(angle);

                imag +=
                    frame[n] *
                    Math.Sin(angle);
            }

            powerSpectrum[k] =
                (float)(
                    (real * real +
                     imag * imag)
                    / N_FFT
                );
        }
    }

    // ======================================================
    // HANN WINDOW
    // ======================================================

    private float[] CreateHannWindow()
    {
        float[] window =
            new float[N_FFT];

        for (
            int n = 0;
            n < N_FFT;
            n++
        )
        {
            window[n] =
                0.5f -
                0.5f *
                Mathf.Cos(
                    2f *
                    Mathf.PI *
                    n /
                    N_FFT
                );
        }

        return window;
    }

    // ======================================================
    // MEL FILTER BANK
    // ======================================================

    private float[,] CreateMelFilterBank()
    {
        float[,] filters =
            new float[
                N_MELS,
                (N_FFT / 2) + 1
            ];

        float fMin = 0f;

        float fMax =
            SAMPLE_RATE / 2f;

        float melMin =
            HzToMel(fMin);

        float melMax =
            HzToMel(fMax);

        float[] melPoints =
            new float[N_MELS + 2];

        for (
            int i = 0;
            i < melPoints.Length;
            i++
        )
        {
            melPoints[i] =
                melMin +
                (melMax - melMin) *
                i /
                (N_MELS + 1);
        }

        float[] hzPoints =
            new float[N_MELS + 2];

        for (
            int i = 0;
            i < hzPoints.Length;
            i++
        )
        {
            hzPoints[i] =
                MelToHz(
                    melPoints[i]
                );
        }

        int[] bins =
            new int[N_MELS + 2];

        for (
            int i = 0;
            i < bins.Length;
            i++
        )
        {
            bins[i] =
                Mathf.FloorToInt(
                    (N_FFT + 1) *
                    hzPoints[i] /
                    SAMPLE_RATE
                );

            bins[i] =
                Mathf.Clamp(
                    bins[i],
                    0,
                    N_FFT / 2
                );
        }

        for (
            int m = 1;
            m <= N_MELS;
            m++
        )
        {
            int left =
                bins[m - 1];

            int center =
                bins[m];

            int right =
                bins[m + 1];

            for (
                int k = left;
                k < center;
                k++
            )
            {
                if (center != left)
                {
                    filters[m - 1, k] =
                        (float)(
                            k - left
                        ) /
                        (center - left);
                }
            }

            for (
                int k = center;
                k <= right;
                k++
            )
            {
                if (right != center)
                {
                    filters[m - 1, k] =
                        (float)(
                            right - k
                        ) /
                        (right - center);
                }
            }
        }

        return filters;
    }

    // ======================================================
    // SLANEY MEL SCALE
    // ======================================================

    private float HzToMel(float hz)
    {
        float f_sp =
            200f / 3f;

        float mel =
            hz / f_sp;

        float minLogHz =
            1000f;

        float minLogMel =
            minLogHz / f_sp;

        float logStep =
            Mathf.Log(6.4f) / 27f;

        if (hz >= minLogHz)
        {
            mel =
                minLogMel +
                Mathf.Log(
                    hz / minLogHz
                ) /
                logStep;
        }

        return mel;
    }

    private float MelToHz(float mel)
    {
        float f_sp =
            200f / 3f;

        float minLogHz =
            1000f;

        float minLogMel =
            minLogHz / f_sp;

        float logStep =
            Mathf.Log(6.4f) / 27f;

        if (mel >= minLogMel)
        {
            return
                minLogHz *
                Mathf.Exp(
                    logStep *
                    (mel - minLogMel)
                );
        }

        return mel * f_sp;
    }

    // ======================================================
    // DCT TYPE-II ORTHO
    // ======================================================

    private float[,] CreateDCTTable()
    {
        float[,] table =
            new float[
                N_MFCC,
                N_MELS
            ];

        for (
            int k = 0;
            k < N_MFCC;
            k++
        )
        {
            for (
                int n = 0;
                n < N_MELS;
                n++
            )
            {
                float scale =
                    Mathf.Sqrt(
                        2f / N_MELS
                    );

                if (k == 0)
                {
                    scale =
                        Mathf.Sqrt(
                            1f / N_MELS
                        );
                }

                table[k, n] =
                    scale *
                    Mathf.Cos(
                        Mathf.PI *
                        k *
                        (2f * n + 1f) /
                        (2f * N_MELS)
                    );
            }
        }

        return table;
    }

    // ======================================================
    // STANDARDIZATION
    // ======================================================

    private void StandardizeMFCC(
        float[,] mfcc
    )
    {
        int rows =
            mfcc.GetLength(0);

        int cols =
            mfcc.GetLength(1);

        double sum = 0.0;

        int count =
            rows * cols;

        for (
            int i = 0;
            i < rows;
            i++
        )
        {
            for (
                int j = 0;
                j < cols;
                j++
            )
            {
                sum +=
                    mfcc[i, j];
            }
        }

        double mean =
            sum / count;

        double variance = 0.0;

        for (
            int i = 0;
            i < rows;
            i++
        )
        {
            for (
                int j = 0;
                j < cols;
                j++
            )
            {
                double difference =
                    mfcc[i, j] -
                    mean;

                variance +=
                    difference *
                    difference;
            }
        }

        double std =
            Math.Sqrt(
                variance / count
            );

        for (
            int i = 0;
            i < rows;
            i++
        )
        {
            for (
                int j = 0;
                j < cols;
                j++
            )
            {
                mfcc[i, j] =
                    (float)(
                        (mfcc[i, j] - mean) /
                        (std + 1e-8)
                    );
            }
        }

        Debug.Log(
            "MFCC Mean: " + mean
        );

        Debug.Log(
            "MFCC Std: " + std
        );
    }

    // ======================================================
    // CLEANUP
    // ======================================================

    private void OnDestroy()
    {
        if (
            !string.IsNullOrEmpty(microphoneName) &&
            Microphone.IsRecording(microphoneName)
        )
        {
            Microphone.End(microphoneName);
        }

        microphoneReady = false;

        if (interpreter != null)
        {
            interpreter.Dispose();
            interpreter = null;
        }

        interpreterOptions = null;
    }
}
