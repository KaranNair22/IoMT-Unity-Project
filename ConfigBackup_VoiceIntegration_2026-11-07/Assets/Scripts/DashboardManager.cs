using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

#region DATA CLASSES

//---------------------------------------------------------
// Stores the latest physiological sensor values received
// from the Flask Backend API.
//---------------------------------------------------------
[System.Serializable]
public class CombinedData
{
    public float heart_rate;
    public float spo2;
    public float temperature;

    public string heart_condition;
    public string spo2_condition;
    public string temp_condition;
}

//---------------------------------------------------------
// Stores the current publisher status
// (running / stopped).
//---------------------------------------------------------
[System.Serializable]
public class PublisherStatus
{
    public string status;
}

//---------------------------------------------------------
// Stores the Machine Learning prediction received from
// the AI Prediction API.
//---------------------------------------------------------
[System.Serializable]
public class MLPrediction
{
    public bool anomaly_detected;
    public float anomaly_score;

    public string condition;
    public string predicted_severity;

    public float confidence_score;

    public float severity_ratio;
    public float threshold;
    public string model;
}

#endregion

public class DashboardManager : MonoBehaviour
{
    //---------------------------------------------------------
    // Reference to the animated heart.
    // Controls heartbeat speed and pause/resume functionality.
    //---------------------------------------------------------
    public Heartbeat heart;

    //=========================================================
    // API CONFIGURATION
    //=========================================================

    //---------------------------------------------------------
    // Flask Backend API
    // Handles sensor data and publisher control.
    //---------------------------------------------------------
    private const string BACKEND_BASE_URL =
        "http://127.0.0.1:5000/api/v1";

    //---------------------------------------------------------
    // Machine Learning Prediction API
    //---------------------------------------------------------
    private const string ML_BASE_URL =
        "http://127.0.0.1:7070/api/v1";

    //=========================================================
    // BACKEND ENDPOINTS
    //=========================================================

    //---------------------------------------------------------
    // Returns latest combined physiological data.
    //---------------------------------------------------------
    private const string COMBINED_API =
        BACKEND_BASE_URL + "/combined/latest";

    //---------------------------------------------------------
    // Returns current publisher state.
    //---------------------------------------------------------
    private const string PUBLISHER_STATUS_API =
        BACKEND_BASE_URL + "/publisher/status";

    //=========================================================
    // MACHINE LEARNING ENDPOINT
    //=========================================================

    //---------------------------------------------------------
    // Returns latest AI prediction.
    //---------------------------------------------------------
    private const string ML_PREDICTION_API =
        ML_BASE_URL + "/ml/latest";

    //=========================================================
    // UI REFERENCES
    //=========================================================

    [Header("Patient Vitals")]

    public TMP_Text heartRateText;
    public TMP_Text spo2Text;
    public TMP_Text temperatureText;

    [Header("Heart Condition")]

    public TMP_Text heartConditionText;

    //---------------------------------------------------------
    // Optional: SpO₂ and temperature conditions from the same
    // combined response (spo2_condition, temp_condition).
    //---------------------------------------------------------
    [Header("Sensor Conditions")]

    public TMP_Text spo2ConditionText;
    public TMP_Text temperatureConditionText;

    [Header("Publisher Status")]

    public TMP_Text publisherText;

    [Header("AI Prediction")]

    public GameObject conditionRow;
    public GameObject severityRow;
    public GameObject confidenceRow;

    public TMP_Text conditionText;
    public TMP_Text severityText;
    public TMP_Text confidenceText;

    //=========================================================
    // UNITY START
    //=========================================================

    //---------------------------------------------------------
    // Starts continuous dashboard updates.
    //---------------------------------------------------------
    void Start()
    {
        StartCoroutine(UpdateDashboard());
    }

    //=========================================================
    // MAIN DASHBOARD UPDATE LOOP
    //=========================================================

    //---------------------------------------------------------
    // Refreshes:
    // 1. Sensor data
    // 2. Publisher status
    // 3. AI prediction
    // every one second.
    //---------------------------------------------------------
    IEnumerator UpdateDashboard()
    {
        while (true)
        {
            yield return StartCoroutine(GetLatestData());

            yield return StartCoroutine(GetPublisherStatus());

            yield return StartCoroutine(GetMLPrediction());

            yield return new WaitForSeconds(1f);
        }
    }

    //=========================================================
    // GET LATEST SENSOR DATA
    //=========================================================

