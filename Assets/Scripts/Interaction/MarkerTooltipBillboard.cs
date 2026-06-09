using TMPro;
using UnityEngine;

public class MarkerTooltipBillboard : MonoBehaviour
{
    [Header("Assign")]
    public TMP_Text tooltipText;          // Drag TooltipText (TMP) here
    public Transform tooltipRoot;         // Optional: set to TooltipText transform (auto if null)

    [Header("Layout")]
    public Vector3 localOffset = new Vector3(0f, 0.15f, 0f);

    [Header("Distance readability (clamped)")]
    public bool scaleWithDistance = true;
    public float scalePerMeter = 0.02f;
    public float minScale = 0.02f;
    public float maxScale = 0.08f;

    [Header("Colors")]
    public Color hoverColor = Color.white;
    public Color selectedColor = Color.yellow;

    private Camera cam;
    private bool hovered;
    private bool selected;
    private string titleLine = "";
    private string dataLine = "";

    void Awake()
    {
        if (tooltipText == null)
            tooltipText = GetComponentInChildren<TMP_Text>(true);

        if (tooltipRoot == null && tooltipText != null)
            tooltipRoot = tooltipText.transform;

        cam = Camera.main;
        if (cam == null) cam = FindFirstObjectByType<Camera>(); // XR-safe fallback

        HideAll();
    }

    void LateUpdate()
    {
        if (tooltipRoot == null || (!hovered && !selected))
            return;

        if (cam == null)
        {
            cam = Camera.main;
            if (cam == null) cam = FindFirstObjectByType<Camera>();
            if (cam == null) return;
        }

        // Position above marker (local)
        tooltipRoot.localPosition = localOffset;

        // Billboard TO the camera (this was reversed before)
        Vector3 toCam = cam.transform.position - tooltipRoot.position;
        if (toCam.sqrMagnitude > 0.0001f)
            tooltipRoot.rotation = Quaternion.LookRotation(toCam.normalized, Vector3.up);

        // Keep readable with distance (clamped)
        if (scaleWithDistance)
        {
            float d = Vector3.Distance(cam.transform.position, tooltipRoot.position);
            float s = Mathf.Clamp(d * scalePerMeter, minScale, maxScale);
            tooltipRoot.localScale = Vector3.one * s;
        }
    }

    // ----- Public API -----
    public void SetCountry(string countryName, string countryCode)
    {
        titleLine = string.IsNullOrEmpty(countryName) ? countryCode : countryName;
        RefreshText();
    }

    public void SetDataLine(string line)
    {
        dataLine = line ?? "";
        RefreshText();
    }

    public void ShowHover()
    {
        hovered = true;
        if (tooltipText != null)
            tooltipText.color = selected ? selectedColor : hoverColor;

        RefreshText();
        SetVisible(true);
    }

    public void HideHover()
    {
        hovered = false;
        if (!selected) SetVisible(false);
        else RefreshText();
    }

    public void SetSelected(bool isSelected)
    {
        selected = isSelected;
        if (tooltipText != null)
            tooltipText.color = selected ? selectedColor : hoverColor;

        if (selected)
        {
            RefreshText();
            SetVisible(true);
        }
        else
        {
            if (!hovered) SetVisible(false);
            else RefreshText();
        }
    }

    // ----- Internals -----
    void RefreshText()
    {
        if (tooltipText == null) return;

        if (selected)
        {
            tooltipText.text = !string.IsNullOrEmpty(dataLine)
                ? $"{titleLine}\n{dataLine}"
                : titleLine;
        }
        else
        {
            tooltipText.text = titleLine;
        }
    }

    void SetVisible(bool on)
    {
        if (tooltipRoot != null)
            tooltipRoot.gameObject.SetActive(on);
    }

    void HideAll()
    {
        hovered = false;
        selected = false;
        SetVisible(false);
    }
}
