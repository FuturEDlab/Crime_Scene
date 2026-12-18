using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Remove this world-space button when the settings panel calls SetTimeOfDay directly.
[RequireComponent(typeof(Button))]
public class TemporaryDayNightButton : MonoBehaviour
{
    [SerializeField] private TMP_Text label;

    private void Start()
    {
        GetComponent<Button>().onClick.AddListener(Toggle);
        RefreshLabel();
    }

    private void Update()
    {
        // Also usable away from the starting area or without a VR pointer.
        if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame)
            Toggle();
    }

    private void Toggle()
    {
        var settings = SettingsManager.Instance;
        settings.SetTimeOfDay(settings.CurrentSettings.environment.timeOfDay == "night", "temporaryButton");
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        bool night = SettingsManager.Instance.CurrentSettings.environment.timeOfDay == "night";
        label.text = night ? "Switch to Day" : "Switch to Night";
    }
}
