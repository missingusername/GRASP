using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;

[System.Serializable]
public class ComfyUIBridge : MonoBehaviour
{
    [Header("ComfyUI Server Settings")]
    public string comfyUIServerURL = "http://127.0.0.1:8188";
    public string templateJsonFilename = "color prompting test 7.json";

    public static event System.Action<string> OnStatusUpdated;
    public static event System.Action<Texture2D> OnImageGenerated;
    
    private static ComfyUIBridge _instance;
    public static ComfyUIBridge Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<ComfyUIBridge>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("ComfyUIBridge");
                    _instance = go.AddComponent<ComfyUIBridge>();
                }
            }
            return _instance;
        }
    }

    private string sessionFolderName;

    private void Awake()
    {
        if (_instance == null)
            _instance = this;
        else if (_instance != this)
            Destroy(gameObject);

        // Initialize session folder name with timestamp
        string timestamp = System.DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        sessionFolderName = $"Session_{timestamp}";
    }

    public void SendToComfyUI(ScenePromptData promptData, string aiAssetsPath)
    {
        StartCoroutine(ProcessAndSendWorkflow(promptData, aiAssetsPath));
    }

    private IEnumerator ProcessAndSendWorkflow(ScenePromptData promptData, string aiAssetsPath)
    {
        string templatePath = Path.Combine(Application.dataPath, "Scripts", templateJsonFilename);
        if (!File.Exists(templatePath))
        {
            Debug.LogError($"[ComfyUIBridge] Cannot find template JSON at: {templatePath}");
            yield break;
        }

        // Upload Render Image
        OnStatusUpdated?.Invoke("Uploading render & depth maps to ComfyUI...");
        string renderImagePath = Path.Combine(aiAssetsPath, "render_output.png");
        string depthImagePath = Path.Combine(aiAssetsPath, "depth_output.png");

        string uploadedRenderFilename = "";
        string uploadedDepthFilename = "";

        yield return UploadImageToComfyUI(renderImagePath, filename => uploadedRenderFilename = filename);
        yield return UploadImageToComfyUI(depthImagePath, filename => uploadedDepthFilename = filename);

        if (string.IsNullOrEmpty(uploadedRenderFilename) || string.IsNullOrEmpty(uploadedDepthFilename))
        {
            Debug.LogError("[ComfyUIBridge] Failed to upload images to ComfyUI. Aborting generation.");
            yield break;
        }

        string rawJson = File.ReadAllText(templatePath);

        // Very basic string parsing/replacing to avoid needing Newtonsoft.Json library. 
        // We will generate the JSON for the new RegionalConditioningColorMask nodes manually,
        // and adjust the ImpactCombineConditionings node.

        // First, let's remove the existing RegionalConditioningColorMask nodes (63, 66, 67, 95, 96, 97)
        int[] originalMaskNodes = { 63, 66, 67, 95, 96, 97 };
        
        // This is a naive but effective way without JObject: we know what these nodes look like in the template
        // We'll find them using regex or just clear the "101" Combine node's inputs and inject new nodes at the end.
        // A better way is using a simplistic JSON string builder.

        // Let's strip the last closing brace.
        int lastBraceIndex = rawJson.LastIndexOf('}');
        string baseJson = rawJson.Substring(0, lastBraceIndex);

        // Replace the default image values in LoadImage nodes using explicit match
        baseJson = Regex.Replace(baseJson, @"""render_output \(\d+\)\.png""", $@"""{uploadedRenderFilename}""");
        baseJson = Regex.Replace(baseJson, @"""depth_output \(\d+\)\.png""", $@"""{uploadedDepthFilename}""");

        // Update Configuration settings dynamically
        baseJson = Regex.Replace(baseJson, @"(""35""\s*:\s*\{[\s\S]*?\""shift""\s*:\s*)[0-9.]+", $"${{1}}{promptData.auraFlowShift.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        baseJson = Regex.Replace(baseJson, @"(""44""\s*:\s*\{[\s\S]*?\""value""\s*:\s*)[0-9.]+", $"${{1}}{promptData.depthMapStrength.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        baseJson = Regex.Replace(baseJson, @"(""69""\s*:\s*\{[\s\S]*?\""value""\s*:\s*)[0-9.]+", $"${{1}}{promptData.promptStrength.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        baseJson = Regex.Replace(baseJson, @"(""78""\s*:\s*\{[\s\S]*?\""cfg""\s*:\s*)[0-9.]+", $"${{1}}{promptData.samplerCfg.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        baseJson = Regex.Replace(baseJson, @"(""89""\s*:\s*\{[\s\S]*?\""value""\s*:\s*)[0-9]+", $"${{1}}{promptData.dilation}");
        baseJson = Regex.Replace(baseJson, @"(""102""\s*:\s*\{[\s\S]*?\""strength""\s*:\s*)[0-9.]+", $"${{1}}{promptData.cfgNorm.ToString(System.Globalization.CultureInfo.InvariantCulture)}");

        if (promptData.batchSize > 0)
        {
            baseJson = Regex.Replace(baseJson, @"(""39""\s*:\s*\{[\s\S]*?\""batch_size""\s*:\s*)[0-9]+", $"${{1}}{promptData.batchSize}");
        }

        if (!string.IsNullOrEmpty(promptData.seed))
        {
            baseJson = Regex.Replace(baseJson, @"(""78""\s*:\s*\{[\s\S]*?\""seed""\s*:\s*)[0-9]+", $"${{1}}{promptData.seed}");
        }

        // Create the new prompt nodes
        List<string> generatedNodeIds = new List<string>();
        int startingNodeId = 200; // Start at a high number to avoid overlap

        string additions = "";

        foreach (var item in promptData.items)
        {
            int nodeId = startingNodeId++;
            generatedNodeIds.Add(nodeId.ToString());

            string promptStr = item.description != null ? item.description.Replace("\"", "\\\"") : "";
            string colorHex = item.name != null ? item.name : "#ffffff";
            
            // Format for RegionalConditioningColorMask //Inspire
            string nodeStr = $@",
  ""{nodeId}"": {{
    ""inputs"": {{
      ""mask_color"": ""{colorHex}"",
      ""strength"": [
        ""69"",
        0
      ],
      ""set_cond_area"": ""default"",
      ""prompt"": ""{promptStr}"",
      ""dilation"": [
        ""89"",
        0
      ],
      ""clip"": [
        ""31"",
        0
      ],
      ""color_mask"": [
        ""1"",
        0
      ]
    }},
    ""class_type"": ""RegionalConditioningColorMask //Inspire""
  }}";
            additions += nodeStr;
        }

        // Remove the old combine node 101 fully
        baseJson = Regex.Replace(baseJson, @"""101""\s*:\s*\{[^}]+\}\s*\},", "");
        
        // Remove the original mask nodes (63, 66, 67, 95, 96, 97)
        foreach (int oldNode in originalMaskNodes)
        {
            baseJson = Regex.Replace(baseJson, $@"""{oldNode}""\s*:\s*\{{.*?class_type""\s*:\s*""RegionalConditioningColorMask //Inspire"".*?_meta""\s*:\s*\{{.*?\}}.*?\}}[,\n\s]*", "", RegexOptions.Singleline);
        }

        // Remove the original blanket prompt node 91
        baseJson = Regex.Replace(baseJson, $@"""91""\s*:\s*\{{.*?class_type""\s*:\s*""CLIPTextEncode"".*?_meta""\s*:\s*\{{.*?\}}.*?\}}[,\n\s]*", "", RegexOptions.Singleline);

        // We also need a new CombineConditionings node since modifying the existing one via regex is messy.
        // Let's just create a new one (e.g. node 300) and redirect Node 37 (ZeroOut) and Node 42 (ToBasicPipe) to use it.
        string combineInputs = "";
        for (int i = 0; i < generatedNodeIds.Count; i++)
        {
            if (i > 0) combineInputs += ",\n      ";
            combineInputs += $@"""conditioning{i + 1}"": [""{generatedNodeIds[i]}"", 0]";
        }
        
        // If we have 0 items, we still need at least 1 input, we could feed it the basic text encode.
        if (generatedNodeIds.Count == 0)
        {
            combineInputs = $@"""conditioning1"": [""91"", 0]";
        }
        else
        {
            combineInputs += $@",
      ""conditioning{generatedNodeIds.Count + 1}"": [""91"", 0]"; // add the base prompt too
        }

        int combineNodeId = 300;
        string combineNodeStr = $@",
  ""{combineNodeId}"": {{
    ""inputs"": {{
      {combineInputs}
    }},
    ""class_type"": ""ImpactCombineConditionings""
  }}";
  
        string safeOverallPrompt = promptData.overallPrompt != null ? promptData.overallPrompt.Replace("\"", "\\\"") : "";
        string node91Str = $@",
  ""91"": {{
    ""inputs"": {{
      ""text"": ""{safeOverallPrompt}"",
      ""clip"": [
        ""31"",
        0
      ]
    }},
    ""class_type"": ""CLIPTextEncode""
  }}";

        // Also remove node 101 manually if regex above missed it due to formatting
        baseJson = Regex.Replace(baseJson, $@"""101""\s*:\s*\{{.*?class_type""\s*:\s*""ImpactCombineConditionings"".*?_meta""\s*:\s*\{{.*?\}}.*?\}}[,\n\s]*", "", RegexOptions.Singleline);

        additions += combineNodeStr + node91Str;

        // Remove trailing commas if any exist before the appended string
        baseJson = Regex.Replace(baseJson, @",\s*$", "");

        baseJson += additions + "\n}";

        // Now replace the reference to the old combine node "101" with our new one "300".
        // In the template, Condition 37 and 42 look for 101.
        // Let's replace "101" with "300" for the conditioning inputs.
        
        // Find: "101",
        //        0
        // Replace with: "300",
        //        0
        baseJson = Regex.Replace(baseJson, @"""101""\s*,\s*0", @"""300"", 0");

        // The JSON is now ready. Wrap it in the payload structure the API expects: {"prompt": <json>}
        string payload = "{ \"prompt\": " + baseJson + " }";

        OnStatusUpdated?.Invoke("Sending scene workflow prompt to ComfyUI...");
        Debug.Log($"[ComfyUIBridge] Payload compiled, sending to ComfyUI... {payload}");

        // Send POST request
        using (UnityWebRequest req = new UnityWebRequest(comfyUIServerURL + "/prompt", "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(payload);
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");

            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[ComfyUIBridge] Error sending to ComfyUI: {req.error}\n{req.downloadHandler.text}");
                OnStatusUpdated?.Invoke("Error sending request to ComfyUI.");
            }
            else
            {
                string responseJson = req.downloadHandler.text;
                Debug.Log($"[ComfyUIBridge] Successfully sent to ComfyUI! Response: {responseJson}");

                Match promptMatch = Regex.Match(responseJson, @"""prompt_id""\s*:\s*""([^""]+)""");
                if (promptMatch.Success)
                {
                    string promptId = promptMatch.Groups[1].Value;
                    Debug.Log($"[ComfyUIBridge] Received Prompt ID: {promptId}");
                    OnStatusUpdated?.Invoke("Generating AI image in ComfyUI...");
                    yield return StartCoroutine(PollAndFetchResult(promptId, aiAssetsPath));
                }
                else
                {
                    Debug.LogWarning("[ComfyUIBridge] Could not parse prompt_id from ComfyUI response.");
                    OnStatusUpdated?.Invoke("Sent to ComfyUI (No Prompt ID returned)");
                }
            }
        }
    }

    private struct OutputImageInfo
    {
        public string filename;
        public string subfolder;
        public string type;
    }

    private IEnumerator PollAndFetchResult(string promptId, string aiAssetsPath)
    {
        string historyUrl = comfyUIServerURL + "/history/" + promptId;
        bool completed = false;
        List<OutputImageInfo> outputImages = new List<OutputImageInfo>();

        float timeout = 180f; // 3 minutes timeout
        float elapsed = 0f;

        while (!completed && elapsed < timeout)
        {
            yield return new WaitForSeconds(1.0f);
            elapsed += 1.0f;

            OnStatusUpdated?.Invoke($"Rendering final scene image in ComfyUI... ({elapsed:F0}s)");

            using (UnityWebRequest historyReq = UnityWebRequest.Get(historyUrl))
            {
                yield return historyReq.SendWebRequest();

                if (historyReq.result == UnityWebRequest.Result.Success)
                {
                    string json = historyReq.downloadHandler.text;

                    // Ensure outputs section is present in history JSON for this prompt
                    int outputsIndex = json.IndexOf("\"outputs\"");
                    if (outputsIndex != -1 && json.Contains(promptId))
                    {
                        string outputsJson = json.Substring(outputsIndex);

                        // Match all image objects within the outputs section
                        MatchCollection imageMatches = Regex.Matches(outputsJson, @"\{[^{}]*""filename""\s*:\s*""([^""]+)""[^{}]*\}");
                        foreach (Match imgMatch in imageMatches)
                        {
                            string imgBlock = imgMatch.Value;
                            Match fileM = Regex.Match(imgBlock, @"""filename""\s*:\s*""([^""]+)""");
                            Match subM = Regex.Match(imgBlock, @"""subfolder""\s*:\s*""([^""]*)""");
                            Match typeM = Regex.Match(imgBlock, @"""type""\s*:\s*""(output|temp|input)""");

                            if (fileM.Success)
                            {
                                outputImages.Add(new OutputImageInfo
                                {
                                    filename = fileM.Groups[1].Value,
                                    subfolder = subM.Success ? subM.Groups[1].Value : "",
                                    type = typeM.Success ? typeM.Groups[1].Value : "output"
                                });
                            }
                        }

                        if (outputImages.Count > 0)
                        {
                            completed = true;
                            Debug.Log($"[ComfyUIBridge] Generation complete! Found {outputImages.Count} output image(s).");
                            break;
                        }
                    }
                }
            }
        }

        if (!completed)
        {
            Debug.LogError($"[ComfyUIBridge] Timed out waiting for ComfyUI generation (prompt {promptId}).");
            OnStatusUpdated?.Invoke("ComfyUI generation timed out.");
            yield break;
        }

        Texture2D primaryTexture = null;
        string timestamp = System.DateTime.Now.ToString("HH-mm-ss_dd-MM-yyyy");

        for (int i = 0; i < outputImages.Count; i++)
        {
            var imgInfo = outputImages[i];
            string progressMsg = outputImages.Count > 1 
                ? $"Downloading generated AI image ({i + 1}/{outputImages.Count})..." 
                : "Downloading generated AI image...";
            OnStatusUpdated?.Invoke(progressMsg);

            string viewUrl = comfyUIServerURL + $"/view?filename={UnityWebRequest.EscapeURL(imgInfo.filename)}&subfolder={UnityWebRequest.EscapeURL(imgInfo.subfolder)}&type={UnityWebRequest.EscapeURL(imgInfo.type)}";
            Debug.Log($"[ComfyUIBridge] Fetching generated image {i + 1}/{outputImages.Count} from: {viewUrl}");

            using (UnityWebRequest imageReq = UnityWebRequestTexture.GetTexture(viewUrl))
            {
                yield return imageReq.SendWebRequest();

                if (imageReq.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError($"[ComfyUIBridge] Error downloading image from {viewUrl}: {imageReq.error} (HTTP {imageReq.responseCode})\n{imageReq.downloadHandler?.text}");
                    OnStatusUpdated?.Invoke($"Failed to download generated image (HTTP {imageReq.responseCode}).");
                }
                else
                {
                    Texture2D downloadedTexture = DownloadHandlerTexture.GetContent(imageReq);
                    Debug.Log($"[ComfyUIBridge] Successfully downloaded AI image {i + 1} ({downloadedTexture.width}x{downloadedTexture.height})");

                    if (primaryTexture == null)
                    {
                        primaryTexture = downloadedTexture;
                    }

                    if (!string.IsNullOrEmpty(aiAssetsPath))
                    {
                        try
                        {
                            byte[] pngBytes = downloadedTexture.EncodeToPNG();
                            
                            // Target directory: Assets/AI Assets/Generated Images/Session_YYYY-MM-DD_HH-mm-ss/
                            string targetDir = Path.Combine(aiAssetsPath, "Generated Images", sessionFolderName);
                            if (!Directory.Exists(targetDir))
                            {
                                Directory.CreateDirectory(targetDir);
                            }

                            // Image filename: HH-mm-ss_dd-MM-yyyy[_index].png
                            string fileName = outputImages.Count > 1 ? $"{timestamp}_{i + 1}.png" : $"{timestamp}.png";
                            string savePath = Path.Combine(targetDir, fileName);

                            File.WriteAllBytes(savePath, pngBytes);
                            Debug.Log($"[ComfyUIBridge] Saved AI image to session folder: {savePath}");
                        }
                        catch (System.Exception ex)
                        {
                            Debug.LogWarning($"[ComfyUIBridge] Could not save AI image to disk: {ex.Message}");
                        }
                    }
                }
            }
        }

        if (primaryTexture != null)
        {
            OnStatusUpdated?.Invoke("AI Image generated! Press 'V' to toggle view.");
            OnImageGenerated?.Invoke(primaryTexture);
        }
    }

    private IEnumerator UploadImageToComfyUI(string imagePath, System.Action<string> onUploaded)
    {
        if (!File.Exists(imagePath))
        {
            Debug.LogError($"[ComfyUIBridge] Cannot upload. Image not found: {imagePath}");
            onUploaded(null);
            yield break;
        }

        byte[] fileData = File.ReadAllBytes(imagePath);
        List<IMultipartFormSection> formData = new List<IMultipartFormSection>();
        
        string fileName = Path.GetFileName(imagePath);
        // Change name to avoid conflicts if needed, but Comfy handles naming overlaps usually.
        string uniqueName = System.Guid.NewGuid().ToString() + "_" + fileName;
        
        formData.Add(new MultipartFormFileSection("image", fileData, uniqueName, "image/png"));

        using (UnityWebRequest www = UnityWebRequest.Post(comfyUIServerURL + "/upload/image", formData))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[ComfyUIBridge] Failed to upload {fileName}: {www.error}");
                onUploaded(null);
            }
            else
            {
                // the response is typically {"name": "filename.png", "subfolder": "", "type": "input"}
                string jsonResponse = www.downloadHandler.text;
                Match match = Regex.Match(jsonResponse, @"""name""\s*:\s*""([^""]+)""");
                if (match.Success)
                {
                    string uploadedName = match.Groups[1].Value;
                    Debug.Log($"[ComfyUIBridge] Uploaded {fileName} as {uploadedName}");
                    onUploaded(uploadedName);
                }
                else
                {
                    Debug.LogError($"[ComfyUIBridge] Failed to parse upload response: {jsonResponse}");
                    onUploaded(null);
                }
            }
        }
    }
}
