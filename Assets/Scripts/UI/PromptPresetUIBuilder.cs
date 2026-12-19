using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class PromptPresetUIBuilder : MonoBehaviour
{
    [Header("Preset Database")]
    [SerializeField] private PromptPresetDatabase presetDatabase;

    [Header("UI Construction Container")]
    [Tooltip("Parent transform / Layout Group where category dropdown rows are generated.")]
    [SerializeField] private Transform categoryContainer;

    [Tooltip("Prefab row containing category label and Dropdown (TMP_Dropdown or legacy Dropdown).")]
    [SerializeField] private GameObject categoryRowPrefab;

    [Header("Optional Free-Text Override")]
    [Tooltip("Optional Input Field for adding custom free-text notes/vibe.")]
    [SerializeField] private TMP_InputField manualVibeInputField;

    // Internal tracked dropdown instances
    private class DropdownInstance
    {
        public PromptPresetDatabase.PromptCategory category;
        public TMP_Dropdown tmpDropdown;
        public Dropdown legacyDropdown;
    }

    private readonly List<DropdownInstance> activeDropdowns = new List<DropdownInstance>();
    private TMP_Dropdown depthTmpDropdown;
    private Dropdown depthLegacyDropdown;
    private PromptExporter promptExporter;

    private void Awake()
    {
        promptExporter = FindFirstObjectByType<PromptExporter>();
    }

    private void Start()
    {
        BuildUI();

        if (manualVibeInputField != null)
        {
            manualVibeInputField.onValueChanged.AddListener(_ => OnPresetSelectionChanged());
        }
    }

    /// <summary>
    /// Dynamically generates UI dropdown rows for each category and depth settings in the PromptPresetDatabase.
    /// </summary>
    public void BuildUI()
    {
        activeDropdowns.Clear();
        depthTmpDropdown = null;
        depthLegacyDropdown = null;

        if (presetDatabase == null || categoryContainer == null)
        {
            return;
        }

        // Clear existing generated children
        if (categoryRowPrefab != null)
        {
            foreach (Transform child in categoryContainer)
            {
                Destroy(child.gameObject);
            }
        }

        // 1. Build prompt category dropdowns
        foreach (var category in presetDatabase.categories)
        {
            if (category == null || category.options == null || category.options.Count == 0)
                continue;

            GameObject rowObj = null;

            if (categoryRowPrefab != null)
            {
                rowObj = Instantiate(categoryRowPrefab, categoryContainer);
            }

            TMP_Dropdown tmpDrop = rowObj != null ? rowObj.GetComponentInChildren<TMP_Dropdown>() : null;
            Dropdown legacyDrop = rowObj != null ? rowObj.GetComponentInChildren<Dropdown>() : null;

            // Set Category Label Text
            TextMeshProUGUI labelTmp = rowObj != null ? rowObj.GetComponentInChildren<TextMeshProUGUI>() : null;
            if (labelTmp != null) labelTmp.text = category.categoryName;
            else
            {
                Text labelTxt = rowObj != null ? rowObj.GetComponentInChildren<Text>() : null;
                if (labelTxt != null) labelTxt.text = category.categoryName;
            }

            // Populate TMP_Dropdown
            if (tmpDrop != null)
            {
                tmpDrop.ClearOptions();
                List<TMP_Dropdown.OptionData> optionsData = new List<TMP_Dropdown.OptionData>();
                foreach (var opt in category.options)
                {
                    optionsData.Add(new TMP_Dropdown.OptionData(opt.optionLabel));
                }
                tmpDrop.AddOptions(optionsData);
                tmpDrop.value = Mathf.Clamp(category.defaultIndex, 0, category.options.Count - 1);
                tmpDrop.RefreshShownValue();
                tmpDrop.onValueChanged.AddListener(_ => OnPresetSelectionChanged());
            }
            // Fallback: Legacy Dropdown
            else if (legacyDrop != null)
            {
                legacyDrop.ClearOptions();
                List<Dropdown.OptionData> optionsData = new List<Dropdown.OptionData>();
                foreach (var opt in category.options)
                {
                    optionsData.Add(new Dropdown.OptionData(opt.optionLabel));
                }
                legacyDrop.AddOptions(optionsData);
                legacyDrop.value = Mathf.Clamp(category.defaultIndex, 0, category.options.Count - 1);
                legacyDrop.RefreshShownValue();
                legacyDrop.onValueChanged.AddListener(_ => OnPresetSelectionChanged());
            }

            activeDropdowns.Add(new DropdownInstance
            {
                category = category,
                tmpDropdown = tmpDrop,
                legacyDropdown = legacyDrop
            });
        }

        // 2. Build Depth Strength dropdown (Node 44) if enabled
        if (presetDatabase.depthStrength != null && 
            presetDatabase.depthStrength.enableDepthDropdown && 
            presetDatabase.depthStrength.options != null && 
            presetDatabase.depthStrength.options.Count > 0)
        {
            var depthCategory = presetDatabase.depthStrength;
            GameObject rowObj = null;

            if (categoryRowPrefab != null)
            {
                rowObj = Instantiate(categoryRowPrefab, categoryContainer);
            }

            depthTmpDropdown = rowObj != null ? rowObj.GetComponentInChildren<TMP_Dropdown>() : null;
            depthLegacyDropdown = rowObj != null ? rowObj.GetComponentInChildren<Dropdown>() : null;

            // Set Category Label Text
            TextMeshProUGUI labelTmp = rowObj != null ? rowObj.GetComponentInChildren<TextMeshProUGUI>() : null;
            if (labelTmp != null) labelTmp.text = depthCategory.categoryName;
            else
            {
                Text labelTxt = rowObj != null ? rowObj.GetComponentInChildren<Text>() : null;
                if (labelTxt != null) labelTxt.text = depthCategory.categoryName;
            }

            // Populate TMP_Dropdown
            if (depthTmpDropdown != null)
            {
                depthTmpDropdown.ClearOptions();
                List<TMP_Dropdown.OptionData> optionsData = new List<TMP_Dropdown.OptionData>();
                foreach (var opt in depthCategory.options)
                {
                    optionsData.Add(new TMP_Dropdown.OptionData(opt.optionLabel));
                }
                depthTmpDropdown.AddOptions(optionsData);
                depthTmpDropdown.value = Mathf.Clamp(depthCategory.defaultIndex, 0, depthCategory.options.Count - 1);
                depthTmpDropdown.RefreshShownValue();
                depthTmpDropdown.onValueChanged.AddListener(_ => OnPresetSelectionChanged());
            }
            // Fallback: Legacy Dropdown
            else if (depthLegacyDropdown != null)
            {
                depthLegacyDropdown.ClearOptions();
                List<Dropdown.OptionData> optionsData = new List<Dropdown.OptionData>();
                foreach (var opt in depthCategory.options)
                {
                    optionsData.Add(new Dropdown.OptionData(opt.optionLabel));
                }
                depthLegacyDropdown.AddOptions(optionsData);
                depthLegacyDropdown.value = Mathf.Clamp(depthCategory.defaultIndex, 0, depthCategory.options.Count - 1);
                depthLegacyDropdown.RefreshShownValue();
                depthLegacyDropdown.onValueChanged.AddListener(_ => OnPresetSelectionChanged());
            }
        }

        OnPresetSelectionChanged();
    }

    /// <summary>
    /// Constructs the final overall prompt string based on current category dropdown selections and manual vibe text.
    /// </summary>
    public string GetConstructedPrompt()
    {
        List<string> promptParts = new List<string>();

        foreach (var item in activeDropdowns)
        {
            int selectedIndex = 0;
            if (item.tmpDropdown != null) selectedIndex = item.tmpDropdown.value;
            else if (item.legacyDropdown != null) selectedIndex = item.legacyDropdown.value;

            if (selectedIndex >= 0 && selectedIndex < item.category.options.Count)
            {
                var option = item.category.options[selectedIndex];
                string effectiveValue = option.GetEffectivePromptValue();

                if (!string.IsNullOrEmpty(effectiveValue))
                {
                    string part = !string.IsNullOrEmpty(item.category.promptPrefix)
                        ? $"{item.category.promptPrefix.Trim()} {effectiveValue}"
                        : effectiveValue;
                    promptParts.Add(part);
                }
            }
        }

        if (manualVibeInputField != null && !string.IsNullOrWhiteSpace(manualVibeInputField.text))
        {
            promptParts.Add(manualVibeInputField.text.Trim());
        }

        return string.Join(", ", promptParts);
    }

    /// <summary>
    /// Returns true if a depth strength dropdown is configured and enabled in the preset database.
    /// </summary>
    public bool HasDepthStrengthSetting()
    {
        return presetDatabase != null &&
               presetDatabase.depthStrength != null &&
               presetDatabase.depthStrength.enableDepthDropdown &&
               presetDatabase.depthStrength.options != null &&
               presetDatabase.depthStrength.options.Count > 0;
    }

    /// <summary>
    /// Retrieves the current depth strength value selected in the UI dropdown.
    /// </summary>
    public float GetSelectedDepthStrength()
    {
        if (HasDepthStrengthSetting())
        {
            var depthConfig = presetDatabase.depthStrength;
            int selectedIndex = 0;
            if (depthTmpDropdown != null) selectedIndex = depthTmpDropdown.value;
            else if (depthLegacyDropdown != null) selectedIndex = depthLegacyDropdown.value;
            else selectedIndex = depthConfig.defaultIndex;

            selectedIndex = Mathf.Clamp(selectedIndex, 0, depthConfig.options.Count - 1);
            return depthConfig.options[selectedIndex].strengthValue;
        }

        if (promptExporter == null) promptExporter = FindFirstObjectByType<PromptExporter>();
        if (promptExporter != null)
        {
            return promptExporter.depthMapStrength;
        }

        return 0.4f;
    }

    private void OnPresetSelectionChanged()
    {
        string constructedPrompt = GetConstructedPrompt();
        if (promptExporter == null) promptExporter = FindFirstObjectByType<PromptExporter>();

        if (promptExporter != null)
        {
            promptExporter.overallSceneVibe = constructedPrompt;

            if (HasDepthStrengthSetting())
            {
                promptExporter.depthMapStrength = GetSelectedDepthStrength();
            }
        }
    }
}
