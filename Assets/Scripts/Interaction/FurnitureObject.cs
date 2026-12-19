using UnityEngine;

// Our new base class for Spawned Furniture
// Inherits from InteractableObject so it can still be picked up
public class FurnitureObject : InteractableObject
{
    [Header("Furniture Data")]
    public string furnitureName;
    public Color uniqueColor = Color.white;

    // Rendering
    private static readonly int ColorPropertyID = Shader.PropertyToID("_SecondaryColor_");
    private Renderer objRenderer;

    // Use Start so base.Awake() (InteractableObject) runs first
    protected virtual void Start()
    {
        if (objRenderer == null)
        {
            objRenderer = GetComponent<Renderer>();
            if (objRenderer == null) objRenderer = GetComponentInChildren<Renderer>();
        }
        ApplyColor();
    }

    public void Initialize(string name, Color color)
    {
        furnitureName = name;
        uniqueColor = color;

        TaggableObject taggable = GetComponent<TaggableObject>();
        if (taggable == null)
        {
            taggable = gameObject.AddComponent<TaggableObject>();
        }

        // We now use hex as the primary exported identifier
        string hexCode = $"#{ColorUtility.ToHtmlStringRGB(color)}";
        taggable.InitializeMetadata(name, hexCode);

        ApplyColor();
    }

    public void ApplyColor()
    {
        if (objRenderer == null)
        {
            objRenderer = GetComponent<Renderer>();
            if (objRenderer == null) objRenderer = GetComponentInChildren<Renderer>();
        }

        if (objRenderer == null) return;

        MaterialPropertyBlock block = new MaterialPropertyBlock();
        objRenderer.GetPropertyBlock(block);
        block.SetColor(ColorPropertyID, uniqueColor);
        objRenderer.SetPropertyBlock(block);
    }
}
