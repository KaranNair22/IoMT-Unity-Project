using System.IO;
using UnityEngine;
using TensorFlowLite;

public class KWSModelTest : MonoBehaviour
{
    private static readonly string[] Labels =
    {
        "stop",
        "follow",
        "go",
        "off",
        "on",
        "visual",
        "unknown"
    };

    private Interpreter interpreter;
    private InterpreterOptions options;

    private void Start()
    {
        Debug.Log("========== KWS MODEL TEST ==========");

        string modelPath = Path.Combine(
            Application.streamingAssetsPath,
            "new_kws_model_float32.tflite"
        );

        Debug.Log("Model path: " + modelPath);

        if (!File.Exists(modelPath))
        {
            Debug.LogError("KWS MODEL NOT FOUND!");
            return;
        }

        try
        {
            // --------------------------------
            // Load model
            // --------------------------------

            byte[] modelData = File.ReadAllBytes(modelPath);

            Debug.Log("Model found.");
            Debug.Log("Model size: " + modelData.Length + " bytes");

            // --------------------------------
            // Create explicit TFLite options
            // --------------------------------

            options = new InterpreterOptions();

            // --------------------------------
            // Create interpreter
            // --------------------------------

            interpreter = new Interpreter(
                modelData,
                options
            );

            Debug.Log("TensorFlow Lite interpreter created successfully.");

            // --------------------------------
            // Allocate tensors
            // --------------------------------

            interpreter.AllocateTensors();

            Debug.Log("Tensors allocated successfully.");

            // --------------------------------
            // INPUT
            // --------------------------------

            int inputCount = interpreter.GetInputTensorCount();

            Debug.Log("Input Tensor Count: " + inputCount);

            for (int i = 0; i < inputCount; i++)
            {
                var info = interpreter.GetInputTensorInfo(i);

                Debug.Log(
                    "INPUT " + i +
                    " | Name: " + info.name +
                    " | Type: " + info.type +
                    " | Shape: [" +
                    string.Join(", ", info.shape) +
                    "]"
                );
            }

            // --------------------------------
            // OUTPUT
            // --------------------------------

            int outputCount = interpreter.GetOutputTensorCount();

            Debug.Log("Output Tensor Count: " + outputCount);

            for (int i = 0; i < outputCount; i++)
            {
                var info = interpreter.GetOutputTensorInfo(i);

                Debug.Log(
                    "OUTPUT " + i +
                    " | Name: " + info.name +
                    " | Type: " + info.type +
                    " | Shape: [" +
                    string.Join(", ", info.shape) +
                    "]"
                );
            }

            if (inputCount != 1 || outputCount != 1)
            {
                Debug.LogError(
                    "Expected exactly one input and one output tensor."
                );
                return;
            }

            var inputTensor = interpreter.GetInputTensorInfo(0);
            var outputTensor = interpreter.GetOutputTensorInfo(0);

            if (
                inputTensor.shape.Length != 4 ||
                inputTensor.shape[0] != 1 ||
                inputTensor.shape[1] != 40 ||
                inputTensor.shape[2] != 101 ||
                inputTensor.shape[3] != 1
            )
            {
                Debug.LogError(
                    "Expected model input shape [1, 40, 101, 1]."
                );
                return;
            }

            if (
                outputTensor.shape.Length != 2 ||
                outputTensor.shape[0] != 1 ||
                outputTensor.shape[1] != Labels.Length
            )
            {
                Debug.LogError(
                    "Expected model output shape [1, " +
                    Labels.Length +
                    "] for the seven command labels."
                );
                return;
            }

            float[,,,] testInput = new float[1, 40, 101, 1];
            interpreter.SetInputTensorData(0, testInput);
            interpreter.Invoke();

            float[,] testOutput = new float[1, Labels.Length];
            interpreter.GetOutputTensorData(0, testOutput);

            int predictedIndex = 0;
            for (int i = 0; i < Labels.Length; i++)
            {
                Debug.Log(
                    Labels[i].ToUpper() +
                    " score: " +
                    testOutput[0, i].ToString("F6")
                );

                if (testOutput[0, i] > testOutput[0, predictedIndex])
                    predictedIndex = i;
            }

            Debug.Log(
                "Zero-input inference completed. Highest score: " +
                Labels[predictedIndex]
            );

            // --------------------------------
            // TFLite version
            // --------------------------------

            Debug.Log(
                "TensorFlow Lite Version: " +
                Interpreter.GetVersion()
            );

            Debug.Log("====================================");
            Debug.Log("KWS MODEL LOADED SUCCESSFULLY");
            Debug.Log("====================================");
        }
        catch (System.Exception e)
        {
            Debug.LogError("KWS MODEL LOAD FAILED!");
            Debug.LogError(e);
        }
    }

    private void OnDestroy()
    {
        if (interpreter != null)
        {
            interpreter.Dispose();
            interpreter = null;
        }

        // Do NOT dispose options separately.
        // Interpreter.Dispose() handles the options.
        options = null;
    }
}