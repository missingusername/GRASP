using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.IO;
using TMPro;

[System.Serializable]
public class FurnitureData
{
    public string name;
    public string description;
}

[System.Serializable]
public class ScenePromptData
{
    public int itemCount;
    public string overallPrompt;
    
    public int batchSize;
    public bool randomSeed;
    public string seed;

    public float samplerCfg;
    public float auraFlowShift;
    public float cfgNorm;
    public float promptStrength;
    public int dilation;
    public float depthMapStrength;

    public List<FurnitureData> items;
}

public class PromptExporter : MonoBehaviour
{
    [Header("ComfyUI Prompts")]
    [Tooltip("Toggle this off to only export files locally without sending a generation request to the ComfyUI server.")]
    public bool enableComfyUIForwarding = true;

    [TextArea(3, 5)]
    public string overallSceneVibe = "sinister, dark, cinematic, moody, somber, sad, depressed, rainy, victorian era dining room";

    [Tooltip("Optional: Link a TMP Input Field here to let players edit the overall vibe in-game.")]
    public TMP_InputField overallVibeInputField;

    [Tooltip("Optional: Link a PromptPresetUIBuilder here to construct overall prompt from dropdown selections.")]
    public PromptPresetUIBuilder promptPresetUIBuilder;

    [Header("ComfyUI Generation Settings")]
    [Tooltip("Number of final image variations to generate per scene render.")]
    [Min(1)]
    public int batchSize = 1;

    [Tooltip("Toggle on to randomize the seed on every generation request.")]
    public bool randomSeed = false;

    [Tooltip("Optional custom seed. Leave empty to use the seed defined in the ComfyUI workflow JSON (overridden if Random Seed is checked).")]
    public string seed = "";

    public float samplerCfg = 1.5f;
    public float auraFlowShift = 2.0f;
    public float cfgNorm = 1.0f;
    public float promptStrength = 1.0f;
    public int dilation = 0;
    public float depthMapStrength = 0.4f;

    [Header("Depth Export Settings")]
    [Tooltip("Convert non-linear z-buffer values into linear eye depth before exporting.")]
    [SerializeField] private bool convertToLinearDepth = true;
    [Tooltip("Optional manual remap range in meters. Useful when your camera far clip is much larger than the scene region you care about.")]
    [SerializeField] private bool useManualDepthRange = false;
    [SerializeField] private Vector2 manualDepthRangeMeters = new Vector2(0.3f, 10f);
    [Tooltip("Invert final grayscale depth (near white vs near black).")]
    [SerializeField] private bool invertDepth = false;

    private static readonly string AIAssetsPath = "Assets/AI Assets";
    private static readonly float LogDepthScale = 25f;

    private void Start()
    {
        // Ensure the folder exists
        if (!Directory.Exists(AIAssetsPath))
        {
            Directory.CreateDirectory(AIAssetsPath);
            Debug.Log($"Created folder: {AIAssetsPath}");
        }
    }

    public void ExportSceneData(RenderTexture renderTexture, Camera renderCamera = null)
    {
        // Export PNG
        ExportRenderTextureAsPNG(renderTexture);

        // Export Depth if camera provided
        if (renderCamera != null && renderTexture != null)
        {
            ExportDepthTextureAsPNG(renderCamera, renderTexture.width, renderTexture.height);
        }
        else
        {
            Debug.LogWarning("PromptExporter: Render camera not provided, skipping depth export.");
        }

        // Export JSON
        ExportFurnitureDataAsJSON();
    }

    private void ExportRenderTextureAsPNG(RenderTexture renderTexture)
    {
        if (renderTexture == null)
        {
            Debug.LogWarning("PromptExporter: RenderTexture is null, cannot export PNG.");
            return;
        }

        // Must read into an ARGB32 texture to avoid color banding/conversion issues
        Texture2D screenshot = new Texture2D(renderTexture.width, renderTexture.height, TextureFormat.ARGB32, false, true);
        RenderTexture.active = renderTexture;
        screenshot.ReadPixels(new Rect(0, 0, renderTexture.width, renderTexture.height), 0, 0);
        screenshot.Apply();
        RenderTexture.active = null;

        // Encode to PNG
        byte[] pngData = screenshot.EncodeToPNG();
        Destroy(screenshot);

        // Save to file
        string filePath = Path.Combine(AIAssetsPath, "render_output.png");
        File.WriteAllBytes(filePath, pngData);
        Debug.Log($"[PromptExporter] Saved render texture to: {filePath}");
    }

