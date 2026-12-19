using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

public class SingleObjectAIGenerator : MonoBehaviour
{
    private static SingleObjectAIGenerator _instance;
    public static SingleObjectAIGenerator Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<SingleObjectAIGenerator>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("SingleObjectAIGenerator");
                    _instance = go.AddComponent<SingleObjectAIGenerator>();
                }
            }
            return _instance;
        }
    }

    [Header("Workflow Settings")]
    [Tooltip("The template JSON workflow located in Assets/AI assets/")]
    public string workflowJsonFilename = "blank_background_sdxlturbo.json";

    public delegate void OnBatchGeneratedDelegate(Texture2D[] textures, string[] filePaths);
    public static event OnBatchGeneratedDelegate OnBatchGenerated;
    public static event System.Action<string> OnStatusUpdate;

    private void Awake()
    {
        if (_instance == null)
            _instance = this;
        else if (_instance != this)
            Destroy(gameObject);
    }

    /// <summary>
    /// Triggers the 2D image batch generation for a single furniture object using ComfyUI.
    /// </summary>
    /// <param name="userPrompt">The description typed by the user in Unity UI.</param>
    public void GenerateObjectBatch(string userPrompt)
    {
        StartCoroutine(ProcessBatchWorkflow(userPrompt));
    }

    private IEnumerator ProcessBatchWorkflow(string userPrompt)
    {
        string serverUrl = ComfyUIBridge.Instance != null ? ComfyUIBridge.Instance.comfyUIServerURL : "http://127.0.0.1:8188";
        string templatePath = Path.Combine(Application.dataPath, "AI assets", workflowJsonFilename);

        if (!File.Exists(templatePath))
        {
            Debug.LogError($"[SingleObjectAIGenerator] Workflow JSON not found at: {templatePath}");
            OnStatusUpdate?.Invoke($"Error: Workflow file '{workflowJsonFilename}' missing in AI assets!");
            yield break;
        }

        OnStatusUpdate?.Invoke("Preparing workflow request...");
        string rawJson = File.ReadAllText(templatePath);

        // Escape quotes in user prompt
        string safePrompt = userPrompt != null ? userPrompt.Replace("\"", "\\\"").Replace("\n", " ") : "";

        // 1. Inject prompt into node 33 ("value": "...")
        rawJson = Regex.Replace(rawJson, @"(""33""\s*:\s*\{[\s\S]*?\""value""\s*:\s*"")[^""]*""", $"${{1}}{safePrompt}\"");

        // 2. Inject random noise seed into node 13 ("noise_seed": ...)
        int randomSeed = Random.Range(1, 1000000000);
        rawJson = Regex.Replace(rawJson, @"(""13""\s*:\s*\{[\s\S]*?\""noise_seed""\s*:\s*)[0-9]+", $"${{1}}{randomSeed}");

        string payload = "{ \"prompt\": " + rawJson + " }";

        OnStatusUpdate?.Invoke("Sending batch request to ComfyUI...");
        Debug.Log($"[SingleObjectAIGenerator] Sending payload to ComfyUI ({serverUrl})...");

        string promptId = "";
        using (UnityWebRequest req = new UnityWebRequest(serverUrl + "/prompt", "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(payload);
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");

            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError($"[SingleObjectAIGenerator] Error: {req.error}\n{req.downloadHandler.text}");
                OnStatusUpdate?.Invoke("Error: Could not reach ComfyUI server.");
                yield break;
            }

            string responseJson = req.downloadHandler.text;
            Match match = Regex.Match(responseJson, @"""prompt_id""\s*:\s*""([^""]+)""");
            if (match.Success)
            {
                promptId = match.Groups[1].Value;
                Debug.Log($"[SingleObjectAIGenerator] Received Prompt ID: {promptId}");
            }
            else
            {
                Debug.LogError("[SingleObjectAIGenerator] Could not parse prompt_id from response.");
                OnStatusUpdate?.Invoke("Error parsing ComfyUI response.");
                yield break;
            }
        }

        OnStatusUpdate?.Invoke("Generating 4 image variations in ComfyUI...");
        yield return StartCoroutine(PollAndFetchBatch(serverUrl, promptId));
    }

    private IEnumerator PollAndFetchBatch(string serverUrl, string promptId)
    {
        string historyUrl = serverUrl + "/history/" + promptId;
        bool completed = false;
        List<(string filename, string subfolder, string type)> imageInfos = new List<(string, string, string)>();

        float timeout = 180f;
        float elapsed = 0f;

        while (!completed && elapsed < timeout)
        {
            yield return new WaitForSeconds(1.0f);
            elapsed += 1.0f;

            OnStatusUpdate?.Invoke($"Generating 4 furniture variations in ComfyUI... ({elapsed:F0}s)");

            using (UnityWebRequest historyReq = UnityWebRequest.Get(historyUrl))
            {
                yield return historyReq.SendWebRequest();

                if (historyReq.result == UnityWebRequest.Result.Success)
                {
                    string json = historyReq.downloadHandler.text;

                    if (json.Contains(promptId) && json.Contains("\"outputs\""))
                    {
                        // Parse image entries from outputs section
                        MatchCollection matches = Regex.Matches(json, @"""filename""\s*:\s*""([^""]+)""\s*,\s*""subfolder""\s*:\s*""([^""]*)""\s*,\s*""type""\s*:\s*""([^""]+)""");
                        if (matches.Count > 0)
                        {
                            foreach (Match m in matches)
                            {
                                imageInfos.Add((m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value));
                            }
                            completed = true;
                            break;
                        }
                    }
                }
            }
        }

        if (!completed || imageInfos.Count == 0)
        {
            Debug.LogError("[SingleObjectAIGenerator] Timed out or no image outputs received.");
            OnStatusUpdate?.Invoke("Generation timed out or failed.");
            yield break;
        }

        OnStatusUpdate?.Invoke($"Downloading {imageInfos.Count} generated images...");
        List<Texture2D> textures = new List<Texture2D>();
        List<string> savedPaths = new List<string>();

        string saveDir = Path.Combine(Application.dataPath, "AI assets", "Generated Images", "FurnitureBatch");
        if (!Directory.Exists(saveDir)) Directory.CreateDirectory(saveDir);

        for (int i = 0; i < imageInfos.Count; i++)
        {
            var info = imageInfos[i];
            string viewUrl = serverUrl + $"/view?filename={UnityWebRequest.EscapeURL(info.filename)}&subfolder={UnityWebRequest.EscapeURL(info.subfolder)}&type={UnityWebRequest.EscapeURL(info.type)}";

            using (UnityWebRequest imgReq = UnityWebRequestTexture.GetTexture(viewUrl))
            {
                yield return imgReq.SendWebRequest();

                if (imgReq.result == UnityWebRequest.Result.Success)
                {
                    Texture2D tex = DownloadHandlerTexture.GetContent(imgReq);
                    textures.Add(tex);

                    byte[] pngBytes = tex.EncodeToPNG();
                    string fileName = $"Furniture_{System.DateTime.Now:yyyyMMdd_HHmmss}_{i + 1}.png";
                    string fullPath = Path.Combine(saveDir, fileName);
                    File.WriteAllBytes(fullPath, pngBytes);
                    savedPaths.Add(fullPath);
                }
            }
        }

        OnStatusUpdate?.Invoke("Images ready! Choose your favorite design.");
        OnBatchGenerated?.Invoke(textures.ToArray(), savedPaths.ToArray());
    }
}
