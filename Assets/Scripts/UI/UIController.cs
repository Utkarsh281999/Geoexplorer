using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Globalization;

public class UIController : MonoBehaviour
{
    public static UIController Instance { get; private set; }

    [Header("Info Panel References")]
    public GameObject infoPanelCanvas;
    public RectTransform infoPanelRect;
    public CanvasGroup infoCanvasGroup;
    public TextMeshProUGUI countryNameText;
    public TextMeshProUGUI dataValueText;
    public TextMeshProUGUI dataTypeText;
    public Image flagImage;

    [Header("Dataset Selection")]
    public Button co2Button;
    public Button gdpButton;
    public TextMeshProUGUI currentDatasetText;

    [Header("Look & Feel")]
    public Image panelBackground;
    public Color co2Accent = new Color(0.20f, 0.80f, 0.90f, 1f);
    public Color gdpAccent = new Color(0.95f, 0.75f, 0.25f, 1f);

    [Header("Popup Behavior")]
    public bool followWorldTarget = true;
    public Vector3 worldOffset = new Vector3(0.0f, 0.12f, 0.0f);
    public float followSmoothing = 16f;
    public float scaleWhenShown = 1f;
    public float scaleWhenHidden = 0.92f;

    [Header("Animation")]
    public float fadeInSpeed = 14f;
    public float fadeOutSpeed = 18f;

    [Header("Text Styling")]
    [Range(0f, 1f)] public float metaAlpha = 0.80f;
    [Range(0f, 1f)] public float unitAlpha = 0.65f;

    [Header("Dataset Selector Styling")]
    [Range(0f, 1f)] public float selectorInactiveAlpha = 0.22f;
    [Range(0f, 1f)] public float selectorInactiveTextAlpha = 0.70f;
    public float selectorActiveScale = 1.06f;
    public float selectorInactiveScale = 0.98f;

    private Color metaColor;
    private Color unitColor;

    private bool wantsVisible = false;
    private Transform worldTarget;
    private Camera cam;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private Image co2BtnImage;
    private Image gdpBtnImage;
    private TextMeshProUGUI co2BtnText;
    private TextMeshProUGUI gdpBtnText;

