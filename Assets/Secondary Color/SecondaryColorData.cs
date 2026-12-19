using UnityEngine;

[RequireComponent(typeof(Renderer))]
public class SecondaryColorData : MonoBehaviour
{
    [Tooltip("The unique color this object will show in the secondary camera.")]
    public Color uniqueSecondaryColor = Color.white;

    // This MUST match the Reference name of the property in your Shader Graph
    private static readonly int ColorPropertyID = Shader.PropertyToID("_SecondaryColor_");

    void Start()
    {
        ApplyColor();
    }

    // You can call this at runtime if the color needs to change dynamically!
    public void ApplyColor()
    {
        Renderer rend = GetComponent<Renderer>();
        MaterialPropertyBlock propertyBlock = new MaterialPropertyBlock();

        // Fetch any existing properties so we don't overwrite them
        rend.GetPropertyBlock(propertyBlock);

        // Inject our unique color
        propertyBlock.SetColor(ColorPropertyID, uniqueSecondaryColor);

        // Apply the block back to the renderer
        rend.SetPropertyBlock(propertyBlock);
    }

    // Optional: Let's you see the color update in the editor without pressing Play
    private void OnValidate()
    {
        ApplyColor();
    }
}
