using UnityEngine;
using UnityEngine.InputSystem;

public class CubeDrawer : MonoBehaviour
{
    public enum DrawingState
    {
        Disabled,
        AwaitingFirstPoint,
        PlacingSecondPoint
    }

    [Header("Settings")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float maxRayDistance = 30f;
    [SerializeField] private float minHoldDistance = 0.5f;
    [SerializeField] private float scrollSpeed = 1.0f;
    [SerializeField] private Color wireframeColor = Color.cyan;
    [SerializeField] private float lineThickness = 0.03f;

    // State
    private DrawingState currentState = DrawingState.Disabled;
    private Vector3 point1;
    private Vector3 point2;
    private float currentDistance = 3f;

    // References
    private LineRenderer lineRenderer;
    private GameObject point1Marker;
    private PlayerController playerController;
    private PlayerInteraction playerInteraction;

    // Input Actions
    private InputAction clickAction;
    private InputAction cancelAction;
    private InputAction scrollAction;

    public bool IsDrawing => currentState != DrawingState.Disabled;

    private void Awake()
    {
        playerController = GetComponent<PlayerController>();
        playerInteraction = GetComponent<PlayerInteraction>();
        if (playerCamera == null) playerCamera = Camera.main;

        // Initialize Input Actions
        clickAction = new InputAction("CubeDrawClick", binding: "<Mouse>/leftButton");
        cancelAction = new InputAction("CubeDrawCancel");
        cancelAction.AddBinding("<Mouse>/rightButton");
        cancelAction.AddBinding("<Keyboard>/escape");

        scrollAction = new InputAction("CubeDrawScroll", type: InputActionType.Value);
        scrollAction.AddBinding("<Mouse>/scroll/y");

        SetupLineRenderer();
    }

    private void SetupLineRenderer()
    {
        GameObject lineObj = new GameObject("CubeWireframeRenderer");
        lineObj.transform.SetParent(transform);
        lineRenderer = lineObj.AddComponent<LineRenderer>();

        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = 16;
        lineRenderer.startWidth = lineThickness;
        lineRenderer.endWidth = lineThickness;

        // Material setup
        Material lineMat = new Material(Shader.Find("Sprites/Default"));
        lineRenderer.material = lineMat;
        lineRenderer.startColor = wireframeColor;
        lineRenderer.endColor = wireframeColor;
        lineRenderer.enabled = false;

        // Setup Point 1 Marker
        point1Marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(point1Marker.GetComponent<Collider>());
        point1Marker.transform.SetParent(transform);
        point1Marker.transform.localScale = Vector3.one * 0.08f;
        
        Material markerMat = new Material(Shader.Find("Sprites/Default"));
        markerMat.color = wireframeColor;
        point1Marker.GetComponent<Renderer>().material = markerMat;
        point1Marker.SetActive(false);
    }

    private void OnEnable()
    {
        clickAction.Enable();
        cancelAction.Enable();
        scrollAction.Enable();
    }

    private void OnDisable()
    {
        clickAction.Disable();
        cancelAction.Disable();
        scrollAction.Disable();
    }

    public void StartDrawingMode()
    {
        currentState = DrawingState.AwaitingFirstPoint;
        if (lineRenderer != null) lineRenderer.enabled = false;
        if (point1Marker != null) point1Marker.SetActive(false);

        // Ensure cursor is locked for gameplay view aiming
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (playerController) playerController.enabled = true;
    }

    public void CancelDrawingMode()
    {
        currentState = DrawingState.Disabled;
        if (lineRenderer != null) lineRenderer.enabled = false;
        if (point1Marker != null) point1Marker.SetActive(false);
    }

    private void Update()
    {
        if (currentState == DrawingState.Disabled) return;

        // Handle Cancel (ESC or Right Click)
        if (cancelAction.WasPressedThisFrame())
        {
            CancelDrawingMode();
            return;
        }

        if (currentState == DrawingState.AwaitingFirstPoint)
        {
            HandleFirstPointPlacement();
        }
        else if (currentState == DrawingState.PlacingSecondPoint)
        {
            HandleSecondPointPlacement();
        }
    }

    private void HandleFirstPointPlacement()
    {
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        Vector3 targetPoint;
        if (Physics.Raycast(ray, out hit, maxRayDistance))
        {
            targetPoint = hit.point;
        }
        else
        {
            targetPoint = ray.origin + ray.direction * 3f;
        }

        // Show marker under crosshair before click
        if (point1Marker != null)
        {
            point1Marker.transform.position = targetPoint;
            point1Marker.SetActive(true);
        }

        // Left Click sets Point 1
        if (clickAction.WasPressedThisFrame())
        {
            point1 = targetPoint;
            currentDistance = Vector3.Distance(playerCamera.transform.position, point1);

            point2 = point1;
            currentState = DrawingState.PlacingSecondPoint;
            if (lineRenderer != null) lineRenderer.enabled = true;
            if (point1Marker != null) point1Marker.SetActive(false);
        }
    }

    private void HandleSecondPointPlacement()
    {
        // Scroll wheel adjusts depth
        float scrollVal = scrollAction.ReadValue<float>();
        if (Mathf.Abs(scrollVal) > 0.01f)
        {
            float dir = Mathf.Sign(scrollVal);
            currentDistance += dir * scrollSpeed;
            currentDistance = Mathf.Clamp(currentDistance, minHoldDistance, maxRayDistance);
        }

        // Raycast from view to determine Point 2 position (surface hit or projected distance)
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, currentDistance))
        {
            point2 = hit.point;
        }
        else
        {
            point2 = ray.origin + ray.direction * currentDistance;
        }

