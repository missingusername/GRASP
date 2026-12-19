using UnityEngine;

public class TaggableObject : MonoBehaviour
{
    [Header("Taggable Data")]
    public string objectName;
    public string colorHex;
    public string description;

    private GameObject currentDescriptionUI;

    public bool HasDescriptionTag => currentDescriptionUI != null;
    public Vector3 CurrentTagWorldPosition => currentDescriptionUI != null ? currentDescriptionUI.transform.position : transform.position;

    public void InitializeMetadata(string displayName, string hexCode)
    {
        objectName = displayName;
        colorHex = hexCode;
    }

    public void SetDescription(string text, GameObject prefab, Vector3 worldPosition)
    {
        description = text;

        // If a tag already exists, just update text (edit flow)
        if (currentDescriptionUI == null)
        {
            currentDescriptionUI = Instantiate(prefab, worldPosition, Quaternion.identity);
            currentDescriptionUI.transform.SetParent(transform);
        }

        DescriptionTag tag = currentDescriptionUI.GetComponent<DescriptionTag>();
        if (tag == null) tag = currentDescriptionUI.AddComponent<DescriptionTag>();

        tag.Setup(text, this);
    }

    public void ClearDescription()
    {
        description = "";
        if (currentDescriptionUI != null)
        {
            Destroy(currentDescriptionUI);
            currentDescriptionUI = null;
        }
    }
}