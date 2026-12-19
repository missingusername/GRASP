using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro; 

public class ObjectSpawner : MonoBehaviour
{
    [Header("Data")]
    [SerializeField] private ItemDatabase itemDatabase;

    [Header("UI References")]
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private Transform itemGridContent; // The Layout Group transform
    [SerializeField] private GameObject itemButtonPrefab; // Prefab with Button & Image & Text

    [Header("Tool Icons")]
    [SerializeField] private Sprite drawCubeIcon;
    [SerializeField] private Sprite aiGenerateIcon;

    [Header("Spawning Settings")]
    [SerializeField] private float spawnDistance = 2f;
    [SerializeField] private Camera playerCamera;
    
    // State
    private bool isMenuOpen = false;
    private PlayerController playerController;
    private InputAction toggleMenuAction;

    private void Awake()
    {
        toggleMenuAction = new InputAction("ToggleMenu", binding: "<Keyboard>/tab"); // Use Tab to toggle
        toggleMenuAction.performed += ctx => ToggleMenu();
        
        playerController = GetComponent<PlayerController>(); // Assumes on Player Prefab
        if (playerCamera == null) playerCamera = Camera.main;

        if (menuPanel != null)
        {
            menuPanel.SetActive(false);
        }
    }
    
    private void OnEnable()
    {
        toggleMenuAction.Enable();
    }

    private void OnDisable()
    {
        toggleMenuAction.Disable();
    }

    private void Start()
    {
        PopulateUI();
    }

    private void SetButtonIcon(GameObject btnObj, Sprite icon)
    {
        if (btnObj == null || icon == null) return;
        Transform iconTransform = btnObj.transform.Find("Icon");
        if (iconTransform != null)
        {
            Image iconImg = iconTransform.GetComponent<Image>();
            if (iconImg != null)
            {
                iconImg.sprite = icon;
            }
        }
    }

    private void PopulateUI()
    {
        if (itemButtonPrefab == null || itemGridContent == null) {
            Debug.LogError("ObjectSpawner: UI References missing!");
            return;
        }

        // Clean existing children
        foreach (Transform child in itemGridContent) {
            Destroy(child.gameObject);
        }

        // Create special "Draw Cube" Button
        if (itemButtonPrefab != null && itemGridContent != null)
        {
            GameObject drawBtnObj = Instantiate(itemButtonPrefab, itemGridContent);
            Button drawBtn = drawBtnObj.GetComponent<Button>();
            
            SetButtonIcon(drawBtnObj, drawCubeIcon);

            TextMeshProUGUI drawTextTmp = drawBtnObj.GetComponentInChildren<TextMeshProUGUI>();
            if (drawTextTmp != null) drawTextTmp.text = "Draw Cube";
            else {
                Text drawTxt = drawBtnObj.GetComponentInChildren<Text>();
                if (drawTxt != null) drawTxt.text = "Draw Cube";
            }
            
            drawBtn.onClick.AddListener(StartDrawCubeMode);
        }

        // Create special "AI Generate Furniture" Button
        if (itemButtonPrefab != null && itemGridContent != null)
        {
            GameObject aiBtnObj = Instantiate(itemButtonPrefab, itemGridContent);
            Button aiBtn = aiBtnObj.GetComponent<Button>();
            
            SetButtonIcon(aiBtnObj, aiGenerateIcon);

            TextMeshProUGUI aiTextTmp = aiBtnObj.GetComponentInChildren<TextMeshProUGUI>();
            if (aiTextTmp != null) aiTextTmp.text = "AI Generate";
            else {
                Text aiTxt = aiBtnObj.GetComponentInChildren<Text>();
                if (aiTxt != null) aiTxt.text = "AI Generate";
            }
            
            aiBtn.onClick.AddListener(StartAIFurnitureMode);
        }

        // Generate Buttons
        foreach (var item in itemDatabase.items)
        {
            GameObject btnObj = Instantiate(itemButtonPrefab, itemGridContent);
            Button btn = btnObj.GetComponent<Button>();
            
            // Set Icon
            SetButtonIcon(btnObj, item.icon);

            // Set Name (optional)
            TextMeshProUGUI textTmp = btnObj.GetComponentInChildren<TextMeshProUGUI>();
            if (textTmp != null) textTmp.text = item.displayName;
            else {
                // Fallback to legacy Text
                Text txt = btnObj.GetComponentInChildren<Text>();
                if (txt != null) txt.text = item.displayName;
            }

            // Add Click Listener
            btn.onClick.AddListener(() => SpawnObject(item.prefab));
        }

        // Generate Buttons for dynamic items (if any exist outside database)
        foreach (var item in dynamicItems)
        {
            GameObject btnObj = Instantiate(itemButtonPrefab, itemGridContent);
            Button btn = btnObj.GetComponent<Button>();
            
            SetButtonIcon(btnObj, item.icon);

            TextMeshProUGUI textTmp = btnObj.GetComponentInChildren<TextMeshProUGUI>();
            if (textTmp != null) textTmp.text = item.displayName;
            else {
                Text txt = btnObj.GetComponentInChildren<Text>();
                if (txt != null) txt.text = item.displayName;
            }

            btn.onClick.AddListener(() => SpawnObject(item.prefab));
        }
    }

