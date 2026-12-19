using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class InteractableObject : MonoBehaviour
{
    private Rigidbody rb;
    private bool isHeld = false;
    private bool isFrozen = false;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    public void OnPickup()
    {
        isHeld = true;
        isFrozen = false;
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = false;
            rb.linearDamping = 10f; // Increase drag to verify stable movement
            rb.angularDamping = 5f;
        }
    }

    public void OnDrop()
    {
        isHeld = false;
        isFrozen = false;
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.linearDamping = 0f; // Reset drag
            rb.angularDamping = 0.05f;
        }
    }

    public void Freeze()
    {
        isHeld = false;
        isFrozen = true;
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
    }

    public bool IsHeld => isHeld;
    public bool IsFrozen => isFrozen;
}
