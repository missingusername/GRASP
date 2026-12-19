using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteraction : MonoBehaviour
{
    [System.Serializable]
    public class InteractionSettings
    {
        public float maxRayDistance = 4f;
        public float minHoldDistance = 1.0f;
        public float maxHoldDistance = 10.0f;
        public float rotationSpeed = 0.5f;
        public float scrollSpeed = 0.5f;
        
        [Header("Scaling Settings")]
        public float minScale = 0.05f;
        public float maxScale = 20.0f;
        public float scaleSpeed = 0.15f;
        
        [Tooltip("Higher value = Snappier movement")]
        public float moveForce = 250f;
    }

    [Header("Configuration")]
    [SerializeField] private InteractionSettings settings;

    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private RenderTexture renderTextureOutput; // Assign the render texture that the render camera outputs to
    [SerializeField] private Material highlightMaterial; // Assign glowing highlight material
    
    // State
    private InteractableObject currentObject;
    private Rigidbody currentObjectRb;
    private float currentHoldDistance;
    private bool isRotating = false;
    private PlayerController playerController;
    private PromptExporter promptExporter;

    // Highlight State
    private InteractableObject currentHighlightedObject;
    private readonly System.Collections.Generic.List<Renderer> highlightedRenderers = new System.Collections.Generic.List<Renderer>();
    private readonly System.Collections.Generic.List<Material[]> originalMaterialsList = new System.Collections.Generic.List<Material[]>();

    // Input Actions
    private InputAction interactAction;
    private InputAction freezeAction;         // Right Click (M2) to Freeze while holding
    private InputAction rotateModeAction;     // Hold Ctrl to Rotate
    private InputAction scaleModifierAction;  // Hold Shift to Scale with Scroll Wheel
    private InputAction scaleUpAction;        // Numpad+ / Equals
    private InputAction scaleDownAction;      // Numpad- / Minus
    private InputAction mouseLookAction;      // Mouse Delta for rotation
    private InputAction scrollAction;         // Scroll Wheel for distance / scale
    private InputAction descriptionAction;
    private InputAction deleteAction;
    private InputAction reportAction; // 'R' to export scene data

    // External Reference
    private DescriptionInputManager descriptionManager;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        if (playerCamera == null) playerCamera = Camera.main;

        // Initialize Actions
        // Left Click to Pickup/Drop
        interactAction = new InputAction(type: InputActionType.Button);
        interactAction.AddBinding("<Mouse>/leftButton");

        // Right Click to Freeze while holding
        freezeAction = new InputAction(type: InputActionType.Button);
        freezeAction.AddBinding("<Mouse>/rightButton");

        // Hold Control to Rotate
        rotateModeAction = new InputAction(type: InputActionType.Button);
        rotateModeAction.AddBinding("<Keyboard>/leftCtrl");
        rotateModeAction.AddBinding("<Keyboard>/rightCtrl");
        rotateModeAction.AddBinding("<Keyboard>/ctrl");

        // Hold Shift for Scaling
        scaleModifierAction = new InputAction(type: InputActionType.Button);
        scaleModifierAction.AddBinding("<Keyboard>/leftShift");
        scaleModifierAction.AddBinding("<Keyboard>/rightShift");
        scaleModifierAction.AddBinding("<Keyboard>/shift");

        scaleUpAction = new InputAction(type: InputActionType.Button);
        scaleUpAction.AddBinding("<Keyboard>/numpadPlus");
        scaleUpAction.AddBinding("<Keyboard>/equals");

        scaleDownAction = new InputAction(type: InputActionType.Button);
        scaleDownAction.AddBinding("<Keyboard>/numpadMinus");
        scaleDownAction.AddBinding("<Keyboard>/minus");

        // Mouse Movement (Delta)
        mouseLookAction = new InputAction(type: InputActionType.Value);
        mouseLookAction.AddBinding("<Mouse>/delta");

        // Scroll Wheel (Y)
        scrollAction = new InputAction(type: InputActionType.Value);
        scrollAction.AddBinding("<Mouse>/scroll/y");

        // Description Key
        descriptionAction = new InputAction(type: InputActionType.Button);
        descriptionAction.AddBinding("<Keyboard>/f");

        // Report/Export Key
        reportAction = new InputAction(type: InputActionType.Button);
        reportAction.AddBinding("<Keyboard>/r");

        // Delete Key
        deleteAction = new InputAction(type: InputActionType.Button);
        deleteAction.AddBinding("<Keyboard>/delete");
        deleteAction.AddBinding("<Keyboard>/backspace");
    }

    private CubeDrawer cubeDrawer;

    private void Start()
    {
        descriptionManager = FindFirstObjectByType<DescriptionInputManager>();
        promptExporter = FindFirstObjectByType<PromptExporter>();
        cubeDrawer = GetComponent<CubeDrawer>();
        if (cubeDrawer == null) cubeDrawer = gameObject.AddComponent<CubeDrawer>();
        
        if (promptExporter == null)
        {
            promptExporter = gameObject.AddComponent<PromptExporter>();
        }

        // Initialize GeneratedImageDisplay to handle AI image returns
        if (GeneratedImageDisplay.Instance == null) { }
    }

    private void OnEnable()
    {
        interactAction.Enable();
        freezeAction.Enable();
        rotateModeAction.Enable();
        scaleModifierAction.Enable();
        scaleUpAction.Enable();
        scaleDownAction.Enable();
        mouseLookAction.Enable();
        scrollAction.Enable();
        descriptionAction.Enable();
        reportAction.Enable();
        deleteAction.Enable();
    }

    private void OnDisable()
    {
        interactAction.Disable();
        freezeAction.Disable();
        rotateModeAction.Disable();
        scaleModifierAction.Disable();
        scaleUpAction.Disable();
        scaleDownAction.Disable();
        mouseLookAction.Disable();
        scrollAction.Disable();
        descriptionAction.Disable();
        reportAction.Disable();
        deleteAction.Disable();
        ClearHighlight();
    }

    private bool wasDrawingLastFrame = false;
    private bool requireInputRelease = false;

    void Update()
    {
        HandleInteractionInput();
        MoveHeldObject();
        UpdateHoverHighlight();
    }
    
    private void HandleInteractionInput()
    {
        bool isDrawingNow = cubeDrawer != null && cubeDrawer.IsDrawing;

        // Detect when cube drawing mode just finished
        if (wasDrawingLastFrame && !isDrawingNow)
        {
            requireInputRelease = true;
        }
        wasDrawingLastFrame = isDrawingNow;

        // Block all interaction inputs if drawing a cube or if cursor is not locked
        if (isDrawingNow || Cursor.lockState != CursorLockMode.Locked) 
        {
            return;
        }

        // If drawing mode just ended, ignore pickup until left mouse button is released
        if (requireInputRelease)
        {
            if (interactAction.WasReleasedThisFrame() || !interactAction.IsPressed())
            {
                requireInputRelease = false;
            }
            else
            {
                return;
            }
        }

        // 0. Handle Report/Export Input (R)
        if (reportAction.WasPressedThisFrame())
        {
            if (promptExporter != null)
            {
                // Get the current render camera from RenderCameraManager
                Camera activeRenderCamera = RenderCameraManager.GetCurrentRenderCamera();
                promptExporter.ExportSceneData(renderTextureOutput, activeRenderCamera);
            }
        }

        // 1. Handle Description Input (F)
        if (descriptionAction.WasPressedThisFrame())
        {
            TryAddDescription();
        }

        // 1.5 Handle Deletion Input (Delete) or Backspace
        if (deleteAction.WasPressedThisFrame())
        {
            TryDeleteDescription();
        }

        // 2. Handle Pickup / Drop
        if (interactAction.WasPressedThisFrame())
        {
            if (currentObject == null) TryPickup();
        }
        else if (interactAction.WasReleasedThisFrame())
        {
            if (currentObject != null) Drop();
        }

        // Handle object scaling for held or hovered objects
        HandleScaling();

        // 2. Handle Object Manipulation (only if holding object)
        if (currentObject != null)
        {
            // Right Click (M2) to Freeze object in place (Garry's Mod style)
            if (freezeAction.WasPressedThisFrame())
            {
                FreezeHeldObject();
                return;
            }

            // Scroll to change distance (unless Shift is held for scaling)
            float scrollValue = scrollAction.ReadValue<float>();
            
            if (Mathf.Abs(scrollValue) > 0.01f && !scaleModifierAction.IsPressed())
            {
                float direction = Mathf.Sign(scrollValue); // -1 or 1
                currentHoldDistance += direction * settings.scrollSpeed;
                currentHoldDistance = Mathf.Clamp(currentHoldDistance, settings.minHoldDistance, settings.maxHoldDistance);
            }

            // Hold Ctrl to Rotate
            if (rotateModeAction.IsPressed())
            {
                if (!isRotating)
                {
                    isRotating = true;
                    if(playerController) playerController.canLook = false;
                }
                HandleRotation();
            }
            else
            {
                if (isRotating)
                {
                    isRotating = false;
                    if(playerController) playerController.canLook = true;
                }
            }
        }
        else
        {
            // If object lost (e.g. forcibly destroyed), reset state
            if (isRotating)
            {
                isRotating = false;
                if(playerController) playerController.canLook = true;
            }
        }
    }

    private void HandleScaling()
    {
        InteractableObject targetObj = currentObject != null ? currentObject : currentHighlightedObject;
        if (targetObj == null) return;

        float scaleDelta = 0f;
        float scrollValue = scrollAction.ReadValue<float>();

        // 1. Shift + Scroll Wheel
        if (scaleModifierAction.IsPressed() && Mathf.Abs(scrollValue) > 0.01f)
        {
            scaleDelta = Mathf.Sign(scrollValue) * settings.scaleSpeed;
        }
        // 2. Numpad + / Numpad - / Keyboard +/-
        else if (scaleUpAction.IsPressed())
        {
            scaleDelta = settings.scaleSpeed * Time.deltaTime * 5f;
        }
        else if (scaleDownAction.IsPressed())
        {
            scaleDelta = -settings.scaleSpeed * Time.deltaTime * 5f;
        }

        if (Mathf.Abs(scaleDelta) > 0.0001f)
        {
            Vector3 currentScale = targetObj.transform.localScale;
            float factor = 1f + scaleDelta;
            Vector3 newScale = currentScale * factor;

            newScale.x = Mathf.Clamp(newScale.x, settings.minScale, settings.maxScale);
            newScale.y = Mathf.Clamp(newScale.y, settings.minScale, settings.maxScale);
            newScale.z = Mathf.Clamp(newScale.z, settings.minScale, settings.maxScale);

            targetObj.transform.localScale = newScale;
        }
    }

    private void TryAddDescription()
    {
        if (descriptionManager == null) return;

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, settings.maxRayDistance))
        {
            TaggableObject taggable = hit.collider.GetComponentInParent<TaggableObject>();

            // Allow non-furniture objects if they are tagged as "taggable"
            if (taggable == null)
            {
                Transform taggedTransform = FindTaggedAncestor(hit.collider.transform, "taggable");
                if (taggedTransform != null)
                {
                    taggable = taggedTransform.GetComponent<TaggableObject>();
                    if (taggable == null)
                    {
                        taggable = taggedTransform.gameObject.AddComponent<TaggableObject>();
                        taggable.InitializeMetadata(taggedTransform.name, "");
                    }
                }
            }

            if (taggable != null)
            {
                // Open Input Manager
                descriptionManager.OpenInputFor(taggable, hit.point);
            }
        }
    }

    private void TryDeleteDescription()
    {
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, settings.maxRayDistance))
        {
            // First check if we hit the description tag itself
            DescriptionTag tag = hit.collider.GetComponentInParent<DescriptionTag>();
            
            if (tag != null && tag.parentTaggable != null)
            {
                if (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed)
                {
                    tag.parentTaggable.ClearDescription();
                }
                else
                {
                    if (currentObject != null && currentObject.gameObject == tag.parentTaggable.gameObject)
                    {
                        Drop();
                    }

                    Destroy(tag.parentTaggable.gameObject);
                }
                return;
            }

            // If we are looking at a taggable object, delete the object when it has no description.
            TaggableObject taggable = hit.collider.GetComponentInParent<TaggableObject>();
            if (taggable != null)
            {
                if (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed)
                {
                    taggable.ClearDescription();
                }
                else
                {
                    if (currentObject != null && currentObject.gameObject == taggable.gameObject)
                    {
                        Drop();
                    }

                    Destroy(taggable.gameObject);
                }
                return;
            }

            // Fallback: delete looked-at furniture/interactable object
            InteractableObject interactable = hit.collider.GetComponentInParent<InteractableObject>();
            if (interactable != null)
            {
                if (currentObject == interactable)
                {
                    Drop();
                }

                Destroy(interactable.gameObject);
            }
        }
    }

    private Transform FindTaggedAncestor(Transform start, string requiredTag)
    {
        Transform current = start;
        while (current != null)
        {
            bool hasTag = false;
            try
            {
                hasTag = current.CompareTag(requiredTag);
            }
            catch (UnityException)
            {
                return null;
            }

            if (hasTag)
            {
                return current;
            }

            current = current.parent;
        }

        return null;
    }

    private void HandleRotation()
    {
        Vector2 mouseDelta = mouseLookAction.ReadValue<Vector2>();
        
        // Horizontal mouse movement (X) -> Rotate around World Up (Y-axis)
        float rotX = mouseDelta.x * settings.rotationSpeed;
        
        // Vertical mouse movement (Y) -> Rotate around Camera Right (X-axis relative to view)
        float rotY = mouseDelta.y * settings.rotationSpeed;

        // Apply rotation to transform directly
        // Rotate around Y axis (World Up)
        currentObject.transform.Rotate(Vector3.up, -rotX, Space.World);
        
        // Rotate around Camera Right axis
        currentObject.transform.Rotate(playerCamera.transform.right, rotY, Space.World);
    }

    private void TryPickup()
    {
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, settings.maxRayDistance))
        {
            InteractableObject interactable = hit.collider.GetComponentInParent<InteractableObject>();
            if (interactable != null)
            {
                Pickup(interactable);
            }
        }
    }

    private void Pickup(InteractableObject obj)
    {
        currentObject = obj;
        currentObjectRb = obj.GetComponent<Rigidbody>();
        
        // Calculate initial hold distance based on current distance
        currentHoldDistance = Vector3.Distance(playerCamera.transform.position, obj.transform.position);
        currentHoldDistance = Mathf.Clamp(currentHoldDistance, settings.minHoldDistance, settings.maxHoldDistance);

        currentObject.OnPickup();
    }

    private void Drop()
    {
        if (currentObject != null)
        {
            currentObject.OnDrop();
            currentObject = null;
            currentObjectRb = null;
            if (isRotating)
            {
                isRotating = false;
                if(playerController) playerController.canLook = true;
            }
        }
    }

    private void FreezeHeldObject()
    {
        if (currentObject != null)
        {
            currentObject.Freeze();
            currentObject = null;
            currentObjectRb = null;
            if (isRotating)
            {
                isRotating = false;
                if(playerController) playerController.canLook = true;
            }
        }
    }

    private void MoveHeldObject()
    {
        if (currentObject != null && currentObjectRb != null)
        {
            // Calculate target position in front of camera
            Vector3 targetPosition = playerCamera.transform.position + playerCamera.transform.forward * currentHoldDistance;
            
            // Use velocity to move physics object to target (standard Unity physics pickup method)
            Vector3 direction = targetPosition - currentObject.transform.position;
            
            // Apply velocity
            currentObjectRb.linearVelocity = direction * settings.moveForce * Time.deltaTime; 

            // If NOT rotating manually, dampen rotational velocity so it stabilizes
            if (!isRotating)
            {
                currentObjectRb.angularVelocity *= 0.9f; 
            }
            else
            {
                // If rotating manually, force physics rotation to zero so it doesn't fight our Transform rotation
                currentObjectRb.angularVelocity = Vector3.zero;
            }
        }
    }

    private void UpdateHoverHighlight()
    {
        // Don't highlight while cursor is unlocked or while drawing a cube or holding an object
        if (Cursor.lockState != CursorLockMode.Locked || (cubeDrawer != null && cubeDrawer.IsDrawing) || currentObject != null)
        {
            ClearHighlight();
            return;
        }

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, settings.maxRayDistance))
        {
            InteractableObject interactable = hit.collider.GetComponentInParent<InteractableObject>();
            if (interactable != null)
            {
                if (currentHighlightedObject != interactable)
                {
                    ClearHighlight();
                    HighlightObject(interactable);
                }
                return;
            }
        }

        ClearHighlight();
    }

    private void HighlightObject(InteractableObject obj)
    {
        if (obj == null || highlightMaterial == null) return;

        currentHighlightedObject = obj;
        highlightedRenderers.Clear();
        originalMaterialsList.Clear();

        // Get all renderers on this object and all of its children (handles multi-mesh furniture)
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>();
        foreach (Renderer rend in renderers)
        {
            if (rend == null) continue;

            Material[] origMats = rend.sharedMaterials;
            highlightedRenderers.Add(rend);
            originalMaterialsList.Add(origMats);

            // Create new array with highlight material overlay added
            Material[] newMats = new Material[origMats.Length + 1];
            for (int i = 0; i < origMats.Length; i++)
            {
                newMats[i] = origMats[i];
            }
            newMats[origMats.Length] = highlightMaterial;

            rend.sharedMaterials = newMats;
        }
    }

    public void ClearHighlight()
    {
        for (int i = 0; i < highlightedRenderers.Count; i++)
        {
            Renderer rend = highlightedRenderers[i];
            Material[] origMats = originalMaterialsList[i];

            if (rend != null && origMats != null)
            {
                rend.sharedMaterials = origMats;
            }
        }

        currentHighlightedObject = null;
        highlightedRenderers.Clear();
        originalMaterialsList.Clear();
    }
}
