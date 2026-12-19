using UnityEngine;
using UnityEngine.Networking;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using System.Text.RegularExpressions;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class ThreeDModelAIGenerator : MonoBehaviour
{
    private static ThreeDModelAIGenerator _instance;
    public static ThreeDModelAIGenerator Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<ThreeDModelAIGenerator>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("ThreeDModelAIGenerator");
                    _instance = go.AddComponent<ThreeDModelAIGenerator>();
                }
            }
            return _instance;
        }
    }

    [Header("ComfyUI 3D Workflow Settings")]
    [Tooltip("The Hunyuan 3D v2.1 API JSON workflow file in Assets/AI assets/")]
    public string workflowJsonFilename = "image to 3D workflow.json";

    [Header("Blender Automation Settings")]
    [Tooltip("Executable name or full path to blender.exe (e.g. 'blender' or 'C:/Program Files/Blender Foundation/Blender 4.2/blender.exe')")]
    public string blenderExecutablePath = "blender";
    [Tooltip("Percentage of the lowest Z-axis bounding box to slice off (0.015 = 1.5%)")]
    [Range(0f, 0.05f)]
    public float cropPercent = 0.015f;
    public int octreeDepth = 8;
    public float scale = 0.3f;
    public int unsubdivideIterations = 2;

    public static event System.Action<string> OnStatusUpdate;

    private void Awake()
    {
        if (_instance == null)
            _instance = this;
        else if (_instance != this)
            Destroy(gameObject);
    }

    /// <summary>
    /// Starts the 3D model generation pipeline:
    /// 1. Uploads 2D image to ComfyUI
    /// 2. Executes Hunyuan 3D 2.1 workflow
    /// 3. Downloads GLB mesh output
    /// 4. Executes Blender processing script (cuts base, remeshes, decimates)
    /// 5. Adds FBX model to Unity Furniture Menu
    /// </summary>
    public void Generate3DModelFromImage(string imageFilePath, Texture2D thumbnailTexture, string promptTitle = "AI Furniture")
    {
        StartCoroutine(Process3DPipeline(imageFilePath, thumbnailTexture, promptTitle));
    }

    private IEnumerator Process3DPipeline(string imageFilePath, Texture2D thumbnailTexture, string promptTitle)
    {
        string serverUrl = ComfyUIBridge.Instance != null ? ComfyUIBridge.Instance.comfyUIServerURL : "http://127.0.0.1:8188";
        string templatePath = Path.Combine(Application.dataPath, "AI assets", workflowJsonFilename);

        if (!File.Exists(templatePath))
        {
            UnityEngine.Debug.LogError($"[ThreeDModelAIGenerator] Workflow JSON not found at: {templatePath}");
            OnStatusUpdate?.Invoke($"Error: 3D Workflow file '{workflowJsonFilename}' missing!");
            yield break;
        }

        if (!File.Exists(imageFilePath))
        {
            UnityEngine.Debug.LogError($"[ThreeDModelAIGenerator] Input image not found: {imageFilePath}");
            OnStatusUpdate?.Invoke("Error: Selected image file not found!");
            yield break;
        }

        // 1. Upload selected 2D image to ComfyUI
        OnStatusUpdate?.Invoke("Uploading selected image to ComfyUI...");
        string uploadedFilename = "";
        yield return UploadImageToComfyUI(serverUrl, imageFilePath, filename => uploadedFilename = filename);

        if (string.IsNullOrEmpty(uploadedFilename))
        {
            UnityEngine.Debug.LogError("[ThreeDModelAIGenerator] Failed to upload image to ComfyUI.");
            OnStatusUpdate?.Invoke("Error: Failed to upload image to ComfyUI.");
            yield break;
        }

        // 2. Read workflow JSON and inject parameters
        OnStatusUpdate?.Invoke("Preparing 3D generation prompt...");
        string rawJson = File.ReadAllText(templatePath);

        // Inject uploaded filename into Node 2 ("image": "...")
        rawJson = Regex.Replace(rawJson, @"(""2""\s*:\s*\{[\s\S]*?\""image""\s*:\s*"")[^""]*""", $"${{1}}{uploadedFilename}\"");

        // Inject random seed into Node 7 ("seed": ...)
        long randomSeed = Random.Range(100000000, 999999999);
        rawJson = Regex.Replace(rawJson, @"(""7""\s*:\s*\{[\s\S]*?\""seed""\s*:\s*)[0-9]+", $"${{1}}{randomSeed}");

        string payload = "{ \"prompt\": " + rawJson + " }";

        // 3. Send 3D Generation request to ComfyUI
        OnStatusUpdate?.Invoke("Generating 3D model in ComfyUI (Hunyuan 3D 2.1)...");
        UnityEngine.Debug.Log("[ThreeDModelAIGenerator] Sending 3D workflow to ComfyUI...");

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
                UnityEngine.Debug.LogError($"[ThreeDModelAIGenerator] ComfyUI Error: {req.error}\n{req.downloadHandler.text}");
                OnStatusUpdate?.Invoke("Error sending 3D generation request to ComfyUI.");
                yield break;
            }

            string responseJson = req.downloadHandler.text;
            Match match = Regex.Match(responseJson, @"""prompt_id""\s*:\s*""([^""]+)""");
            if (match.Success)
            {
                promptId = match.Groups[1].Value;
                UnityEngine.Debug.Log($"[ThreeDModelAIGenerator] Prompt ID: {promptId}");
            }
            else
            {
                UnityEngine.Debug.LogError("[ThreeDModelAIGenerator] Could not parse prompt_id.");
                OnStatusUpdate?.Invoke("Error parsing ComfyUI 3D response.");
                yield break;
            }
        }

        // 4. Poll history for 3D model output GLB
        yield return StartCoroutine(PollAndFetch3DModel(serverUrl, promptId, promptTitle, thumbnailTexture));
    }

    private IEnumerator PollAndFetch3DModel(string serverUrl, string promptId, string promptTitle, Texture2D thumbnailTexture)
    {
        string historyUrl = serverUrl + "/history/" + promptId;
        bool completed = false;
        string outputFilename = "";
        string outputSubfolder = "";
        string outputType = "output";

        float timeout = 300f; // 5 minutes timeout for 3D generation
        float elapsed = 0f;

        while (!completed && elapsed < timeout)
        {
            yield return new WaitForSeconds(2.0f);
            elapsed += 2.0f;

            OnStatusUpdate?.Invoke($"Generating 3D model in ComfyUI... ({elapsed:F0}s)");

            using (UnityWebRequest historyReq = UnityWebRequest.Get(historyUrl))
            {
                yield return historyReq.SendWebRequest();

                if (historyReq.result == UnityWebRequest.Result.Success)
                {
                    string json = historyReq.downloadHandler.text;

                    if (json.Contains(promptId) && json.Contains("\"outputs\""))
                    {
                        // Look for GLB / Mesh output filename and parse its matching subfolder and type
                        Match fileMatch = Regex.Match(json, @"""filename""\s*:\s*""([^""]+\.(glb|gltf|obj|fbx))""");
                        if (fileMatch.Success)
                        {
                            outputFilename = fileMatch.Groups[1].Value;

                            // Extract context block surrounding the filename match to get matching subfolder and type
                            int startIndex = Mathf.Max(0, fileMatch.Index - 100);
                            int length = Mathf.Min(json.Length - startIndex, 300);
                            string contextBlock = json.Substring(startIndex, length);

                            Match subMatch = Regex.Match(contextBlock, @"""subfolder""\s*:\s*""([^""]*)""");
                            Match typeMatch = Regex.Match(contextBlock, @"""type""\s*:\s*""(output|temp|input)""");

                            outputSubfolder = subMatch.Success ? subMatch.Groups[1].Value : "";
                            outputType = typeMatch.Success ? typeMatch.Groups[1].Value : "output";

                            completed = true;
                            UnityEngine.Debug.Log($"[ThreeDModelAIGenerator] 3D Generation Complete! Output file: '{outputFilename}', subfolder: '{outputSubfolder}', type: '{outputType}'");
                            break;
                        }
                    }
                }
            }
        }

        if (!completed)
        {
            UnityEngine.Debug.LogError($"[ThreeDModelAIGenerator] Timed out waiting for 3D model generation (prompt {promptId}).");
            OnStatusUpdate?.Invoke("3D generation timed out.");
            yield break;
        }

        OnStatusUpdate?.Invoke("Downloading generated 3D mesh...");
        string viewUrl = serverUrl + $"/view?filename={UnityWebRequest.EscapeURL(outputFilename)}&subfolder={UnityWebRequest.EscapeURL(outputSubfolder)}&type={UnityWebRequest.EscapeURL(outputType)}";

        string tempMeshDir = Path.Combine(Application.dataPath, "FBX", "Temp");
        if (!Directory.Exists(tempMeshDir)) Directory.CreateDirectory(tempMeshDir);

        string rawMeshPath = Path.Combine(tempMeshDir, outputFilename);

        using (UnityWebRequest meshReq = UnityWebRequest.Get(viewUrl))
        {
            yield return meshReq.SendWebRequest();

            if (meshReq.result != UnityWebRequest.Result.Success)
            {
                UnityEngine.Debug.LogError($"[ThreeDModelAIGenerator] Download Error: {meshReq.error}");
                OnStatusUpdate?.Invoke("Failed to download 3D mesh file.");
                yield break;
            }

            File.WriteAllBytes(rawMeshPath, meshReq.downloadHandler.data);
            UnityEngine.Debug.Log($"[ThreeDModelAIGenerator] Raw 3D mesh downloaded to: {rawMeshPath}");
        }

        // 5. Convert model format to FBX via script into FBX/AI Generated subfolder
        OnStatusUpdate?.Invoke("Converting 3D model format to FBX...");

        string timestamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string fbxDir = Path.Combine(Application.dataPath, "FBX", "AI Generated");
        if (!Directory.Exists(fbxDir)) Directory.CreateDirectory(fbxDir);

        string cleanFbxFilename = $"AIFurniture_{timestamp}.fbx";
        string cleanFbxPath = Path.Combine(fbxDir, cleanFbxFilename);

        yield return StartCoroutine(RunBlenderMeshProcessing(rawMeshPath, cleanFbxPath));

        // 6. Import & Create Prefab with Convex MeshCollider and 180 degree smooth normals
        OnStatusUpdate?.Invoke("Importing clean 3D model & generating prefab...");

        GameObject finalPrefab = null;

#if UNITY_EDITOR
        string relativeFbxPath = "Assets/FBX/AI Generated/" + cleanFbxFilename;
        AssetDatabase.ImportAsset(relativeFbxPath, ImportAssetOptions.ForceUpdate);

        ModelImporter modelImporter = AssetImporter.GetAtPath(relativeFbxPath) as ModelImporter;
        if (modelImporter != null)
        {
            modelImporter.importNormals = ModelImporterNormals.Calculate;
            modelImporter.normalCalculationMode = ModelImporterNormalCalculationMode.AreaWeighted;
            modelImporter.normalSmoothingAngle = 180f;
            modelImporter.SaveAndReimport();
        }

        GameObject loadedModelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(relativeFbxPath);

        if (loadedModelAsset != null)
        {
            // Instantiate temporary instance to attach MeshCollider & components
            GameObject tempInstance = Instantiate(loadedModelAsset);
            tempInstance.name = string.IsNullOrEmpty(promptTitle) ? $"AIFurniture_{timestamp}" : promptTitle;

            // Ensure MeshCollider with convex = true is attached to all mesh filters
            MeshFilter[] meshFilters = tempInstance.GetComponentsInChildren<MeshFilter>();
            if (meshFilters.Length > 0)
            {
                foreach (MeshFilter mf in meshFilters)
                {
                    if (mf.sharedMesh != null)
                    {
                        MeshCollider mc = mf.gameObject.GetComponent<MeshCollider>();
                        if (mc == null) mc = mf.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = true;
                    }
                }
            }
            else
            {
                MeshCollider mc = tempInstance.GetComponent<MeshCollider>();
                if (mc == null) mc = tempInstance.AddComponent<MeshCollider>();
                mc.convex = true;
            }

            // Create target Furniture/AI Generated folder if missing
            string targetFolder = Path.Combine(Application.dataPath, "Furniture", "AI Generated");
            if (!Directory.Exists(targetFolder)) Directory.CreateDirectory(targetFolder);

            string relativePrefabPath = $"Assets/Furniture/AI Generated/AIFurniture_{timestamp}.prefab";
            finalPrefab = PrefabUtility.SaveAsPrefabAsset(tempInstance, relativePrefabPath);
            Destroy(tempInstance);
            UnityEngine.Debug.Log($"[ThreeDModelAIGenerator] Saved prefab with Convex MeshCollider to: {relativePrefabPath}");
        }
#endif

        if (finalPrefab == null)
        {
            UnityEngine.Debug.LogWarning("[ThreeDModelAIGenerator] Falling back to dynamic GameObject runtime container.");
            finalPrefab = new GameObject($"AI_Furniture_{timestamp}");
            MeshCollider mc = finalPrefab.AddComponent<MeshCollider>();
            mc.convex = true;
        }

        // Create Sprite Icon from thumbnail
        Sprite iconSprite = null;
        if (thumbnailTexture != null)
        {
#if UNITY_EDITOR
            try
            {
                string targetFolder = Path.Combine(Application.dataPath, "Furniture", "AI Generated");
                if (!Directory.Exists(targetFolder)) Directory.CreateDirectory(targetFolder);

                string relativeIconPath = $"Assets/Furniture/AI Generated/AIFurniture_{timestamp}_icon.png";
                string fullIconPath = Path.Combine(targetFolder, $"AIFurniture_{timestamp}_icon.png");

                byte[] pngBytes = thumbnailTexture.EncodeToPNG();
                if (pngBytes != null)
                {
                    File.WriteAllBytes(fullIconPath, pngBytes);
                    UnityEditor.AssetDatabase.ImportAsset(relativeIconPath, UnityEditor.ImportAssetOptions.ForceUpdate);

                    UnityEditor.TextureImporter importer = UnityEditor.AssetImporter.GetAtPath(relativeIconPath) as UnityEditor.TextureImporter;
                    if (importer != null)
                    {
                        importer.textureType = UnityEditor.TextureImporterType.Sprite;
                        importer.spriteImportMode = UnityEditor.SpriteImportMode.Single;
                        importer.SaveAndReimport();
                    }

                    iconSprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>(relativeIconPath);
                }
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogWarning($"[ThreeDModelAIGenerator] Could not save persistent icon PNG: {ex.Message}");
            }
#endif
            if (iconSprite == null)
            {
                iconSprite = Sprite.Create(
                    thumbnailTexture,
                    new Rect(0, 0, thumbnailTexture.width, thumbnailTexture.height),
                    new Vector2(0.5f, 0.5f)
                );
            }
        }

        // Add to ObjectSpawner dynamic items list
        ObjectSpawner spawner = FindFirstObjectByType<ObjectSpawner>();
        if (spawner != null)
        {
            spawner.AddDynamicItem(string.IsNullOrEmpty(promptTitle) ? "AI Furniture" : promptTitle, finalPrefab, iconSprite);
            OnStatusUpdate?.Invoke("3D Model Ready! Open Furniture Menu (Tab) to spawn it.");
        }
        else
        {
            OnStatusUpdate?.Invoke("3D Model created! (ObjectSpawner not found in scene)");
        }
    }

    public string GetBlenderExecutablePath()
    {
        if (!string.IsNullOrEmpty(blenderExecutablePath) && File.Exists(blenderExecutablePath))
        {
            return blenderExecutablePath;
        }

        string[] searchPaths = new string[]
        {
            @"C:\Program Files\Blender Foundation\Blender 5.0\blender.exe",
            @"C:\Program Files\Blender Foundation\Blender 4.3\blender.exe",
            @"C:\Program Files\Blender Foundation\Blender 4.2\blender.exe",
            @"C:\Program Files\Blender Foundation\Blender 4.1\blender.exe",
            @"C:\Program Files\Blender Foundation\Blender 4.0\blender.exe",
            @"C:\Program Files\Blender Foundation\Blender 3.6\blender.exe"
        };

        foreach (string path in searchPaths)
        {
            if (File.Exists(path))
            {
                blenderExecutablePath = path;
                return path;
            }
        }

        string baseDir = @"C:\Program Files\Blender Foundation";
        if (Directory.Exists(baseDir))
        {
            try
            {
                string[] files = Directory.GetFiles(baseDir, "blender.exe", SearchOption.AllDirectories);
                if (files.Length > 0)
                {
                    blenderExecutablePath = files[0];
                    return files[0];
                }
            }
            catch {}
        }

        return string.IsNullOrEmpty(blenderExecutablePath) ? "blender" : blenderExecutablePath;
    }

    private IEnumerator RunBlenderMeshProcessing(string inputMeshPath, string outputFbxPath)
    {
        string scriptPath = Path.Combine(Application.dataPath, "Scripts", "process_mesh.py");

        if (!File.Exists(scriptPath))
        {
            UnityEngine.Debug.LogError($"[ThreeDModelAIGenerator] process_mesh.py script missing at: {scriptPath}");
            yield break;
        }

        string execPath = GetBlenderExecutablePath();
        string args = $"--background --python \"{scriptPath}\" -- \"{inputMeshPath}\" \"{outputFbxPath}\" {cropPercent.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

        UnityEngine.Debug.Log($"[ThreeDModelAIGenerator] Executing Blender CLI:\n{execPath} {args}");

        bool isDone = false;
        string processOutput = "";
        string processError = "";

        System.Threading.ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo
                {
                    FileName = execPath,
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                using (Process process = Process.Start(startInfo))
                {
                    processOutput = process.StandardOutput.ReadToEnd();
                    processError = process.StandardError.ReadToEnd();
                    process.WaitForExit();
                }
            }
            catch (System.Exception ex)
            {
                processError = ex.Message;
            }
            finally
            {
                isDone = true;
            }
        });

        while (!isDone)
        {
            yield return null;
        }

        if (!string.IsNullOrEmpty(processError) && !File.Exists(outputFbxPath))
        {
            UnityEngine.Debug.LogWarning($"[ThreeDModelAIGenerator] Blender execution warning/error: {processError}");
        }

        if (File.Exists(outputFbxPath))
        {
            UnityEngine.Debug.Log($"[ThreeDModelAIGenerator] Blender mesh processing succeeded! Saved FBX: {outputFbxPath}");
        }
        else
        {
            UnityEngine.Debug.LogError($"[ThreeDModelAIGenerator] Blender failed to produce output FBX file. Output: {processOutput}\nError: {processError}");
            // Fallback: copy raw mesh if FBX generation failed
            if (File.Exists(inputMeshPath))
            {
                File.Copy(inputMeshPath, outputFbxPath, true);
                UnityEngine.Debug.LogWarning("[ThreeDModelAIGenerator] Used unprocessed raw mesh as fallback.");
            }
        }
    }

    private IEnumerator UploadImageToComfyUI(string serverUrl, string imagePath, System.Action<string> onUploaded)
    {
        byte[] fileData = File.ReadAllBytes(imagePath);
        List<IMultipartFormSection> formData = new List<IMultipartFormSection>();
        
        string fileName = Path.GetFileName(imagePath);
        string uniqueName = System.Guid.NewGuid().ToString() + "_" + fileName;
        
        formData.Add(new MultipartFormFileSection("image", fileData, uniqueName, "image/png"));

        using (UnityWebRequest www = UnityWebRequest.Post(serverUrl + "/upload/image", formData))
        {
            yield return www.SendWebRequest();

            if (www.result != UnityWebRequest.Result.Success)
            {
                UnityEngine.Debug.LogError($"[ThreeDModelAIGenerator] Upload Failed: {www.error}");
                onUploaded(null);
            }
            else
            {
                string jsonResponse = www.downloadHandler.text;
                Match match = Regex.Match(jsonResponse, @"""name""\s*:\s*""([^""]+)""");
                if (match.Success)
                {
                    string uploadedName = match.Groups[1].Value;
                    UnityEngine.Debug.Log($"[ThreeDModelAIGenerator] Uploaded image as: {uploadedName}");
                    onUploaded(uploadedName);
                }
                else
                {
                    onUploaded(null);
                }
            }
        }
    }
}
