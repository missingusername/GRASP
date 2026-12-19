using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "New Prompt Preset Database", menuName = "Scene Constructor/Prompt Preset Database")]
public class PromptPresetDatabase : ScriptableObject
{
    [System.Serializable]
    public class PromptOption
    {
        [Tooltip("The display label shown in the UI dropdown (e.g. 'Photorealistic', 'Outside', 'Day')")]
        public string optionLabel = "Default";

        [Tooltip("The text value appended to the prompt string. If left blank, optionLabel is used.")]
        public string promptValue = "";

        public string GetEffectivePromptValue()
        {
            return string.IsNullOrWhiteSpace(promptValue) ? optionLabel : promptValue.Trim();
        }
    }

    [System.Serializable]
    public class PromptCategory
    {
        [Tooltip("The title/name of the category (e.g. 'artstyle', 'location', 'time', 'lighting')")]
        public string categoryName = "category";

        [Tooltip("Optional prefix prepended to this category's prompt output (e.g. 'artstyle: ' or 'location: ')")]
        public string promptPrefix = "";

        [Tooltip("List of selectable options for this dropdown category")]
        public List<PromptOption> options = new List<PromptOption>();

        [Tooltip("Default selected option index in the dropdown")]
        public int defaultIndex = 0;
    }

    [System.Serializable]
    public class DepthStrengthOption
    {
        [Tooltip("The display label shown in the UI dropdown (e.g. 'Off (0%)', 'Low (20%)', 'Medium (40%)', 'High (70%)', 'Very High (100%)')")]
        public string optionLabel = "Medium (40%)";

        [Tooltip("The numerical float value passed to ComfyUI Node 44 (e.g. 0.0, 0.2, 0.4, 0.7, 1.0)")]
        public float strengthValue = 0.4f;
    }

    [System.Serializable]
    public class DepthStrengthCategory
    {
        [Tooltip("Whether to generate a Depth Strength dropdown in the UI menu")]
        public bool enableDepthDropdown = true;

        [Tooltip("The title/name of the category label shown in the UI")]
        public string categoryName = "Depth Strength:";

        [Tooltip("List of selectable depth strength options")]
        public List<DepthStrengthOption> options = new List<DepthStrengthOption>();

        [Tooltip("Default selected option index in the dropdown")]
        public int defaultIndex = 0;
    }

    [Tooltip("Categories of prompt options to expose in the UI as dropdowns")]
    public List<PromptCategory> categories = new List<PromptCategory>();

    [Header("Depth Map Strength Dropdown (Node 44)")]
    [Tooltip("Settings and preset options for the ComfyUI depth map strength dropdown")]
    public DepthStrengthCategory depthStrength = new DepthStrengthCategory();
}
