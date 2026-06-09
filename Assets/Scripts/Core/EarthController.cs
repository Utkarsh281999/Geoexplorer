using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

/// <summary>
/// Controls the Earth globe - rotation, zoom, and positioning
/// </summary>
public class EarthController : MonoBehaviour
{
    [Header("Rotation Settings")]
    public float autoRotateSpeed = 5f;
    public bool enableAutoRotate = true;

    [Header("Grab Settings")]
    public float grabRotationSpeed = 100f;
    public float grabZoomSpeed = 0.5f;

    [Header("Zoom Settings")]
    public float minScale = 0.5f;
    public float maxScale = 3.0f;
    public float zoomSpeed = 0.1f;

    private bool isGrabbed = false;
    private Vector3 previousGrabPosition;
    private Quaternion previousGrabRotation;
    private float currentScale = 1f;
    
    // Track the interactor to get position updates
    // Use the interface to be safe with different XRI versions/types
    private UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor currentInteractor;
    
    // Double-click detection
    private float lastGrabTime = -1f;
    private const float doubleClickThreshold = 0.5f;
    private Quaternion defaultRotation;

    void Start()
    {
        defaultRotation = transform.rotation;

        // Automatically configure the Interactable to NOT move the object
        // This ensures we only rotate it via our custom logic
        var grab = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        if (grab != null)
        {
            grab.trackPosition = false;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
        }
    }

    void Update()
    {
        if (isGrabbed && currentInteractor != null)
        {
            // Manual Rotation
            Transform interactorTransform = currentInteractor.transform;
            Vector3 currentPosition = interactorTransform.position;
            Quaternion currentRotation = interactorTransform.rotation;

            // 1. Positional Delta (Grab and Drag)
            Vector3 posDelta = currentPosition - previousGrabPosition;
            // Pitch (Up/Down): Drag Up -> Rotate Up (Natural). 
            // Positive X rotation moves front face DOWN. So we need Negative X rotation for Up drag.
            // posDelta.y > 0 -> want Negative Rot.
            // So -posDelta.y is correct for natural drag.
            float posRotX = -posDelta.y * grabRotationSpeed;
            
            // Yaw (Left/Right): Drag Right -> Rotate Right (Natural).
            // User reported Drag Right -> Rotates Left (Clockwise).
            // We want Drag Right -> Rotate Right (Counter-Clockwise).
            // Drag Right (x > 0).
            // Positive Y rotation is CCW.
            // So we want Positive Y rotation.
            // Previous was: posDelta.x * speed.
            // If that produced "Left" rotation, maybe the user's "Right" is different or coordinate system is flipped.
            // But they explicitly asked to "reverse" it.
            // So let's flip the sign to: -posDelta.x
            float posRotY = -posDelta.x * grabRotationSpeed;

            // 2. Rotational Delta (Wrist Twist)
            // Calculate relative rotation: current * inverse(prev)
            Quaternion rotDelta = currentRotation * Quaternion.Inverse(previousGrabRotation);
            Vector3 rotEuler = rotDelta.eulerAngles;
            
            // Normalize angles to -180 to 180
            if (rotEuler.x > 180) rotEuler.x -= 360;
            if (rotEuler.y > 180) rotEuler.y -= 360;

            // Combine inputs
            // Apply Yaw (Y-axis rotation) - Combine Drag and Wrist Twist
            // Also invert wrist twist if needed to match drag? Usually wrist twist matches controller.
            // Let's keep wrist twist as is for now, or maybe it needs inverting too?
            // If I twist hand right (CW), I expect Earth to spin CW? Or CCW?
            // Usually direct mapping: Hand CW -> Earth CW.
            // Hand CW is Positive Y? No, Right Hand Rule thumb up -> CCW is positive.
            // So CW is negative.
            // If I twist CW (neg), Earth rotates neg (CW).
            // So direct addition is likely correct for 1:1 mapping.
            float totalYaw = posRotY + rotEuler.y;
            transform.Rotate(Vector3.up, totalYaw, Space.World);

            // Apply Pitch (X-axis rotation)
            // Fix: Add rotational pitch (rotEuler.x) so wrist tilt works!
            float totalPitch = posRotX + rotEuler.x;
            transform.Rotate(Vector3.right, totalPitch, Space.World);

            previousGrabPosition = currentPosition;
            previousGrabRotation = currentRotation;
        }
        else if (enableAutoRotate)
        {
            // Auto Rotation
            transform.Rotate(Vector3.up, autoRotateSpeed * Time.deltaTime);
        }
    }

    /// <summary>
    /// Called when grabbed by VR controller
    /// </summary>
    public void OnGrabStart(SelectEnterEventArgs args)
    {
        // Check for double click
        if (Time.time - lastGrabTime < doubleClickThreshold)
        {
            transform.rotation = defaultRotation;
        }
        lastGrabTime = Time.time;

        isGrabbed = true;
        
        // Capture the interactor
        currentInteractor = args.interactorObject;
        if (currentInteractor != null)
        {
            previousGrabPosition = currentInteractor.transform.position;
            previousGrabRotation = currentInteractor.transform.rotation;
        }
    }

    /// <summary>
    /// Called when grab is released
    /// </summary>
    public void OnGrabEnd(SelectExitEventArgs args)
    {
        isGrabbed = false;
        currentInteractor = null;
    }

    /// <summary>
    /// Zoom in/out
    /// </summary>
    public void Zoom(float zoomDelta)
    {
        currentScale += zoomDelta * zoomSpeed;
        currentScale = Mathf.Clamp(currentScale, minScale, maxScale);
        transform.localScale = Vector3.one * currentScale;
    }
}
