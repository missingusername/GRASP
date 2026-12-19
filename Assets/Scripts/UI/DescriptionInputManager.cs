using UnityEngine;
using TMPro; // Assuming TextMeshPro for input field
using UnityEngine.UI;
using UnityEngine.InputSystem;

public class DescriptionInputManager : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject inputPanel;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private Button submitButton;
    [SerializeField] private Button cancelButton;

    [Header("World Space UI")]
    [SerializeField] private GameObject descriptionTagPrefab; // The World Space Canvas prefab

    // State
    private TaggableObject pendingTaggable;
    private Vector3 pendingHitPosition;
    private PlayerController playerController;

    // Public accessor for other scripts to check state
    public bool IsInputActive => inputPanel != null && inputPanel.activeSelf;

    private void Start()
    {
        playerController = FindFirstObjectByType<PlayerController>();

        if (inputPanel != null) inputPanel.SetActive(false);
        
        if (submitButton != null) submitButton.onClick.AddListener(OnSubmit);
        if (cancelButton != null) cancelButton.onClick.AddListener(OnCancel);
    }

    private void Update()
    {
        if (IsInputActive && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            OnCancel();
        }
    }

    public void OpenInputFor(TaggableObject taggable, Vector3 hitPosition)
    {
        pendingTaggable = taggable;
        pendingHitPosition = (taggable != null && taggable.HasDescriptionTag) ? taggable.CurrentTagWorldPosition : hitPosition;
        
        // Show UI
        if (inputPanel != null)
        {
            inputPanel.SetActive(true);
            
            // Clear previous text
            if (inputField != null)
            {
                inputField.text = pendingTaggable != null ? pendingTaggable.description : "";
                inputField.Select();
                inputField.ActivateInputField();
            }
        }

        // Unlock Cursor and freeze movement
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        
        if (playerController != null) playerController.enabled = false;
    }

    private void OnSubmit()
    {
        if (pendingTaggable != null && inputField != null)
        {
            // Simple validation: just trim
            string text = inputField.text.Trim();
            
            if (!string.IsNullOrEmpty(text))
            {
                // Pass the PREFAB to the furniture, let it handle instantiation
                pendingTaggable.SetDescription(text, descriptionTagPrefab, pendingHitPosition);
            }
        }
        
        CloseInput();
    }

    private void OnCancel()
    {
        CloseInput();
    }

    private void CloseInput()
    {
        if (inputPanel != null) inputPanel.SetActive(false);
        
        pendingTaggable = null;

        // Lock Cursor & Enable Movement
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        
        if (playerController != null) playerController.enabled = true;
    }
}
