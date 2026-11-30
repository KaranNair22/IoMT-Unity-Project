using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;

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

[System.Serializable]
public class PublisherStatus
{
    public string status;
}

[System.Serializable]
public class MLPrediction
{
    public bool anomaly_detected;
    public float anomaly_score;
    public string condition;
    // public string ruleBasedHR;
    public string predicted_severity;
    public float confidence_score;
    public float severity_ratio;
    public float threshold;
    public string model;
}

public class DashboardManager : MonoBehaviour
{
    [Header("Heart")]
    public Heartbeat heart;

    [Header("Patient Vitals")]
    public TMP_Text heartRateText;
    public TMP_Text spo2Text;
    public TMP_Text temperatureText;

    [Header("Heart Condition")]
    public TMP_Text heartConditionText;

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

    [SerializeField] private bool monitoring = true;
    [SerializeField] private bool visualOnly;
    [SerializeField] private bool aiPredictionEnabled = true;
    private bool? publisherIsRunning;
    private UnityWebRequest activeRequest;

    private void Start()
    {
        if (heart == null)
            heart = FindFirstObjectByType<Heartbeat>();

        StartCoroutine(UpdateDashboard());
    }

    private IEnumerator UpdateDashboard()
    {
        while (true)
        {
            if (monitoring)
            {
                yield return GetLatestData();
                if (monitoring)
                    yield return GetPublisherStatus();
            }
            if (aiPredictionEnabled)
                yield return GetMLPrediction();

            yield return new WaitForSeconds(1f);
        }
    }

    public void StartMonitoring()
    {
        monitoring = true;
        if (heart != null)
        {
            heart.gameObject.SetActive(true);
            heart.ResumeHeart();
        }
        Debug.Log("Patient monitoring resumed.");
    }

    public void StartDashboard()
    {
        monitoring = true;
        aiPredictionEnabled = true;
        visualOnly = false;

        if (heart != null)
            heart.gameObject.SetActive(true);

        ApplyHeartPublisherState();
        Debug.Log("Dashboard, patient monitoring, and normal heart visualization started.");
    }

    public void StopMonitoring()
    {
        monitoring = false;
        if (activeRequest != null)
            activeRequest.Abort();
        if (heart != null && heart.gameObject.activeSelf)
            heart.StopHeart();
        Debug.Log("Patient monitoring paused.");
    }

    public void StartAIPrediction()
    {
        aiPredictionEnabled = true;
        Debug.Log("AI prediction polling started.");
    }

    public void StopAIPrediction()
    {
        aiPredictionEnabled = false;
        SetActive(conditionRow, false);
        SetActive(severityRow, false);
        SetActive(confidenceRow, false);
        Debug.Log("AI prediction polling stopped.");
    }

    public void ToggleVisualOnly()
    {
        visualOnly = !visualOnly;
        if (heart == null)
        {
            Debug.LogWarning("Visual mode changed, but no Heartbeat is assigned.");
            return;
        }

        if (visualOnly)
        {
            heart.StopHeart();
            heart.gameObject.SetActive(false);
            Debug.Log("Visual-only mode enabled; dashboard polling continues.");
            return;
        }

        heart.gameObject.SetActive(true);
        if (monitoring && publisherIsRunning.HasValue)
        {
            if (publisherIsRunning.Value)
                heart.ResumeHeart();
            else
                heart.StopHeart();
        }
        Debug.Log("Normal heart visualization restored.");
    }

