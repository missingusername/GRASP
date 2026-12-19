using UnityEngine;
using UnityEngine.InputSystem;

public class RenderCameraManager : MonoBehaviour
{
    public enum DepthMappingMode
    {
        Linear,
        Logarithmic
    }

    [Header("Configuration")]
    [SerializeField] private GameObject cameraPrefab;
    [SerializeField] private Vector3 spawnOffset = Vector3.zero;
    [SerializeField] private bool normalizeDepthMap = true;
    [SerializeField] private DepthMappingMode depthMappingMode = DepthMappingMode.Linear;

    [Header("References")]
    [SerializeField] private Camera playerCamera;

    // Input
    private InputAction placeCameraAction;

    // State
    private GameObject currentRenderCamera;
    private static Camera currentRenderCameraInstance;
    private static RenderCameraManager currentInstance;

    public static Camera GetCurrentRenderCamera()
    {
        return currentRenderCameraInstance;
    }

    public static bool ShouldNormalizeDepthMap()
    {
        return currentInstance == null || currentInstance.normalizeDepthMap;
    }

    public static DepthMappingMode GetDepthMappingMode()
    {
        return currentInstance == null ? DepthMappingMode.Linear : currentInstance.depthMappingMode;
    }

    private void Awake()
    {
        currentInstance = this;

        if (playerCamera == null) playerCamera = Camera.main;

        // Initialize Action
        placeCameraAction = new InputAction(type: InputActionType.Button);
        placeCameraAction.AddBinding("<Keyboard>/q");
    }

    private void OnEnable()
    {
        placeCameraAction.Enable();
    }

    private void OnDisable()
    {
        placeCameraAction.Disable();
    }

    private void Update()
    {
        // Don't process input if we are in a menu or cursor is unlocked
        if (Cursor.lockState != CursorLockMode.Locked) return;

        if (placeCameraAction.WasPressedThisFrame())
        {
            PlaceCamera();
        }
    }

    private void PlaceCamera()
    {
        if (cameraPrefab == null)
        {
            Debug.LogWarning("RenderCameraManager: Camera Prefab is not assigned!");
            return;
        }

        // If a camera already exists, destroy it (or move it?)
        // Let's destroy and recreate logic for now to keep it clean, 
        // effectively "moving" it if we only want one.
        if (currentRenderCamera != null)
        {
            Destroy(currentRenderCamera);
        }

        // Spawn position and rotation match the player's camera
        Vector3 spawnPos = playerCamera.transform.position + playerCamera.transform.TransformDirection(spawnOffset);
        Quaternion spawnRot = playerCamera.transform.rotation;

        currentRenderCamera = Instantiate(cameraPrefab, spawnPos, spawnRot);
        currentRenderCamera.name = "RenderCamera";

        // Prevent the new camera from taking over the view
        Camera newCam = currentRenderCamera.GetComponent<Camera>();
        if (newCam == null) newCam = currentRenderCamera.GetComponentInChildren<Camera>();
        
        if (newCam != null && playerCamera != null)
        {
            // Set depth lower than player's camera so player view stays on top
            newCam.depth = playerCamera.depth - 1;
            // Store the camera instance for export access
            currentRenderCameraInstance = newCam;
        }

        // prevent multiple audio listeners
        AudioListener newListener = currentRenderCamera.GetComponent<AudioListener>();
        if (newListener == null) newListener = currentRenderCamera.GetComponentInChildren<AudioListener>();
        
        if (newListener != null)
        {
            newListener.enabled = false;
        }
    }
}