    private System.Collections.Generic.List<ItemDatabase.ItemEntry> dynamicItems = new System.Collections.Generic.List<ItemDatabase.ItemEntry>();

    public void AddDynamicItem(string displayName, GameObject prefab, Sprite icon)
    {
        ItemDatabase.ItemEntry newItem = new ItemDatabase.ItemEntry
        {
            displayName = displayName,
            prefab = prefab,
            icon = icon
        };

        if (itemDatabase != null)
        {
            itemDatabase.items.Add(newItem);
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(itemDatabase);
            UnityEditor.AssetDatabase.SaveAssets();
#endif
        }
        else
        {
            dynamicItems.Add(newItem);
        }

        PopulateUI();
    }

    private void StartDrawCubeMode()
    {
        // Close Menu first
        ToggleMenu();

        // Start CubeDrawer
        CubeDrawer cubeDrawer = GetComponent<CubeDrawer>();
        if (cubeDrawer == null) cubeDrawer = gameObject.AddComponent<CubeDrawer>();
        
        cubeDrawer.StartDrawingMode();
    }

    private void StartAIFurnitureMode()
    {
        // Close Menu first
        ToggleMenu();

        // Open AI Prompt Panel in AIFurnitureUIManager
        AIFurnitureUIManager aiUiMgr = FindFirstObjectByType<AIFurnitureUIManager>();
        if (aiUiMgr != null)
        {
            aiUiMgr.OpenPromptPanel();
        }
        else
        {
            Debug.LogError("[ObjectSpawner] AIFurnitureUIManager not found in scene!");
        }
    }

    private void ToggleMenu()
    {
        // Don't allow opening the spawner menu if another UI (like descriptions) is already stealing the mouse.
        if (!isMenuOpen && Cursor.lockState != CursorLockMode.Locked) return;

        isMenuOpen = !isMenuOpen;
        
        // Toggle UI Visibility
        if (menuPanel != null)
            menuPanel.SetActive(isMenuOpen);

        // Toggle Cursor & Player Movement
        if (isMenuOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (playerController) playerController.enabled = false; // Disable movement
        }
        else
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (playerController) playerController.enabled = true; // Re-enable movement
        }
    }

    public void SpawnObject(GameObject prefabToSpawn)
    {
        if (prefabToSpawn == null) return;

        // Generate random color and use hex code as identifier
        Color pickedColor = Random.ColorHSV(0f, 1f, 0.65f, 1f, 0.65f, 1f);
        string pickedHexCode = $"#{ColorUtility.ToHtmlStringRGB(pickedColor)}";

        // Calculate spawn position in front of player
        Vector3 spawnPos = playerCamera.transform.position + playerCamera.transform.forward * spawnDistance;
        
        // Instantiate
        GameObject newObj = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);

        // -- Setup OOP Logic --
        // We want to use FurnitureObject, which is our new Base Class for interactable items with data.
        
        // Check if it already has it
        FurnitureObject furniture = newObj.GetComponent<FurnitureObject>();

        // If not, check if it has the old "InteractableObject" and upgrade it
        if (furniture == null) {
            InteractableObject oldInteract = newObj.GetComponent<InteractableObject>();
            if (oldInteract != null) {
                // We destroy the old component (runtime only)
                Destroy(oldInteract);
            }
            
            // Add the new improved component
            furniture = newObj.AddComponent<FurnitureObject>();
        }

        // Apply Data
        if (furniture != null)
        {
            furniture.Initialize(pickedHexCode, pickedColor);

            TaggableObject taggable = newObj.GetComponent<TaggableObject>();
            if (taggable == null)
            {
                taggable = newObj.AddComponent<TaggableObject>();
            }

            taggable.InitializeMetadata(pickedHexCode, pickedHexCode);

            Debug.Log($"[ObjectSpawner] Spawning '{pickedHexCode}' with color {pickedColor} (R:{pickedColor.r:F2}, G:{pickedColor.g:F2}, B:{pickedColor.b:F2})");
        }
        else
        {
            Debug.Log($"[ObjectSpawner] Spawning '{newObj.name}' (No color data used or FurnitureObject missing)");
        }

        // Cleanup old SecondaryColorData scripts if they exist on the prefab to avoid conflicts
        try {
            SecondaryColorData oldColorData = newObj.GetComponent<SecondaryColorData>();
            if (oldColorData != null) Destroy(oldColorData);
        } catch {}

        // Close menu after selection (optional workflow)
        ToggleMenu();
    }
}