    // ✅ dataset toggles the infoPanel ON/OFF
    private bool datasetPanelEnabled = false;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
    }

    void Start()
    {
        cam = Camera.main;

        if (co2Button != null)
            co2Button.onClick.AddListener(() => OnDatasetButtonClicked(DataManager.DatasetType.CO2_Emissions));

        if (gdpButton != null)
            gdpButton.onClick.AddListener(() => OnDatasetButtonClicked(DataManager.DatasetType.GDP_PerCapita));

        metaColor = new Color(1f, 1f, 1f, metaAlpha);
        unitColor = new Color(1f, 1f, 1f, unitAlpha);

        ForceRichTextOnPanel();
        ConfigureForVisibility();

        EnsureCanvasGroup();
        HardHide();

        CacheDatasetSelectorVisuals();

        UpdateDatasetDisplay();
        UpdateDatasetSelectorVisuals();
    }

    void Update()
    {
        if (followWorldTarget && wantsVisible && worldTarget != null && cam != null && infoPanelRect != null)
        {
            Vector3 worldPos = worldTarget.position + worldOffset;
            Vector3 screen = cam.WorldToScreenPoint(worldPos);

            if (screen.z < 0.01f) wantsVisible = false;
            else
                infoPanelRect.position = Vector3.Lerp(infoPanelRect.position, screen, Time.deltaTime * followSmoothing);
        }

        if (infoCanvasGroup == null || infoPanelRect == null) return;

        float targetAlpha = wantsVisible ? 1f : 0f;
        float speed = wantsVisible ? fadeInSpeed : fadeOutSpeed;

        infoCanvasGroup.alpha = Mathf.MoveTowards(infoCanvasGroup.alpha, targetAlpha, Time.deltaTime * speed);

        float targetScale = wantsVisible ? scaleWhenShown : scaleWhenHidden;
        float newS = Mathf.Lerp(infoPanelRect.localScale.x, targetScale, Time.deltaTime * speed);
        infoPanelRect.localScale = new Vector3(newS, newS, newS);

        if (!wantsVisible && infoCanvasGroup.alpha <= 0.001f && infoPanelCanvas.activeSelf)
            infoPanelCanvas.SetActive(false);
    }

    private void ForceRichTextOnPanel()
    {
        if (infoPanelCanvas != null)
        {
            var tmps = infoPanelCanvas.GetComponentsInChildren<TMP_Text>(true);
            foreach (var t in tmps) t.richText = true;
        }
    }

    private void ConfigureForVisibility()
    {
        if (countryNameText != null)
        {
            countryNameText.enableWordWrapping = false;
            countryNameText.overflowMode = TextOverflowModes.Overflow;
        }

        if (dataValueText != null)
        {
            dataValueText.enableWordWrapping = false;
            dataValueText.overflowMode = TextOverflowModes.Overflow;

            dataValueText.enableAutoSizing = true;
            dataValueText.fontSizeMin = 18;
            dataValueText.fontSizeMax = Mathf.Max(28, dataValueText.fontSize);
        }

        if (dataTypeText != null)
        {
            dataTypeText.enableWordWrapping = false;
            dataTypeText.overflowMode = TextOverflowModes.Overflow;
        }
    }

    private void EnsureCanvasGroup()
    {
        if (infoPanelCanvas == null) return;

        if (infoCanvasGroup == null)
        {
            infoCanvasGroup = infoPanelCanvas.GetComponent<CanvasGroup>();
            if (infoCanvasGroup == null)
                infoCanvasGroup = infoPanelCanvas.AddComponent<CanvasGroup>();
        }

        if (infoPanelRect == null)
            infoPanelRect = infoPanelCanvas.GetComponent<RectTransform>();
    }

    private void HardHide()
    {
        if (infoPanelCanvas != null) infoPanelCanvas.SetActive(false);
        if (infoCanvasGroup != null) infoCanvasGroup.alpha = 0f;
        if (infoPanelRect != null) infoPanelRect.localScale = Vector3.one * scaleWhenHidden;
        wantsVisible = false;
    }

    // -----------------------------
    // Dataset button toggle
    // -----------------------------
    private void OnDatasetButtonClicked(DataManager.DatasetType clicked)
    {
        if (DataManager.Instance == null) return;

        // same dataset while enabled -> OFF
        if (datasetPanelEnabled && DataManager.Instance.currentDataset == clicked)
        {
            datasetPanelEnabled = false;
            HideCountryInfo(); // hide the whole info panel
            UpdateDatasetSelectorVisuals();
            UpdateDatasetDisplay();
            return;
        }

        // turn ON and switch
        datasetPanelEnabled = true;
        DataManager.Instance.SwitchDataset(clicked);

        UpdateDatasetSelectorVisuals();
        UpdateDatasetDisplay();
    }

    // -----------------------------
    // Public API
    // -----------------------------
    public void SetWorldTarget(Transform t) => worldTarget = t;

    // click/select
    public void ShowCountryInfo(string countryCode)
    {
        if (!datasetPanelEnabled) return; // OFF means no data panel on select either
        if (DataManager.Instance == null) return;

        CountryData data = DataManager.Instance.GetCountryData(countryCode);
        string displayName = (data != null && !string.IsNullOrEmpty(data.countryName)) ? data.countryName : countryCode;

        bool isCO2 = DataManager.Instance.currentDataset == DataManager.DatasetType.CO2_Emissions;
        string label = isCO2 ? "CO2 Emissions (2024)" : "GDP Per Capita (2024)";
        string unit  = isCO2 ? "kt CO2" : "USD / capita";

        SetAccent(DataManager.Instance.currentDataset);
        ShowPanelCommon(displayName, label);

        if (data != null) ApplyPrettyValue(data.value, unit);
        else ApplyNoData(unit);
    }

    // hover (ray hitting marker)
    public void ShowCountryInfoHoverActive(string countryCode, string countryName)
    {
        if (DataManager.Instance == null) return;

        string displayName = !string.IsNullOrWhiteSpace(countryName) ? countryName : countryCode;

        // ✅ OFF MODE: show ONLY country name, clear everything else (prevents “globe name” / stale text)
        if (!datasetPanelEnabled)
        {
            SetNeutralAccent();
            ShowNameOnly(displayName);
            return;
        }

        // ✅ ON MODE: show dataset info
        bool isCO2 = DataManager.Instance.currentDataset == DataManager.DatasetType.CO2_Emissions;
        string label = isCO2 ? "CO2 Emissions (2024)" : "GDP Per Capita (2024)";
        string unit  = isCO2 ? "kt CO2" : "USD / capita";

        SetAccent(DataManager.Instance.currentDataset);

        CountryData data = isCO2
            ? DataManager.Instance.GetCO2CountryDataSmart(countryCode, countryName)
            : DataManager.Instance.GetGDPCountryDataSmart(countryCode, countryName);

        ShowPanelCommon(displayName, label);

        if (data != null) ApplyPrettyValue(data.value, unit);
        else ApplyNoData(unit);
    }

    public void HideCountryInfo() => wantsVisible = false;

    // -----------------------------
    // Internals
    // -----------------------------
    private void ShowPanelCommon(string countryName, string dataLabel)
    {
        if (infoPanelCanvas == null) return;
        EnsureCanvasGroup();

        if (!infoPanelCanvas.activeSelf)
            infoPanelCanvas.SetActive(true);

        // Always clear first to prevent stale/overlapping content
        ClearTexts();

        if (countryNameText != null)
        {
            countryNameText.text = countryName;
            countryNameText.color = Color.white;
            countryNameText.fontStyle = FontStyles.Bold;
        }

        if (dataTypeText != null)
        {
            dataTypeText.text = dataLabel;
            dataTypeText.color = metaColor;
            dataTypeText.fontStyle = FontStyles.Normal;
        }

        wantsVisible = true;
    }

    // ✅ Name-only helper (OFF mode)
    private void ShowNameOnly(string countryName)
    {
        if (infoPanelCanvas == null) return;
        EnsureCanvasGroup();

        if (!infoPanelCanvas.activeSelf)
            infoPanelCanvas.SetActive(true);

        ClearTexts();

        if (countryNameText != null)
        {
            countryNameText.text = countryName;
            countryNameText.color = Color.white;
            countryNameText.fontStyle = FontStyles.Bold;
        }

        // keep value/label blank
        wantsVisible = true;
    }

    // ✅ Clears stale text so nothing “sticks” behind
    private void ClearTexts()
    {
        if (countryNameText != null) countryNameText.text = "";
        if (dataValueText != null) dataValueText.text = "";
        if (dataTypeText != null) dataTypeText.text = "";
    }

    private void SetNeutralAccent()
    {
        if (panelBackground == null) return;
        // subtle dark neutral (looks good in VR, and doesn't look like CO2/GDP)
        panelBackground.color = new Color(0f, 0f, 0f, 0.55f);
    }

    private void SetAccent(DataManager.DatasetType type)
    {
        if (panelBackground == null) return;
        panelBackground.color = (type == DataManager.DatasetType.CO2_Emissions) ? co2Accent : gdpAccent;
    }

    private string FormatNumber(float v)
        => (v >= 1000f) ? v.ToString("N0", Inv) : v.ToString("N2", Inv);

    private void ApplyPrettyValue(float value, string unit)
    {
        if (dataValueText == null) return;

        string num = FormatNumber(value);
        dataValueText.text = $"{num}\n{unit}";
        dataValueText.fontStyle = FontStyles.Bold;
        dataValueText.color = Color.white;
    }

    private void ApplyNoData(string unit)
    {
        if (dataValueText == null) return;

        dataValueText.text = $"No data\n{unit}";
        dataValueText.fontStyle = FontStyles.Bold;
        dataValueText.color = new Color(1f, 1f, 1f, 0.85f);
    }

    // -----------------------------
    // Dataset selector visuals
    // -----------------------------
    private void CacheDatasetSelectorVisuals()
    {
        if (co2Button != null)
        {
            co2BtnImage = co2Button.GetComponent<Image>();
            co2BtnText = co2Button.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (gdpButton != null)
        {
            gdpBtnImage = gdpButton.GetComponent<Image>();
            gdpBtnText = gdpButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }
    }

    private void UpdateDatasetSelectorVisuals()
    {
        if (DataManager.Instance == null) return;

        bool isCO2 = datasetPanelEnabled && DataManager.Instance.currentDataset == DataManager.DatasetType.CO2_Emissions;
        bool isGDP = datasetPanelEnabled && DataManager.Instance.currentDataset == DataManager.DatasetType.GDP_PerCapita;

        Color inactiveBg = new Color(1f, 1f, 1f, selectorInactiveAlpha);
        Color inactiveText = new Color(1f, 1f, 1f, selectorInactiveTextAlpha);

        if (co2BtnImage != null)
            co2BtnImage.color = isCO2 ? co2Accent : inactiveBg;

        if (gdpBtnImage != null)
            gdpBtnImage.color = isGDP ? gdpAccent : inactiveBg;

        if (co2BtnText != null)
            co2BtnText.color = isCO2 ? Color.white : inactiveText;

        if (gdpBtnText != null)
            gdpBtnText.color = isGDP ? Color.white : inactiveText;

        if (co2Button != null)
            co2Button.transform.localScale = Vector3.one * (isCO2 ? selectorActiveScale : selectorInactiveScale);

        if (gdpButton != null)
            gdpButton.transform.localScale = Vector3.one * (isGDP ? selectorActiveScale : selectorInactiveScale);
    }

    private void UpdateDatasetDisplay()
    {
        if (DataManager.Instance == null) return;

        if (currentDatasetText != null)
        {
            if (!datasetPanelEnabled)
            {
                currentDatasetText.text = "Current: Off";
                return;
            }

            string datasetName = DataManager.Instance.currentDataset == DataManager.DatasetType.CO2_Emissions
                ? "CO2 Emissions"
                : "GDP Per Capita";

            currentDatasetText.text = $"Current: {datasetName}";
        }
    }
}
