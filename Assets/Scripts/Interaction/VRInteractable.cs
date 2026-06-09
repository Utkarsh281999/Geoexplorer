using UnityEngine;

public class VRInteractable : MonoBehaviour
{
    [Header("Country Info")]
    public string countryCode;
    public string countryName;

    private MarkerTooltipBillboard tooltip;

    void Awake()
    {
        tooltip = GetComponent<MarkerTooltipBillboard>();
        if (tooltip == null)
            tooltip = GetComponentInChildren<MarkerTooltipBillboard>(true);

        tooltip?.SetCountry(countryName, countryCode);
    }

    public void SetCountryInfo(string name, string code)
    {
        countryName = name;
        countryCode = code;

        tooltip?.SetCountry(countryName, countryCode);
    }

    public void OnHoverEnter()
    {
        tooltip?.SetCountry(countryName, countryCode);

        if (!string.IsNullOrEmpty(countryCode))
            CountryManager.Instance?.HoverCountry(countryCode, true);

        // ✅ CHANGED: hover shows ACTIVE dataset (GDP if GDP selected)
        UIController.Instance?.ShowCountryInfoHoverActive(countryCode, countryName);

        tooltip?.ShowHover();
    }

    public void OnHoverExit()
    {
        if (!string.IsNullOrEmpty(countryCode))
            CountryManager.Instance?.HoverCountry(countryCode, false);

        UIController.Instance?.HideCountryInfo();
        tooltip?.HideHover();
    }

    public void OnSelect()
    {
        tooltip?.SetCountry(countryName, countryCode);

        if (!string.IsNullOrEmpty(countryCode))
            CountryManager.Instance?.SelectCountry(countryCode);

        tooltip?.SetSelected(true);
    }

    public void SetSelected(bool isSelected)
    {
        tooltip?.SetSelected(isSelected);
    }
}
