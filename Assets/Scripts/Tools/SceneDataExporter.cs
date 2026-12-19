using UnityEngine;
using System.Collections.Generic;
using System.IO;
using UnityEngine.SceneManagement;

#if UNITY_EDITOR
using UnityEditor;
#endif

[System.Serializable]
public class ObjectData
{
    public string name;
    public string parentName;
    public Vector3 position;
    public Vector3 rotation;
    public Vector3 scale;
}

[System.Serializable]
public class SceneData
{
    public List<ObjectData> objects = new List<ObjectData>();
}

public class SceneDataExporter : MonoBehaviour
{
    [Tooltip("The name of the generated file (without .json)")]
    public string fileName = "SceneExportData";

    public void GenerateJSON()
    {
        SceneData sceneData = new SceneData();
        
        // Get all root objects from the active scene
        Scene activeScene = SceneManager.GetActiveScene();
        GameObject[] rootObjects = activeScene.GetRootGameObjects();

        foreach (GameObject rootObj in rootObjects)
        {
            ProcessGameObject(rootObj, sceneData);
        }

        // Convert the structural data into a formatted JSON string
        string json = JsonUtility.ToJson(sceneData, true);
        
        // Create the file in the project's 'Assets' folder
        string filePath = Path.Combine(Application.dataPath, fileName + ".json");
        File.WriteAllText(filePath, json);
        
        Debug.Log($"[SceneDataExporter] Successfully exported scene data to: {filePath}");
    }

    private void ProcessGameObject(GameObject obj, SceneData sceneData)
    {
        // Exclude the GameObject that this script is explicitly attached to
        if (obj == this.gameObject) return; 

        ObjectData data = new ObjectData
        {
            name = obj.name,
            parentName = obj.transform.parent ? obj.transform.parent.name : "None (Root)",
            position = obj.transform.position,
            rotation = obj.transform.eulerAngles,
            scale = obj.transform.lossyScale // Capture the global scale
        };

        sceneData.objects.Add(data);

        // Recursively go through all children
        foreach (Transform child in obj.transform)
        {
            ProcessGameObject(child.gameObject, sceneData);
        }
    }
}

// Custom Inspector UI to add the "Generate" button right underneath the text box
#if UNITY_EDITOR
[CustomEditor(typeof(SceneDataExporter))]
public class SceneDataExporterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        // Draw the default inspector (this builds the Text Box for "fileName")
        DrawDefaultInspector();

        SceneDataExporter exporter = (SceneDataExporter)target;

        GUILayout.Space(15);
        
        // Render the generate button
        if (GUILayout.Button("Generate JSON File", GUILayout.Height(30)))
        {
            exporter.GenerateJSON();
            
            // Refresh the AssetDatabase so the exported file appears in the Unity editor right away
            AssetDatabase.Refresh();
        }
    }
}
#endif