using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;

public class GeneratedImageDisplay : MonoBehaviour
{
    private static GeneratedImageDisplay _instance;
    public static GeneratedImageDisplay Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<GeneratedImageDisplay>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("GeneratedImageDisplay");
                    _instance = go.AddComponent<GeneratedImageDisplay>();
                }
            }
            return _instance;
        }
    }

    [Header("UI References (Assign in Unity Inspector)")]
    [Tooltip("The main UI Canvas component.")]
    [SerializeField] private Canvas displayCanvas;
    
    [Tooltip("The modal panel GameObject containing the RawImage and close button.")]
    [SerializeField] private GameObject imagePanel;
    
    [Tooltip("The RawImage component that displays the generated AI texture.")]
    [SerializeField] private RawImage imageDisplay;
    
    [Tooltip("TextMeshPro text component for showing progress status.")]
    [SerializeField] private TextMeshProUGUI statusText;
    
    [Tooltip("Optional banner panel GameObject for status text.")]
    [SerializeField] private GameObject statusBanner;
    
    [Tooltip("Button to close/hide the image panel.")]
    [SerializeField] private Button closeButton;

    [Header("World Space Display (Optional)")]
    [Tooltip("Optional 3D renderer in the scene to display the generated texture.")]
    public Renderer worldSpaceScreenRenderer;

    [Header("Input Settings")]
    public Key toggleKey = Key.V;

    private Texture2D currentTexture;
    private float statusFadeTimer = 0f;
    private const float StatusFadeDuration = 6f;

    private void Awake()
    {
        if (_instance == null) _instance = this;
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(HideDisplay);
        }

        // Hide image panel on start if assigned
        if (imagePanel != null)
        {
            imagePanel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        ComfyUIBridge.OnStatusUpdated += HandleStatusUpdate;
        ComfyUIBridge.OnImageGenerated += HandleImageGenerated;
    }

    private void OnDisable()
    {
        ComfyUIBridge.OnStatusUpdated -= HandleStatusUpdate;
        ComfyUIBridge.OnImageGenerated -= HandleImageGenerated;
    }

    private void Update()
    {
        // Toggle display when V key is pressed (only when no UI panels are open and cursor is locked)
        if (Cursor.lockState == CursorLockMode.Locked && Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame)
        {
            ToggleDisplay();
        }

        // Close display when Escape key is pressed
        if (imagePanel != null && imagePanel.activeSelf && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            HideDisplay();
        }

        // Auto-fade status banner after delay
        if (statusFadeTimer > 0f)
        {
            statusFadeTimer -= Time.deltaTime;
            if (statusFadeTimer <= 0f && statusBanner != null)
            {
                statusBanner.SetActive(false);
            }
        }
    }

    public void HandleStatusUpdate(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
        if (statusBanner != null)
        {
            statusBanner.SetActive(true);
        }
        statusFadeTimer = StatusFadeDuration;
        Debug.Log($"[GeneratedImageDisplay] Status: {message}");
    }

    public void HandleImageGenerated(Texture2D texture)
    {
        if (texture == null) return;

        currentTexture = texture;

        if (imageDisplay != null)
        {
            imageDisplay.texture = currentTexture;

            AspectRatioFitter aspectFitter = imageDisplay.GetComponent<AspectRatioFitter>();
            if (aspectFitter != null && texture.height > 0)
            {
                aspectFitter.aspectRatio = (float)texture.width / texture.height;
            }
        }

        if (worldSpaceScreenRenderer != null)
        {
            worldSpaceScreenRenderer.material.mainTexture = currentTexture;
        }

        ShowDisplay();
        HandleStatusUpdate("AI Image Ready! (Press 'V' to toggle view)");
    }

    public void ShowDisplay()
    {
        if (imagePanel != null && currentTexture != null)
        {
            imagePanel.SetActive(true);
        }
    }

    public void HideDisplay()
    {
        if (imagePanel != null)
        {
            imagePanel.SetActive(false);
        }
    }

    public void ToggleDisplay()
    {
        if (imagePanel == null)
        {
            Debug.LogWarning("[GeneratedImageDisplay] Cannot toggle: Image Panel reference is not assigned in the Inspector!");
            return;
        }

        if (imagePanel.activeSelf)
        {
            HideDisplay();
        }
        else if (currentTexture != null)
        {
            ShowDisplay();
        }
        else
        {
            Debug.Log("[GeneratedImageDisplay] No AI image has been generated yet to display.");
        }
    }
}
