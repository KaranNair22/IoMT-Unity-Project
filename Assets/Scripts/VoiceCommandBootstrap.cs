using UnityEngine;

public static class VoiceCommandBootstrap
{
    private const string RuntimeObjectName = "Unity KWS Voice Commands";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void StartVoiceCommands()
    {
        if (!Application.isPlaying || GameObject.Find(RuntimeObjectName) != null)
            return;

        PublisherApi publisher = Object.FindFirstObjectByType<PublisherApi>();
        DashboardManager dashboard = Object.FindFirstObjectByType<DashboardManager>();

        GameObject host = new GameObject(RuntimeObjectName);
        Object.DontDestroyOnLoad(host);

        VoiceCommandAdapter adapter = host.AddComponent<VoiceCommandAdapter>();
        adapter.Initialize(publisher, dashboard);

        KWSMicrophoneTest kws = host.AddComponent<KWSMicrophoneTest>();
        kws.commandAdapter = adapter;

        GestureDetector gestures = Object.FindFirstObjectByType<GestureDetector>();
        if (gestures == null)
            gestures = host.AddComponent<GestureDetector>();
        gestures.api = publisher;
        gestures.commandAdapter = adapter;

        if (publisher == null || dashboard == null)
            Debug.LogWarning("Voice input will start, but one or more voice command targets are missing from the active scene (PublisherApi/DashboardManager).");

        Debug.Log("Unity KWS voice listener and Quest OpenXR hand gesture detector started.");
    }
}