    private IEnumerator GetLatestData()
    {
        using (UnityWebRequest request = UnityWebRequest.Get(
                   APIConfig.BuildUrl(APIConfig.BackendBaseUrl, APIConfig.CombinedLatestPath)))
        {
            request.timeout = 5;
            activeRequest = request;
            yield return request.SendWebRequest();
            if (activeRequest == request)
                activeRequest = null;
            if (!monitoring)
                yield break;

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("Combined API error: " + request.error);
                SetText(heartRateText, "--");
                SetText(spo2Text, "--");
                SetText(temperatureText, "--");
                SetText(heartConditionText, "--");
                SetText(spo2ConditionText, "--");
                SetText(temperatureConditionText, "--");
                yield break;
            }

            CombinedData data = JsonUtility.FromJson<CombinedData>(request.downloadHandler.text);
            if (data == null)
                yield break;

            SetText(heartRateText, data.heart_rate.ToString("F0") + " BPM");
            SetText(spo2Text, data.spo2.ToString("F1") + " %");
            SetText(temperatureText, data.temperature.ToString("F1") + " °C");
            // //////////////////////////////////////////
            // string ruleBasedHR;
            // if (data.heart_rate > 101){
            //     ruleBasedHR = "tachycardia";
            // } else if (data.heart_rate < 60){
            //     ruleBasedHR = "bradycardia";
            // } else {
            //     ruleBasedHR = "normal";
            // }
            // SetText(heartConditionText, ruleBasedHR);
            // ////////////////////////////////////////////
            SetText(heartConditionText, data.heart_condition);
            SetText(spo2ConditionText, data.spo2_condition);
            SetText(temperatureConditionText, data.temp_condition);
        }
    }

    private IEnumerator GetPublisherStatus()
    {
        using (UnityWebRequest request = UnityWebRequest.Get(
                   APIConfig.BuildUrl(APIConfig.BackendBaseUrl, APIConfig.PublisherStatusPath)))
        {
            request.timeout = 5;
            activeRequest = request;
            yield return request.SendWebRequest();
            if (activeRequest == request)
                activeRequest = null;
            if (!monitoring)
                yield break;

            if (request.result != UnityWebRequest.Result.Success)
            {
                SetText(publisherText, "Disconnected");
                yield break;
            }

            PublisherStatus status = JsonUtility.FromJson<PublisherStatus>(request.downloadHandler.text);
            if (status == null)
                yield break;

            SetText(publisherText, status.status);
            publisherIsRunning = status.status == "running";
            ApplyHeartPublisherState();
        }
    }

    private IEnumerator GetMLPrediction()
    {
        using (UnityWebRequest request = UnityWebRequest.Get(
                   APIConfig.BuildUrl(APIConfig.MLServiceBaseUrl, APIConfig.MLLatestPath)))
        {
            request.timeout = 5;
            activeRequest = request;
            yield return request.SendWebRequest();
            if (activeRequest == request)
                activeRequest = null;
            if (!monitoring)
                yield break;

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning("ML API error: " + request.error);
                SetActive(conditionRow, false);
                SetActive(severityRow, false);
                SetActive(confidenceRow, false);
                yield break;
            }

            MLPrediction prediction = JsonUtility.FromJson<MLPrediction>(request.downloadHandler.text);
            if (prediction == null)
                yield break;

            bool hasCondition = !string.IsNullOrEmpty(prediction.condition);
            SetActive(conditionRow, hasCondition);
            if (hasCondition)
                SetText(conditionText, prediction.condition);

            bool hasSeverity = !string.IsNullOrEmpty(prediction.predicted_severity);
            SetActive(severityRow, hasSeverity);
            if (hasSeverity)
            {
                SetText(severityText, prediction.predicted_severity);
                if (heart != null)
                {
                    heart.SetConditionAudio(prediction.predicted_severity);
                    switch (prediction.predicted_severity.ToLowerInvariant())
                    {
                        case "mild": heart.SetHeartRate(90); break;
                        case "moderate": heart.SetHeartRate(110); break;
                        case "critical": heart.SetHeartRate(140); break;
                        default: heart.SetHeartRate(72); break;
                    }
                }
            }

            bool hasConfidence = prediction.confidence_score > 0;
            SetActive(confidenceRow, hasConfidence);
            if (hasConfidence)
                SetText(confidenceText, prediction.confidence_score.ToString("F1") + " %");
        }
    }

    private void ApplyHeartPublisherState()
    {
        if (visualOnly || !monitoring || heart == null || !heart.gameObject.activeSelf ||
            !publisherIsRunning.HasValue)
            return;

        if (publisherIsRunning.Value)
            heart.ResumeHeart();
        else
            heart.StopHeart();
    }

    private static void SetText(TMP_Text target, string value)
    {
        if (target != null)
            target.text = value ?? "";
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null)
            target.SetActive(active);
    }
}
