using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;

public class AIFurnitureUIManager : MonoBehaviour
{
    public static AIFurnitureUIManager Instance { get; private set; }

    [Header("Prompt Input Panel")]
    [Tooltip("Panel containing the input field and generate button.")]
    [SerializeField] private GameObject aiPromptPanel;
    [SerializeField] private TMP_InputField promptInputField;
    [SerializeField] private Button generateButton;
    [SerializeField] private Button closePromptButton;
    [SerializeField] private TextMeshProUGUI statusText;
    [Tooltip("Optional banner panel GameObject for status text.")]
    [SerializeField] private GameObject statusBanner;

    [Header("Image Selection Panel")]
    [Tooltip("Panel displaying the 4 generated image variations.")]
    [SerializeField] private GameObject imageSelectionPanel;
    [Tooltip("RawImages for displaying the 4 generated variations.")]
    [SerializeField] private RawImage[] imageDisplays = new RawImage[4];
    [Tooltip("Clickable buttons corresponding to each of the 4 images.")]
    [SerializeField] private Button[] imageSelectButtons = new Button[4];
    [SerializeField] private Button closeSelectionButton;
    [Tooltip("Button to regenerate another set of 4 variations using the same prompt.")]
    [SerializeField] private Button regenerateButton;

    // Selected output state
    public Texture2D SelectedTexture { get; private set; }
    public string SelectedFilePath { get; private set; }

    // State
    private PlayerController playerController;
    private string currentPrompt;

    // Public property to check if AI Furniture UI panels are active
    public bool IsInputActive => (aiPromptPanel != null && aiPromptPanel.activeSelf) || (imageSelectionPanel != null && imageSelectionPanel.activeSelf);

