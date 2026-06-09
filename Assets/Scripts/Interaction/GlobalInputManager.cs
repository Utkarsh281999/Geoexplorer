using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Manages global input actions using the Unity Input System.
/// Uses InputActionProperty for XR-friendly binding.
/// </summary>
public class GlobalInputManager : MonoBehaviour
{
    public static GlobalInputManager Instance { get; private set; }

    [Header("Input Actions")]
    [Tooltip("Assign a dedicated button action (recommended: RightHand PrimaryButton/A or Secondary/B).")]
    public InputActionProperty switchDatasetAction;

    [Header("Safety")]
    [Tooltip("Minimum time between dataset toggles to avoid double-triggering.")]
    public float toggleCooldownSeconds = 0.25f;

    private float lastToggleTime = -999f;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    void OnEnable()
    {
        if (switchDatasetAction.action == null)
        {
            Debug.LogWarning("GlobalInputManager: switchDatasetAction is not assigned.");
            return;
        }

        switchDatasetAction.action.Enable();
        switchDatasetAction.action.performed += OnSwitchDatasetPerformed;
    }

    void OnDisable()
    {
        if (switchDatasetAction.action == null) return;

        switchDatasetAction.action.performed -= OnSwitchDatasetPerformed;
        switchDatasetAction.action.Disable();
    }

    private void OnSwitchDatasetPerformed(InputAction.CallbackContext context)
    {
        // Debounce
        if (Time.time - lastToggleTime < toggleCooldownSeconds)
            return;

        lastToggleTime = Time.time;

        if (DataManager.Instance == null)
        {
            Debug.LogWarning("GlobalInputManager: DataManager.Instance is null (not ready yet).");
            return;
        }

        DataManager.Instance.ToggleDataset();
        Debug.Log("GlobalInputManager: Dataset toggled via input.");
    }
}
