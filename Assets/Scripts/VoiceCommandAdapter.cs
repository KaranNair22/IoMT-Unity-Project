using UnityEngine;

public class VoiceCommandAdapter : MonoBehaviour
{
    public PublisherApi publisherApi;
    public DashboardManager dashboardManager;

    public void Initialize(PublisherApi publisher, DashboardManager dashboard)
    {
        publisherApi = publisher;
        dashboardManager = dashboard;
    }

    public bool HandleVoiceCommand(string command)
    {
        if (string.IsNullOrWhiteSpace(command))
            return false;

        switch (command.Trim().ToLowerInvariant())
        {
            case "on":
                if (dashboardManager == null)
                {
                    Debug.LogError("Voice ON needs the existing DashboardManager.");
                    return false;
                }
                dashboardManager.StartAIPrediction();
                return true;

            case "off":
                if (dashboardManager == null)
                {
                    Debug.LogError("Voice OFF could not find DashboardManager.");
                    return false;
                }
                dashboardManager.StopAIPrediction();
                return true;

            case "go":
                if (publisherApi == null || dashboardManager == null)
                {
                    Debug.LogError("Voice GO needs the existing PublisherApi and DashboardManager.");
                    return false;
                }
                publisherApi.StartPublisher();
                dashboardManager.StartDashboard();
                return true;

            case "follow":
                if (dashboardManager == null)
                {
                    Debug.LogError("Voice monitoring command could not find DashboardManager.");
                    return false;
                }
                dashboardManager.StartMonitoring();
                return true;

            case "stop":
                if (dashboardManager == null)
                {
                    Debug.LogError("Voice STOP could not find DashboardManager.");
                    return false;
                }
                dashboardManager.StopMonitoring();
                return true;

            case "visual":
                if (dashboardManager == null)
                {
                    Debug.LogError("Voice VISUAL could not find DashboardManager.");
                    return false;
                }
                dashboardManager.ToggleVisualOnly();
                return true;

            case "unknown":
                Debug.Log("Unknown voice class ignored.");
                return false;

            default:
                Debug.LogWarning("Unsupported KWS label ignored: " + command);
                return false;
        }
    }
}