    private void Update()
    {
        if (IsInputActive && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (imageSelectionPanel != null && imageSelectionPanel.activeSelf) CloseSelectionPanel();
            else if (aiPromptPanel != null && aiPromptPanel.activeSelf) ClosePromptPanel();
        }
    }

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else if (Instance != this) Destroy(gameObject);
    }

    private void Start()
    {
        playerController = FindFirstObjectByType<PlayerController>();

        if (aiPromptPanel != null) aiPromptPanel.SetActive(false);
        if (imageSelectionPanel != null) imageSelectionPanel.SetActive(false);

        if (generateButton != null) generateButton.onClick.AddListener(OnGenerateClicked);
        if (closePromptButton != null) closePromptButton.onClick.AddListener(ClosePromptPanel);
        if (closeSelectionButton != null) closeSelectionButton.onClick.AddListener(CloseSelectionPanel);
        if (regenerateButton != null) regenerateButton.onClick.AddListener(OnRegenerateClicked);

        // Bind image buttons
        for (int i = 0; i < imageSelectButtons.Length; i++)
        {
            int index = i;
            if (imageSelectButtons[i] != null)
            {
                imageSelectButtons[i].onClick.AddListener(() => OnImageOptionSelected(index));
            }
        }
    }

    private void OnEnable()
    {
        SingleObjectAIGenerator.OnStatusUpdate += UpdateStatus;
        SingleObjectAIGenerator.OnBatchGenerated += DisplayGeneratedBatch;
        ThreeDModelAIGenerator.OnStatusUpdate += UpdateStatus;
    }

    private void OnDisable()
    {
        SingleObjectAIGenerator.OnStatusUpdate -= UpdateStatus;
        SingleObjectAIGenerator.OnBatchGenerated -= DisplayGeneratedBatch;
        ThreeDModelAIGenerator.OnStatusUpdate -= UpdateStatus;
    }

    /// <summary>
    /// Opens the AI Furniture prompt input UI panel.
    /// Call this from the "AI Generate Furniture" button in the Furniture Menu.
    /// </summary>
    public void OpenPromptPanel()
    {
        if (aiPromptPanel != null)
        {
            aiPromptPanel.SetActive(true);
            if (promptInputField != null)
            {
                promptInputField.text = "";
                promptInputField.Select();
                promptInputField.ActivateInputField();
            }
        }

        UpdateStatus("Enter a prompt (e.g. 'a victorian era table') and press Generate.");

        // Unlock cursor and pause player movement while using UI
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        if (playerController != null) playerController.enabled = false;
    }

    public void ClosePromptPanel()
    {
        if (aiPromptPanel != null) aiPromptPanel.SetActive(false);
        RestoreCursorAndPlayer();
    }

    public void CloseSelectionPanel()
    {
        if (imageSelectionPanel != null) imageSelectionPanel.SetActive(false);
        RestoreCursorAndPlayer();
    }

    private void OnGenerateClicked()
    {
        if (promptInputField == null || string.IsNullOrWhiteSpace(promptInputField.text))
        {
            UpdateStatus("Please enter a valid furniture description first!");
            return;
        }

        currentPrompt = promptInputField.text.Trim();
        SingleObjectAIGenerator.Instance.GenerateObjectBatch(currentPrompt);
    }

    /// <summary>
    /// Regenerates another set of 4 variations using the previously entered prompt.
    /// </summary>
    public void OnRegenerateClicked()
    {
        if (string.IsNullOrWhiteSpace(currentPrompt))
        {
            if (promptInputField != null && !string.IsNullOrWhiteSpace(promptInputField.text))
            {
                currentPrompt = promptInputField.text.Trim();
            }
        }

        if (string.IsNullOrWhiteSpace(currentPrompt))
        {
            UpdateStatus("No prompt available to regenerate!");
            return;
        }

        UpdateStatus($"Regenerating variations for: '{currentPrompt}'...");
        SingleObjectAIGenerator.Instance.GenerateObjectBatch(currentPrompt);
    }

    private void DisplayGeneratedBatch(Texture2D[] textures, string[] filePaths)
    {
        if (aiPromptPanel != null) aiPromptPanel.SetActive(false);
        if (imageSelectionPanel != null) imageSelectionPanel.SetActive(true);

        for (int i = 0; i < imageDisplays.Length; i++)
        {
            if (i < textures.Length && textures[i] != null)
            {
                if (imageDisplays[i] != null)
                {
                    imageDisplays[i].gameObject.SetActive(true);
                    imageDisplays[i].texture = textures[i];
                }
                if (i < imageSelectButtons.Length && imageSelectButtons[i] != null)
                {
                    imageSelectButtons[i].gameObject.SetActive(true);
                }
            }
            else
            {
                if (imageDisplays[i] != null) imageDisplays[i].gameObject.SetActive(false);
                if (i < imageSelectButtons.Length && imageSelectButtons[i] != null) imageSelectButtons[i].gameObject.SetActive(false);
            }
        }

        // Store active batch paths temporarily
        currentBatchTextures = textures;
        currentBatchPaths = filePaths;

        UpdateStatus("Click on your favorite image to select it for 3D model generation, or Regenerate for new options.");
    }

    private Texture2D[] currentBatchTextures;
    private string[] currentBatchPaths;

    private void OnImageOptionSelected(int index)
    {
        if (currentBatchTextures != null && index >= 0 && index < currentBatchTextures.Length)
        {
            SelectedTexture = currentBatchTextures[index];
            SelectedFilePath = (currentBatchPaths != null && index < currentBatchPaths.Length) ? currentBatchPaths[index] : "";

            Debug.Log($"[AIFurnitureUIManager] Selected image option #{index + 1}: {SelectedFilePath}");
            UpdateStatus($"Selected option #{index + 1}! Starting 3D Model Generation...");

            // Hide selection panel
            CloseSelectionPanel();

            // Trigger 3D Hunyuan v2.1 pipeline & Blender processing
            string userPrompt = !string.IsNullOrWhiteSpace(currentPrompt) ? currentPrompt : (promptInputField != null ? promptInputField.text.Trim() : "AI Furniture");
            ThreeDModelAIGenerator.Instance.Generate3DModelFromImage(SelectedFilePath, SelectedTexture, userPrompt);
        }
    }

    private void UpdateStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
        if (statusBanner != null)
        {
            statusBanner.SetActive(true);
        }
        Debug.Log($"[AIFurnitureUIManager] {message}");
    }

    private void RestoreCursorAndPlayer()
    {
        // Re-lock cursor only if no other UI input panels are open
        if (IsInputActive) return;

        DescriptionInputManager descMgr = FindFirstObjectByType<DescriptionInputManager>();
        if (descMgr != null && descMgr.IsInputActive) return;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (playerController != null) playerController.enabled = true;
    }
}
