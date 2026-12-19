using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float runSpeed = 8f;
    [SerializeField] private float jumpForce = 5f;
    [SerializeField] private float groundDistance = 0.4f;
    [SerializeField] private LayerMask groundMask = 1;

    [Header("Mouse Look Settings")]
    [SerializeField] private float mouseSensitivity = 100f;
    [SerializeField] private float maxLookAngle = 90f;

    [Header("References")]
    [SerializeField] private Transform headTransform;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private Transform groundCheck;

    // Private variables
    private Rigidbody rb;
    private bool isGrounded;
    private float xRotation = 0f;

    // Input Actions
    private InputAction moveAction;
    private InputAction lookAction;
    private InputAction jumpAction;
    private InputAction sprintAction;

    // Public control flags
    public bool canLook = true;

    private void Awake()
    {
        // Move Action
        moveAction = new InputAction("Move");
        moveAction.AddCompositeBinding("Dpad")
            .With("Up", "<Keyboard>/w")
            .With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a")
            .With("Right", "<Keyboard>/d");

        // Look Action
        lookAction = new InputAction("Look", binding: "<Mouse>/delta");

        // Jump Action
        jumpAction = new InputAction("Jump", binding: "<Keyboard>/space");

        // Sprint Action
        sprintAction = new InputAction("Sprint", binding: "<Keyboard>/leftShift");
    }

    private void OnEnable()
    {
        moveAction.Enable();
        lookAction.Enable();
        jumpAction.Enable();
        sprintAction.Enable();
    }

    private void OnDisable()
    {
        moveAction.Disable();
        lookAction.Disable();
        jumpAction.Disable();
        sprintAction.Disable();
    }
    
    // Input variables
    private float horizontal;
    private float vertical;
    private bool isRunning;
    private bool jumpPressed;

    void Start()
    {
        // Get the Rigidbody component
        rb = GetComponent<Rigidbody>();
        
        // If no Rigidbody exists, add one
        if (rb == null)
        {
            rb = gameObject.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.freezeRotation = true; // Prevent physics rotation
        }

        // Lock cursor to center of screen
        Cursor.lockState = CursorLockMode.Locked;

        // Auto-find components if not assigned
        SetupReferences();
    }

    void Update()
    {
        HandleInput();
        HandleMouseLook();
        HandleMovement();
        HandleJumping();
    }

    private void SetupReferences()
    {
        // Auto-find head transform if not assigned
        if (headTransform == null)
        {
            Transform capsule = transform.Find("Capsule");
            if (capsule != null)
            {
                headTransform = capsule.Find("Head");
            }
        }

        // Auto-find camera if not assigned
        if (cameraTransform == null && headTransform != null)
        {
            cameraTransform = headTransform.GetComponentInChildren<Camera>()?.transform;
        }

        // Create ground check if it doesn't exist
        if (groundCheck == null)
        {
            GameObject groundCheckObj = new GameObject("GroundCheck");
            groundCheckObj.transform.SetParent(transform);
            groundCheckObj.transform.localPosition = new Vector3(0, 0, 0);
            groundCheck = groundCheckObj.transform;
        }
    }

    private void HandleInput()
    {
        // Movement input
        Vector2 move = moveAction.ReadValue<Vector2>();
        horizontal = move.x;
        vertical = move.y;
        
        // Running input
        isRunning = sprintAction.IsPressed();
        
        // Jump input
        jumpPressed = jumpAction.WasPressedThisFrame();

        // Unlock cursor when ESC is pressed
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = Cursor.lockState == CursorLockMode.Locked ? 
                CursorLockMode.None : CursorLockMode.Locked;
        }
    }

    private void HandleMouseLook()
    {
        if (Cursor.lockState != CursorLockMode.Locked || !canLook) return;

        // Get mouse input
        // Scaled to match previous behavior approximately
        Vector2 look = lookAction.ReadValue<Vector2>();
        float mouseX = look.x * mouseSensitivity * 0.01f;
        float mouseY = look.y * mouseSensitivity * 0.01f;

        // Rotate the player body left and right
        transform.Rotate(Vector3.up * mouseX);

        // Rotate the head up and down
        xRotation -= mouseY;
        xRotation = Mathf.Clamp(xRotation, -maxLookAngle, maxLookAngle);
        
        if (headTransform != null)
        {
            headTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        }
        else if (cameraTransform != null)
        {
            cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);
        }
    }

    private void HandleMovement()
    {
        // Check if grounded
        isGrounded = Physics.CheckSphere(groundCheck.position, groundDistance, groundMask);

        // Calculate movement direction
        Vector3 direction = transform.right * horizontal + transform.forward * vertical;
        direction.y = 0f; // Remove any vertical component for horizontal movement
        
        // Determine speed based on running state
        float currentSpeed = isRunning ? runSpeed : walkSpeed;
        
        // Apply movement using Rigidbody linearVelocity
        Vector3 velocity = rb.linearVelocity;
        velocity.x = direction.x * currentSpeed;
        velocity.z = direction.z * currentSpeed;
        rb.linearVelocity = velocity;
    }

    private void HandleJumping()
    {
        // Jump using AddForce when grounded
        if (jumpPressed && isGrounded)
        {
            rb.AddForce(Vector3.up * jumpForce, ForceMode.Impulse);
        }
    }

    private void OnDrawGizmosSelected()
    {
        // Draw ground check sphere
        if (groundCheck != null)
        {
            Gizmos.color = isGrounded ? Color.green : Color.red;
            Gizmos.DrawWireSphere(groundCheck.position, groundDistance);
        }
    }
}
