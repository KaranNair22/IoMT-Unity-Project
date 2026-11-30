using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

public class PublisherApi : MonoBehaviour
{
    private const string BASE_URL = "http://127.0.0.1:5050";

    public void StartPublisher()
    {
        Debug.Log("Calling START API...");
        StartCoroutine(StartSimulator());
    }

    public void StopPublisher()
    {
        Debug.Log("Calling STOP API...");
        StartCoroutine(StopSimulator());
    }

    IEnumerator StartSimulator()
    {
        string json = "{\"selection\":\"3\"}";

        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);

        UnityWebRequest request =
            new UnityWebRequest(BASE_URL + "/start", "POST");

        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();

        request.SetRequestHeader("Content-Type", "application/json");

        yield return request.SendWebRequest();

        Debug.Log("Request Finished");

        Debug.Log("URL = " + request.url);

        Debug.Log("Response Code = " + request.responseCode);

        Debug.Log("Response = " + request.downloadHandler.text);

#if UNITY_2020_3_OR_NEWER
        if (request.result != UnityWebRequest.Result.Success)
#else
        if (request.isNetworkError || request.isHttpError)
#endif
        {
            Debug.LogError(request.error);
        }
    }

    IEnumerator StopSimulator()
    {
        UnityWebRequest request =
            UnityWebRequest.PostWwwForm(BASE_URL + "/stop", "");

        yield return request.SendWebRequest();

        Debug.Log("Request Finished");

        Debug.Log("URL = " + request.url);

        Debug.Log("Response Code = " + request.responseCode);

        Debug.Log("Response = " + request.downloadHandler.text);

#if UNITY_2020_3_OR_NEWER
        if (request.result != UnityWebRequest.Result.Success)
#else
        if (request.isNetworkError || request.isHttpError)
#endif
        {
            Debug.LogError(request.error);
        }
    }
}