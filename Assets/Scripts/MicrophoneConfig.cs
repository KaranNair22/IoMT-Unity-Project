using UnityEngine;

/// <summary>
/// Project-wide microphone choice. Edit the MicrophoneConfig asset in
/// Assets/Resources to choose an available input device.
/// </summary>
[CreateAssetMenu(menuName = "IoMT/Microphone Config", fileName = "MicrophoneConfig")]
public class MicrophoneConfig : ScriptableObject
{
    public const string ResourceName = "MicrophoneConfig";
    public const string SystemDefaultDevice = "__SYSTEM_DEFAULT__";

    [SerializeField] private string selectedDeviceName = "";

    public string SelectedDeviceName
    {
        get { return selectedDeviceName; }
    }

    public static MicrophoneConfig Load()
    {
        return Resources.Load<MicrophoneConfig>(ResourceName);
    }
}