    private void ExportDepthTextureAsPNG(Camera renderCamera, int width, int height)
    {
        if (renderCamera == null)
        {
            Debug.LogWarning("PromptExporter: Render camera is null, cannot export depth.");
            return;
        }

        Debug.Log($"[PromptExporter] Depth render from camera at position: {renderCamera.transform.position}");

        // Create a depth RenderTexture to capture camera's depth
        RenderTexture depthRT = new RenderTexture(width, height, 24, RenderTextureFormat.Depth);
        depthRT.filterMode = FilterMode.Point;

        // Save the current target and render depth
        RenderTexture oldTarget = renderCamera.targetTexture;
        renderCamera.targetTexture = depthRT;
        
        // Force camera to recalculate projection and view matrices from current transform
        renderCamera.ResetProjectionMatrix();
        
        renderCamera.Render();
        renderCamera.targetTexture = oldTarget;

        // Keep high precision through readback, then quantize only once when writing PNG.
        RenderTexture readableRT = new RenderTexture(width, height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        readableRT.filterMode = FilterMode.Point;

        // Blit from depth RT to readable RT (converts depth to RGBA format)
        Graphics.Blit(depthRT, readableRT);

        // Read depth sample values into a float texture first to avoid early 8-bit banding.
        Texture2D depthTexture = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
        RenderTexture.active = readableRT;
        depthTexture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        depthTexture.Apply();
        RenderTexture.active = null;

        // Expand depth values across all RGB channels (convert from single channel to grayscale)
        Color[] pixels = depthTexture.GetPixels();
        bool normalizeDepth = RenderCameraManager.ShouldNormalizeDepthMap();
        RenderCameraManager.DepthMappingMode depthMappingMode = RenderCameraManager.GetDepthMappingMode();

        if (pixels.Length > 0)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                float depthValue = pixels[i].r;

                if (convertToLinearDepth)
                {
                    float eyeDepth = RawDepthToEyeDepth(depthValue, renderCamera);
                    float depthNear = renderCamera.nearClipPlane;
                    float depthFar = renderCamera.farClipPlane;

                    if (useManualDepthRange)
                    {
                        depthNear = Mathf.Max(0.001f, manualDepthRangeMeters.x);
                        depthFar = Mathf.Max(depthNear + 0.001f, manualDepthRangeMeters.y);
                    }

                    depthValue = Mathf.Clamp01((eyeDepth - depthNear) / Mathf.Max(depthFar - depthNear, 0.00001f));
                }

                if (depthMappingMode == RenderCameraManager.DepthMappingMode.Logarithmic)
                {
                    depthValue = Mathf.Log10(1f + depthValue * LogDepthScale) / Mathf.Log10(1f + LogDepthScale);
                }

                if (invertDepth)
                {
                    depthValue = 1f - depthValue;
                }

                pixels[i] = new Color(depthValue, depthValue, depthValue, 1f);
            }

            if (normalizeDepth)
            {
                float minDepth = 1f;
                float maxDepth = 0f;

                for (int i = 0; i < pixels.Length; i++)
                {
                    float depthValue = pixels[i].r;
                    if (depthValue < minDepth) minDepth = depthValue;
                    if (depthValue > maxDepth) maxDepth = depthValue;
                }

                float depthRange = Mathf.Max(maxDepth - minDepth, 0.00001f);

                for (int i = 0; i < pixels.Length; i++)
                {
                    float depthValue = Mathf.Clamp01((pixels[i].r - minDepth) / depthRange);
                    pixels[i] = new Color(depthValue, depthValue, depthValue, 1f);
                }
            }
        }

        Texture2D outputDepthTexture = new Texture2D(width, height, TextureFormat.ARGB32, false, true);
        outputDepthTexture.SetPixels(pixels);
        outputDepthTexture.Apply();

        // Encode to PNG and save
        byte[] pngData = outputDepthTexture.EncodeToPNG();
        Destroy(depthTexture);
        Destroy(outputDepthTexture);
        Destroy(depthRT);
        Destroy(readableRT);