    //---------------------------------------------------------
    // Retrieves latest Heart Rate, SpO₂ and Temperature
    // from the Flask backend and updates the dashboard.
    //---------------------------------------------------------
    IEnumerator GetLatestData()
    {
        UnityWebRequest request =
            UnityWebRequest.Get(COMBINED_API);

        yield return request.SendWebRequest();

#if UNITY_2020_3_OR_NEWER
        if (request.result != UnityWebRequest.Result.Success)
#else
        if (request.isNetworkError || request.isHttpError)
#endif
        {
            Debug.LogError("Combined API Error : " + request.error);

            heartRateText.text = "--";
            spo2Text.text = "--";
            temperatureText.text = "--";
            heartConditionText.text = "--";

            if (spo2ConditionText != null)
                spo2ConditionText.text = "--";

            if (temperatureConditionText != null)
                temperatureConditionText.text = "--";

            yield break;
        }

        Debug.Log(request.downloadHandler.text);

        CombinedData data =
            JsonUtility.FromJson<CombinedData>(
                request.downloadHandler.text);

        heartRateText.text =
            data.heart_rate.ToString("F0") + " BPM";

        spo2Text.text =
            data.spo2.ToString("F1") + " %";

        temperatureText.text =
            data.temperature.ToString("F1") + " °C";

        heartConditionText.text =
            data.heart_condition;

        if (spo2ConditionText != null)
            spo2ConditionText.text = data.spo2_condition;

        if (temperatureConditionText != null)
            temperatureConditionText.text = data.temp_condition;
    }

    //=========================================================
    // GET PUBLISHER STATUS
    //=========================================================

    //---------------------------------------------------------
    // Checks whether the simulator publisher is running.
    //
    // If running:
    //     Resume heartbeat animation.
    //
    // If stopped:
    //     Pause heartbeat animation.
    //---------------------------------------------------------
    IEnumerator GetPublisherStatus()
    {
        UnityWebRequest request =
            UnityWebRequest.Get(PUBLISHER_STATUS_API);

        yield return request.SendWebRequest();

#if UNITY_2020_3_OR_NEWER
        if (request.result != UnityWebRequest.Result.Success)
#else
        if (request.isNetworkError || request.isHttpError)
#endif
        {
            publisherText.text = "Disconnected";
            yield break;
        }

        PublisherStatus status =
            JsonUtility.FromJson<PublisherStatus>(
                request.downloadHandler.text);

        publisherText.text = status.status;

        if (status.status == "running")
        {
            heart.ResumeHeart();
        }
        else
        {
            heart.StopHeart();
        }
    }

    //=========================================================
    // GET MACHINE LEARNING PREDICTION
    //=========================================================

    //---------------------------------------------------------
    // Retrieves latest AI prediction and updates:
    //
    // • Patient Condition
    // • Predicted Severity
    // • Confidence Score
    //
    // Also adjusts heartbeat speed based on predicted
    // severity level.
    //---------------------------------------------------------
    IEnumerator GetMLPrediction()
    {
        UnityWebRequest request =
            UnityWebRequest.Get(ML_PREDICTION_API);

        yield return request.SendWebRequest();

#if UNITY_2020_3_OR_NEWER
        if (request.result != UnityWebRequest.Result.Success)
#else
        if (request.isNetworkError || request.isHttpError)
#endif
        {
            Debug.LogWarning("ML API Error : " + request.error);

            conditionRow.SetActive(false);
            severityRow.SetActive(false);
            confidenceRow.SetActive(false);

            yield break;
        }

        MLPrediction ml =
            JsonUtility.FromJson<MLPrediction>(
                request.downloadHandler.text);

        //-------------------------------------------------
        // Display predicted medical condition.
        //-------------------------------------------------
        if (!string.IsNullOrEmpty(ml.condition))
        {
            conditionRow.SetActive(true);
            conditionText.text = ml.condition;
        }
        else
        {
            conditionRow.SetActive(false);
        }

        //-------------------------------------------------
        // Display predicted severity and dynamically
        // control heartbeat speed.
        //-------------------------------------------------
        if (!string.IsNullOrEmpty(ml.predicted_severity))
        {
            severityRow.SetActive(true);
            severityText.text = ml.predicted_severity;

            switch (ml.predicted_severity.ToLower())
            {
                case "normal":
                    heart.SetHeartRate(72);
                    break;

                case "mild":
                    heart.SetHeartRate(90);
                    break;

                case "moderate":
                    heart.SetHeartRate(110);
                    break;

                case "critical":
                    heart.SetHeartRate(140);
                    break;

                default:
                    heart.SetHeartRate(72);
                    break;
            }
        }
        else
        {
            severityRow.SetActive(false);
        }

        //-------------------------------------------------
        // Display AI confidence score.
        //-------------------------------------------------
        if (ml.confidence_score > 0)
        {
            confidenceRow.SetActive(true);

            confidenceText.text =
                ml.confidence_score.ToString("F1") + " %";
        }
        else
        {
            confidenceRow.SetActive(false);
        }
    }
}