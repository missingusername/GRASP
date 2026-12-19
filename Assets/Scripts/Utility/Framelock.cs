using UnityEngine;

public class FramerateManager : MonoBehaviour
{
    [Header("VSync Settings")]
    public bool useVSync = false;

    [Header("Manual Limit (Only works if VSync is OFF)")]
    [Range(-1, 240)]
    public int targetFPS = 60;

    void Awake()
    {
        ApplySettings();
    }

    void OnValidate()
    {
        if (Application.isPlaying)
        {
            ApplySettings();
        }
    }

    private void ApplySettings()
    {
        if (useVSync)
        {
            // 1 = Sync with every VBlank (60fps on 60Hz monitor)
            // 2 = Sync with every second VBlank (30fps on 60Hz monitor)
            QualitySettings.vSyncCount = 1;
        }
        else
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFPS;
        }
    }
}
