using UnityEngine;
using System;
using System.Collections;
using System.IO;
using TensorFlowLite;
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

    private const float COMMAND_COOLDOWN_SECONDS = 5f;
    private const float COMMAND_CONFIDENCE_THRESHOLD = 0.90f;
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
    public APIManager apiManager;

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

        if (apiManager == null)
            apiManager = FindFirstObjectByType<APIManager>();

        if (apiManager == null)
            Debug.LogError("APIManager reference is not assigned.");

        // ----------------------------------------------
        // Load TFLite model
        // ----------------------------------------------

        if (!LoadModel())
        {
            Debug.LogError("KWS MODEL LOAD FAILED!");
            yield break;
        }

        // ----------------------------------------------
        // Microphone
        // ----------------------------------------------

        if (Microphone.devices.Length == 0)
        {
            Debug.LogError("NO MICROPHONE FOUND!");
            yield break;
        }

        microphoneName = Microphone.devices[0];

        Debug.Log("Using microphone: " + microphoneName);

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

        lastMicPosition = 0;
        microphoneReady = true;

        Debug.Log("MICROPHONE ALWAYS ON");
        Debug.Log("KWS READY - Listening continuously...");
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

            float[] audio =
                new float[microphoneClip.samples];

            microphoneClip.GetData(audio, 0);

            Debug.Log(
                "Audio samples: " + audio.Length
            );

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

    private bool LoadModel()
    {
        try
        {
            string modelPath =
                Path.Combine(
                    Application.streamingAssetsPath,
                    MODEL_FILE_NAME
                );

            Debug.Log(
                "Loading model from: " + modelPath
            );

            if (!File.Exists(modelPath))
            {
                Debug.LogError(
                    "MODEL FILE NOT FOUND!"
                );

                return false;
            }

            byte[] modelData =
                File.ReadAllBytes(modelPath);

            Debug.Log(
                "Model size: " +
                modelData.Length +
                " bytes"
            );

            // IMPORTANT:
            // Explicitly create InterpreterOptions
            // because the installed package has a
            // constructor issue when options is null.

            interpreterOptions =
                new InterpreterOptions();

            interpreter =
                new Interpreter(
                    modelData,
                    interpreterOptions
                );

            interpreter.AllocateTensors();

            Debug.Log(
                "KWS MODEL LOADED SUCCESSFULLY"
            );

            // ------------------------------------------
            // Input information
            // ------------------------------------------

            int inputCount =
                interpreter.GetInputTensorCount();

            Debug.Log(
                "Input tensor count: " +
                inputCount
            );

            if (inputCount != 1)
            {
                Debug.LogError(
                    "KWS model must have exactly one input tensor."
                );

                interpreter.Dispose();
                interpreter = null;
                return false;
            }

            var inputInfo = interpreter.GetInputTensorInfo(0);

            Debug.Log(
                "Input name: " + inputInfo.name
            );

            Debug.Log(
                "Input type: " + inputInfo.type
            );

            Debug.Log(
                "Input shape: [" +
                string.Join(", ", inputInfo.shape) +
                "]"
            );

            if (
                inputInfo.shape.Length != 4 ||
                inputInfo.shape[0] != 1 ||
                inputInfo.shape[1] != N_MFCC ||
                inputInfo.shape[2] != 101 ||
                inputInfo.shape[3] != 1
            )
            {
                Debug.LogError(
                    "KWS input shape must be [1, " +
                    N_MFCC +
                    ", 101, 1] to match MFCC preprocessing."
                );

                interpreter.Dispose();
                interpreter = null;
                return false;
            }

            // ------------------------------------------
            // Output information
            // ------------------------------------------

            int outputCount =
                interpreter.GetOutputTensorCount();

            Debug.Log(
                "Output tensor count: " +
                outputCount
            );

            if (outputCount != 1)
            {
                Debug.LogError(
                    "KWS model must have exactly one output tensor."
                );

                interpreter.Dispose();
                interpreter = null;
                return false;
            }

            var outputInfo = interpreter.GetOutputTensorInfo(0);

            Debug.Log(
                "Output name: " + outputInfo.name
            );

            Debug.Log(
                "Output type: " + outputInfo.type
            );

            Debug.Log(
                "Output shape: [" +
                string.Join(", ", outputInfo.shape) +
                "]"
            );

            if (
                outputInfo.shape.Length != 2 ||
                outputInfo.shape[0] != 1 ||
                outputInfo.shape[1] != LABELS.Length
            )
            {
                Debug.LogError(
                    "KWS output shape must be [1, " +
                    LABELS.Length +
                    "] to match the command labels."
                );

                interpreter.Dispose();
                interpreter = null;
                return false;
            }

            return true;
        }
        catch (Exception e)
        {
            Debug.LogError(
                "TFLITE LOAD ERROR: " +
                e
            );

            return false;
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

            switch (predictedLabel)
            {
                case "stop":
                    if (!RequireAPIManager())
                        break;

                    apiManager.StopMonitoring();
                    StartCommandCooldown();
                    break;

                case "go":
                case "follow":
                    if (!RequireAPIManager())
                        break;

                    apiManager.StartMonitoring();
                    StartCommandCooldown();
                    break;

                case "on":
                    if (!RequireAPIManager())
                        break;

                    apiManager.StartSimulator();
                    StartCommandCooldown();
                    break;

                case "off":
                    if (!RequireAPIManager())
                        break;

                    apiManager.StopSimulator();
                    StartCommandCooldown();
                    break;

                case "visual":
                    if (!RequireAPIManager())
                        break;

                    apiManager.ShowVisualOnly();
                    StartCommandCooldown();
                    break;

                default:
                    Debug.Log("KWS: Unknown command - ignored.");
                    break;
            }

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

    private bool RequireAPIManager()
    {
        if (apiManager != null)
            return true;

        Debug.LogError("APIManager reference is not assigned!");
        return false;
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
