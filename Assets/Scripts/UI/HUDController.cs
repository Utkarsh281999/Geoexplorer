using UnityEngine;
using TMPro;

/// <summary>
/// Controls the Head-Up Display (HUD) that follows the camera.
/// Displays current dataset info and country details.
/// </summary>
public class HUDController : MonoBehaviour
{
    public static HUDController Instance { get; private set; }

    [Header("UI References")]
    public Canvas hudCanvas;
    public TextMeshProUGUI datasetTitleText;
    public TextMeshProUGUI countryInfoText;
    public GameObject infoPanel;

    [Header("Follow Settings")]
    public bool followCamera = true;
    public bool faceCamera = true;
    public float followDistance = 2.0f;
    public float smoothSpeed = 5.0f;

    private Transform mainCameraTransform;

    [Header("Visual Styling")]
    public Color co2Color = new Color(1f, 0.4f, 0.4f);
    public Color gdpColor = new Color(0.4f, 1f, 0.4f);
    public Color neutralColor = Color.white;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
    }

    void Start()
    {
        // Cache camera (works in editor + XR sim)
        mainCameraTransform = Camera.main ? Camera.main.transform : null;

        // Subscribe to dataset changes
        if (DataManager.Instance != null)
        {
            DataManager.Instance.OnDatasetChanged += UpdateDatasetDisplay;
            UpdateDatasetDisplay(DataManager.Instance.currentDataset);
        }
        else
        {
            Debug.LogWarning("HUDController: DataManager.Instance not found at Start().");
        }

        if (infoPanel != null)
            infoPanel.SetActive(false);
    }

    void OnDestroy()
    {
        if (DataManager.Instance != null)
            DataManager.Instance.OnDatasetChanged -= UpdateDatasetDisplay;
    }

    void Update()
    {
        // In case Camera.main becomes available later
        if (mainCameraTransform == null && Camera.main != null)
            mainCameraTransform = Camera.main.transform;

        if (mainCameraTransform == null || hudCanvas == null) return;

        // Follow
        if (followCamera)
        {
            Vector3 targetPosition = mainCameraTransform.position + mainCameraTransform.forward * followDistance;
            hudCanvas.transform.position = Vector3.Lerp(
                hudCanvas.transform.position,
                targetPosition,
                Time.deltaTime * smoothSpeed
            );
        }

        // Face camera (FIXED)
        if (followCamera || faceCamera)
        {
            Vector3 dirToCamera = mainCameraTransform.position - hudCanvas.transform.position;
            if (dirToCamera.sqrMagnitude > 0.0001f)
                hudCanvas.transform.rotation = Quaternion.LookRotation(dirToCamera);
        }
    }

    private void UpdateDatasetDisplay(DataManager.DatasetType datasetType)
    {
        if (datasetTitleText == null) return;

        bool isCo2 = datasetType == DataManager.DatasetType.CO2_Emissions;
        string colorHex = ColorUtility.ToHtmlStringRGB(isCo2 ? co2Color : gdpColor);

        string title = isCo2 ? "Global CO2 Emissions" : "GDP Per Capita";
        datasetTitleText.text = $"<color=#{colorHex}>{title}</color>";
    }

    public void ShowCountryInfo(string countryCode)
    {
        if (DataManager.Instance == null) return;

        CountryData data = DataManager.Instance.GetCountryData(countryCode);
        if (data == null) return;

        if (infoPanel != null) infoPanel.SetActive(true);

        if (countryInfoText != null)
        {
            bool isCo2 = DataManager.Instance.currentDataset == DataManager.DatasetType.CO2_Emissions;
            string unit = isCo2 ? "kt" : "USD";
            string colorHex = ColorUtility.ToHtmlStringRGB(isCo2 ? co2Color : gdpColor);

            countryInfoText.text =
                $"<size=120%><b>{data.countryName}</b></size>\n" +
                $"<color=#{colorHex}>{data.value:N0}</color> <size=70%>{unit}</size>";
        }
    }

    public void HideCountryInfo()
    {
        if (infoPanel != null) infoPanel.SetActive(false);
    }
}