        string filePath = Path.Combine(AIAssetsPath, "depth_output.png");
        File.WriteAllBytes(filePath, pngData);
        Debug.Log($"[PromptExporter] Saved depth texture to: {filePath}");
    }

    private static float RawDepthToEyeDepth(float rawDepth, Camera camera)
    {
        float z = Mathf.Clamp01(rawDepth);

        // Unity commonly uses reversed Z on modern APIs where near=1 and far=0 in the depth buffer.
        if (SystemInfo.usesReversedZBuffer)
        {
            z = 1f - z;
        }

        float near = Mathf.Max(0.001f, camera.nearClipPlane);
        float far = Mathf.Max(near + 0.001f, camera.farClipPlane);
        float denominator = Mathf.Max(far - z * (far - near), 0.000001f);

        return (near * far) / denominator;
    }

    private void ExportFurnitureDataAsJSON()
    {
        TaggableObject[] allTaggable = FindObjectsByType<TaggableObject>(FindObjectsSortMode.None);

        // If a PromptPresetUIBuilder is available, get constructed prompt from dropdown selections
        if (promptPresetUIBuilder == null) promptPresetUIBuilder = FindFirstObjectByType<PromptPresetUIBuilder>();
        if (promptPresetUIBuilder != null)
        {
            string presetPrompt = promptPresetUIBuilder.GetConstructedPrompt();
            if (!string.IsNullOrEmpty(presetPrompt))
            {
                overallSceneVibe = presetPrompt;
            }

            if (promptPresetUIBuilder.HasDepthStrengthSetting())
            {
                depthMapStrength = promptPresetUIBuilder.GetSelectedDepthStrength();
            }
        }
        // Fallback: If a UI input field is linked, use its text for the overall vibe
        else if (overallVibeInputField != null && !string.IsNullOrEmpty(overallVibeInputField.text))
        {
            overallSceneVibe = overallVibeInputField.text;
        }

        string effectiveSeed = "";
        if (randomSeed)
        {
            // Pick a non-negative random seed up to 2^53 - 1 (safe for JSON float/int)
            long randSeed = (long)(Random.value * 1000000000000000L);
            if (randSeed == 0) randSeed = Random.Range(1, int.MaxValue);
            effectiveSeed = randSeed.ToString();
        }
        else if (!string.IsNullOrWhiteSpace(this.seed))
        {
            effectiveSeed = this.seed.Trim();
        }

        ScenePromptData promptData = new ScenePromptData
        {
            itemCount = allTaggable.Length,
            overallPrompt = overallSceneVibe,
            batchSize = Mathf.Max(1, this.batchSize),
            randomSeed = this.randomSeed,
            seed = effectiveSeed,
            samplerCfg = this.samplerCfg,
            auraFlowShift = this.auraFlowShift,
            cfgNorm = this.cfgNorm,
            promptStrength = this.promptStrength,
            dilation = this.dilation,
            depthMapStrength = this.depthMapStrength,
            items = new List<FurnitureData>()
        };

        foreach (var taggable in allTaggable)
        {
            string desc = string.IsNullOrEmpty(taggable.description) ? "" : taggable.description;
            string displayName = taggable.colorHex;

            // If colorHex is empty, check if it has a SecondaryColorData component to extract its static color
            if (string.IsNullOrEmpty(displayName))
            {
                SecondaryColorData scData = taggable.GetComponentInChildren<SecondaryColorData>();
                if (scData != null)
                {
                    // Convert its color to a proper hex code
                    displayName = "#" + ColorUtility.ToHtmlStringRGB(scData.uniqueSecondaryColor);
                }
                else
                {
                    // Safety fallback, but ComfyUI will throw an error if this is not a valid hex string
                    displayName = !string.IsNullOrEmpty(taggable.objectName) ? taggable.objectName : taggable.gameObject.name;
                    Debug.LogWarning($"[PromptExporter] Taggable object '{taggable.gameObject.name}' has no colorHex and no SecondaryColorData. ComfyUI requires a hex color.");
                }
            }
            // Ensure the extracted name is actually a hex color before appending (failsafe to prevent 500 errors)
            if (!displayName.StartsWith("#"))
            {
                Debug.LogWarning($"[PromptExporter] '{taggable.gameObject.name}' yielded an invalid mask color '{displayName}'. It will crash ComfyUI. Skipping this tag.");
                continue;
            }

            promptData.items.Add(new FurnitureData
            {
                name = displayName,
                description = desc
            });
        }

        // Serialize to JSON
        string jsonString = JsonUtility.ToJson(promptData, true);
        string filePath = Path.Combine(AIAssetsPath, "scene_prompt.json");
        File.WriteAllText(filePath, jsonString);
        Debug.Log($"[PromptExporter] Saved scene data to: {filePath}");

        // Trigger ComfyUI generation if bridge exists
        if (enableComfyUIForwarding && ComfyUIBridge.Instance != null)
        {
            ComfyUIBridge.Instance.SendToComfyUI(promptData, AIAssetsPath);
        }
        else if (!enableComfyUIForwarding)
        {
            Debug.Log("[PromptExporter] ComfyUI forwarding is disabled. Skipping generation request.");
        }
    }
}
