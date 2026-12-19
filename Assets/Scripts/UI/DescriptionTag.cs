using UnityEngine;
using TMPro;

public class DescriptionTag : MonoBehaviour
{
    [SerializeField] private TMP_Text backgroundText; // Base class for both TextMeshPro and TextMeshProUGUI
    [SerializeField] private Transform targetCamera;
    
    public TaggableObject parentTaggable;

    private void Start()
    {
        if (targetCamera == null)
        {
            if (Camera.main != null) targetCamera = Camera.main.transform;
        }

        if (backgroundText == null) backgroundText = GetComponentInChildren<TMP_Text>();
    }

    private void Update()
    {
        if (targetCamera == null) return;
        
        // "only rotate on x and z" - user said this, but also "have its y axis perfectly straight".
        // This implies rotating AROUND the Y axis (Yaw). 
        // We calculate direction to camera, project it onto the XZ plane to ignore height differences.
        
        Vector3 direction = targetCamera.position - transform.position;
        direction.y = 0; // Flatten the vector on the Y axis
        
        if (direction != Vector3.zero)
        {
            // Point the UI towards the camera, but only using flat rotation
            // Standard LookRotation points Z-forward at the target.
            // TextMeshPro usually faces -Z (backwards) by default for font rendering facing forward?
            // Actually TMP usually faces +Z. But if looking at camera, it might be flipped. 
            // We'll use look rotation and adjust if needed (rotation *= 180).
            
            Quaternion rotation = Quaternion.LookRotation(direction);
            
            // UI elements often face "backwards" to the camera if instantiated facing Z+
            // If the text appears mirrored, we need to flip it here:
            rotation *= Quaternion.Euler(0, 180, 0); 

            transform.rotation = rotation;
        }
    }

    public void Setup(string text, TaggableObject taggable)
    {
        parentTaggable = taggable;
        
        if (backgroundText == null) backgroundText = GetComponentInChildren<TMP_Text>();

        if (backgroundText != null)
        {
            backgroundText.text = text;
        }

        // Ensure collider for raycast deletion
        if (GetComponent<Collider>() == null)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            // Add a reasonable default size for prototype interaction
            box.size = new Vector3(1.0f, 0.5f, 0.1f);
        }
    }
}
