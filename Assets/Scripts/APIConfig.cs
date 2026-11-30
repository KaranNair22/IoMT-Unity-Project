/// <summary>
/// Central configuration for the Unity project's HTTP services and endpoints.
/// Update service addresses or paths here when the API deployment changes.
/// </summary>
public static class APIConfig
{
    // Keep these service hosts separate; they may run on different machines.
    public static string BackendBaseUrl = "http://127.0.0.1:5000";
    public static string MLServiceBaseUrl = "http://127.0.0.1:7070";
    public static string SimulatorBaseUrl = "http://127.0.0.1:5050";

    // Backend service endpoints.
    public static string CombinedLatestPath = "/api/v1/combined/latest";
    public static string PublisherStatusPath = "/api/v1/publisher/status";
    public static string MLLatestPath = "/api/v1/ml/latest";

    // Simulator service endpoints.
    public static string SimulatorStartPath = "/start";
    public static string SimulatorStopPath = "/stop";

    public static string BuildUrl(string baseUrl, string path)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
            return path;

        return baseUrl.TrimEnd('/') + path;
    }
}