        // Update wireframe preview box
        UpdateWireframeBox(point1, point2);

        // Left Click finalizes the cube
        if (clickAction.WasPressedThisFrame())
        {
            CreateSolidCube(point1, point2);
            CancelDrawingMode();
        }
    }

    private void UpdateWireframeBox(Vector3 p1, Vector3 p2)
    {
        if (lineRenderer == null) return;

        Vector3 min = Vector3.Min(p1, p2);
        Vector3 max = Vector3.Max(p1, p2);

        // 8 corners of the box
        Vector3 v0 = new Vector3(min.x, min.y, min.z);
        Vector3 v1 = new Vector3(max.x, min.y, min.z);
        Vector3 v2 = new Vector3(max.x, max.y, min.z);
        Vector3 v3 = new Vector3(min.x, max.y, min.z);
        Vector3 v4 = new Vector3(min.x, min.y, max.z);
        Vector3 v5 = new Vector3(max.x, min.y, max.z);
        Vector3 v6 = new Vector3(max.x, max.y, max.z);
        Vector3 v7 = new Vector3(min.x, max.y, max.z);

        // Continuous 16-point loop drawing all 12 edges
        Vector3[] points = new Vector3[16]
        {
            v0, v1, v2, v3, v0, // Bottom ring
            v4, v5, v6, v7, v4, // Top ring & v0-v4 vertical
            v5, v1,             // v5-v1 vertical
            v2, v6,             // v2-v6 vertical
            v7, v3              // v7-v3 vertical
        };

        lineRenderer.SetPositions(points);
    }

    private void CreateSolidCube(Vector3 p1, Vector3 p2)
    {
        Vector3 min = Vector3.Min(p1, p2);
        Vector3 max = Vector3.Max(p1, p2);

        Vector3 size = max - min;
        // Enforce minimum thickness so it's a valid 3D volume
        size.x = Mathf.Max(size.x, 0.05f);
        size.y = Mathf.Max(size.y, 0.05f);
        size.z = Mathf.Max(size.z, 0.05f);

        Vector3 center = (min + max) * 0.5f;

        // Root GameObject with uniform (1,1,1) scale so attached children (tags, UI, etc.) never distort when rotated
        GameObject cubeObj = new GameObject("Drawn Box");
        cubeObj.transform.position = center;
        cubeObj.transform.rotation = Quaternion.identity;
        cubeObj.transform.localScale = Vector3.one;

        // Visual Mesh child scaled to the requested box dimensions
        GameObject visualModel = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visualModel.name = "Model";
        visualModel.transform.SetParent(cubeObj.transform, false);
        visualModel.transform.localPosition = Vector3.zero;
        visualModel.transform.localRotation = Quaternion.identity;
        visualModel.transform.localScale = size;

        // Move collider to root GameObject
        Collider visualCollider = visualModel.GetComponent<Collider>();
        if (visualCollider != null) Destroy(visualCollider);

        BoxCollider rootCollider = cubeObj.AddComponent<BoxCollider>();
        rootCollider.size = size;

        // Add Rigidbody
        Rigidbody rb = cubeObj.AddComponent<Rigidbody>();
        rb.mass = 1f;

        // Add FurnitureObject component for OOP & tagging support
        FurnitureObject furniture = cubeObj.AddComponent<FurnitureObject>();
        Color randomColor = Random.ColorHSV(0f, 1f, 0.65f, 1f, 0.65f, 1f);
        furniture.Initialize("Drawn Box", randomColor);

        // Start off frozen in place
        furniture.Freeze();
    }
}
