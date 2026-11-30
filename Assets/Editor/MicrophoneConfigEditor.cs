using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(MicrophoneConfig))]
public class MicrophoneConfigEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty selectedDevice = serializedObject.FindProperty("selectedDeviceName");
        string[] devices = Microphone.devices ?? new string[0];

        List<string> options = new List<string>
        {
            "Automatic (prefer Quest microphone)",
            "System Default"
        };
        options.AddRange(devices);

        int selectedIndex = 0;
        if (selectedDevice.stringValue == MicrophoneConfig.SystemDefaultDevice)
        {
            selectedIndex = 1;
        }
        else if (!string.IsNullOrEmpty(selectedDevice.stringValue))
        {
            int deviceIndex = System.Array.FindIndex(devices, device =>
                string.Equals(device, selectedDevice.stringValue, System.StringComparison.OrdinalIgnoreCase));

            if (deviceIndex >= 0)
                selectedIndex = deviceIndex + 2;
            else
            {
                options.Add("Unavailable: " + selectedDevice.stringValue);
                selectedIndex = options.Count - 1;
            }
        }

        int newIndex = EditorGUILayout.Popup("Microphone", selectedIndex, options.ToArray());
        if (newIndex == 0)
            selectedDevice.stringValue = "";
        else if (newIndex == 1)
            selectedDevice.stringValue = MicrophoneConfig.SystemDefaultDevice;
        else if (newIndex < devices.Length + 2)
            selectedDevice.stringValue = devices[newIndex - 2];

        if (devices.Length == 0)
            EditorGUILayout.HelpBox("Unity currently reports no named microphone devices. Connect or enable a microphone, then refresh.", MessageType.Warning);
        else
            EditorGUILayout.HelpBox("Choose a device to use for voice commands. The saved choice is used when that device is available.", MessageType.Info);

        if (GUILayout.Button("Refresh Microphone List"))
            Repaint();

        serializedObject.ApplyModifiedProperties();
    }
}
