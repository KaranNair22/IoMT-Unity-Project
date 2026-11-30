using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class PublisherApi : MonoBehaviour
{
    private bool requestInFlight;
    private bool hasRequestedState;
    private bool requestedRunning;
    private bool hasConfirmedState;
    private bool confirmedRunning;

    public void StartPublisher()
    {
        RequestPublisherState(true);
    }

    public void StopPublisher()
    {
        RequestPublisherState(false);
    }

    private void RequestPublisherState(bool running)
    {
        requestedRunning = running;
        hasRequestedState = true;

        if (requestInFlight)
            return;

        if (hasConfirmedState && confirmedRunning == requestedRunning)
        {
            hasRequestedState = false;
            Debug.Log("Publisher already " + (running ? "running." : "stopped."));
            return;
        }

        StartCoroutine(SendPublisherCommand(requestedRunning));
    }

    private IEnumerator SendPublisherCommand(bool running)
    {
        requestInFlight = true;
        string command = running ? "start" : "stop";

        using (UnityWebRequest request = running
                   ? CreateStartRequest(APIConfig.BuildUrl(APIConfig.SimulatorBaseUrl, APIConfig.SimulatorStartPath))
                   : UnityWebRequest.PostWwwForm(APIConfig.BuildUrl(APIConfig.SimulatorBaseUrl, APIConfig.SimulatorStopPath), ""))
        {
            request.timeout = 5;
            Debug.Log("Calling simulator " + command + " API: " + request.url);
            yield return request.SendWebRequest();

            bool succeeded = request.result == UnityWebRequest.Result.Success;
            if (succeeded)
            {
                confirmedRunning = running;
                hasConfirmedState = true;
                Debug.Log("Simulator " + command + " response (" + request.responseCode + "): " +
                          request.downloadHandler.text);
            }
            else
            {
                Debug.LogError("Simulator " + command + " failed: " + request.error +
                               " (HTTP " + request.responseCode + ")");
            }

            requestInFlight = false;

            if (hasRequestedState && hasConfirmedState && requestedRunning == confirmedRunning)
            {
                hasRequestedState = false;
            }
            else if (hasRequestedState && (succeeded || requestedRunning != running))
            {
                StartCoroutine(SendPublisherCommand(requestedRunning));
                yield break;
            }

            hasRequestedState = false;
        }
    }

    private static UnityWebRequest CreateStartRequest(string url)
    {
        byte[] body = Encoding.UTF8.GetBytes("{\"selection\":\"3\"}");
        UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
        request.uploadHandler = new UploadHandlerRaw(body);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        return request;
    }
}
