using UnityEngine;

public class Billboard : MonoBehaviour
{
    [SerializeField] private bool reverseFace = true; 

    private Camera mainCamera;

    private void Start()
    {
        mainCamera = Camera.main;
    }

    private void Update()
    {
        if (mainCamera == null) return;

        // Get direction to camera
        Vector3 direction = mainCamera.transform.position - transform.position;
        
        // Zero out the Y component so it stays flat
        direction.y = 0;

        // If direction is valid
        if (direction != Vector3.zero)
        {
            Quaternion rotation = Quaternion.LookRotation(direction);
            transform.rotation = rotation;
            
            if (reverseFace)
            {
                // UI Canvas renders 'Backwards' in world space usually (Z is backward)
                // So if we LookAt camera, we see the back unless we rotate 180.
                transform.Rotate(0, 180, 0); 
            }
        }
    }
}
