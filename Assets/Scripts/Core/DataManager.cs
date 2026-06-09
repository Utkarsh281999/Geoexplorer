using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

public class DataManager : MonoBehaviour
{
    public static DataManager Instance { get; private set; }

    [Header("Data Sources (CSV TextAssets)")]
    public TextAsset co2DataCSV;
    public TextAsset gdpDataCSV;

    [Header("Current Dataset")]
    public DatasetType currentDataset = DatasetType.CO2_Emissions;

    // Case-insensitive dictionaries (fixes "idn" vs "IDN")
    private Dictionary<string, CountryData> co2Data = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, CountryData> gdpData = new(StringComparer.OrdinalIgnoreCase);

    // Name fallback indexes
    private Dictionary<string, CountryData> co2ByName = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, CountryData> gdpByName = new(StringComparer.OrdinalIgnoreCase);

    public enum DatasetType { CO2_Emissions, GDP_PerCapita }

    public event Action<DatasetType> OnDatasetChanged;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadAllData();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private string CleanCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return string.Empty;
        return code.Trim().ToUpperInvariant();
    }

    private string CleanName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        return name.Trim();
    }

    // ISO2 -> ISO3 converter (helps if markers give "US" but CSV uses "USA")
    private string Iso2ToIso3(string iso2)
    {
        iso2 = CleanCode(iso2);
        if (iso2.Length != 2) return string.Empty;

        // RegionInfo expects GB not UK
        if (iso2 == "UK") iso2 = "GB";

        try
        {
            var region = new RegionInfo(iso2);
            return CleanCode(region.ThreeLetterISORegionName);
        }
        catch
        {
            return string.Empty;
        }
    }

    public void LoadAllData()
    {
        Debug.Log("[DataManager] LoadAllData() started");

        // Load CO2
        if (co2DataCSV != null)
        {
            var parsed = CSVParser.ParseCountryData(co2DataCSV.text) ?? new Dictionary<string, CountryData>();

            // rebuild into clean, case-insensitive dict
            co2Data = new Dictionary<string, CountryData>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in parsed)
            {
                string key = CleanCode(kvp.Key);
                if (string.IsNullOrEmpty(key)) continue;
                co2Data[key] = kvp.Value;
            }

            Debug.Log($"[DataManager] CO2 CSV loaded: {co2Data.Count} countries");
        }
        else
        {
            Debug.LogError("[DataManager] co2DataCSV not assigned!");
            co2Data = new Dictionary<string, CountryData>(StringComparer.OrdinalIgnoreCase);
        }

        // Load GDP
        if (gdpDataCSV != null)
        {
            var parsed = CSVParser.ParseCountryData(gdpDataCSV.text) ?? new Dictionary<string, CountryData>();

            gdpData = new Dictionary<string, CountryData>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in parsed)
            {
                string key = CleanCode(kvp.Key);
                if (string.IsNullOrEmpty(key)) continue;
                gdpData[key] = kvp.Value;
            }

            Debug.Log($"[DataManager] GDP CSV loaded: {gdpData.Count} countries");
        }
        else
        {
            Debug.LogError("[DataManager] gdpDataCSV not assigned!");
            gdpData = new Dictionary<string, CountryData>(StringComparer.OrdinalIgnoreCase);
        }

        EnsureNormalized(co2Data);
        EnsureNormalized(gdpData);

        BuildNameIndex(co2Data, co2ByName, "CO2");
        BuildNameIndex(gdpData, gdpByName, "GDP");

        Debug.Log($"[DataManager] Final: {co2Data.Count} CO2 countries, {gdpData.Count} GDP countries");
    }

    private void BuildNameIndex(Dictionary<string, CountryData> src, Dictionary<string, CountryData> dest, string label)
    {
        dest.Clear();

        foreach (var kvp in src)
        {
            var d = kvp.Value;
            if (d == null) continue;

            string n = CleanName(d.countryName);
            if (string.IsNullOrEmpty(n)) continue;

            // keep first if duplicates
            if (!dest.ContainsKey(n))
                dest[n] = d;
        }

        Debug.Log($"[DataManager] {label} name index built: {dest.Count} names");
    }

    private void EnsureNormalized(Dictionary<string, CountryData> data)
    {
        if (data == null || data.Count == 0) return;

        float min = float.PositiveInfinity;
        float max = float.NegativeInfinity;

        foreach (var kvp in data)
        {
            float v = kvp.Value.value;
            min = Mathf.Min(min, v);
            max = Mathf.Max(max, v);
        }

        if (Mathf.Approximately(min, max))
        {
            foreach (var kvp in data)
                kvp.Value.normalizedValue = 0f;
            return;
        }

        // If normalized already sane, keep it
        bool looksValid = true;
        foreach (var kvp in data)
        {
            float n = kvp.Value.normalizedValue;
            if (n < -0.01f || n > 1.01f) { looksValid = false; break; }
        }
        if (looksValid) return;

        foreach (var kvp in data)
            kvp.Value.normalizedValue = Mathf.InverseLerp(min, max, kvp.Value.value);
    }

    // -----------------------------
    // Active dataset getters
    // -----------------------------
    public Dictionary<string, CountryData> GetActiveData()
        => currentDataset == DatasetType.CO2_Emissions ? co2Data : gdpData;

    public float GetCountryValue(string countryCode)
    {
        countryCode = CleanCode(countryCode);
        var active = GetActiveData();
        return active.TryGetValue(countryCode, out var d) ? d.value : 0f;
    }

    public float GetNormalizedValue(string countryCode)
    {
        countryCode = CleanCode(countryCode);
        var active = GetActiveData();
        return active.TryGetValue(countryCode, out var d) ? Mathf.Clamp01(d.normalizedValue) : 0f;
    }

    public CountryData GetCountryData(string countryCode)
    {
        countryCode = CleanCode(countryCode);
        var active = GetActiveData();
        return active.TryGetValue(countryCode, out var d) ? d : null;
    }

    // -----------------------------
    // Dataset-specific getters
    // -----------------------------
    public Dictionary<string, CountryData> GetCO2Data() => co2Data;
    public Dictionary<string, CountryData> GetGDPData() => gdpData;

    public CountryData GetCO2CountryData(string countryCode)
    {
        countryCode = CleanCode(countryCode);
        return co2Data.TryGetValue(countryCode, out var d) ? d : null;
    }

    public CountryData GetGDPCountryData(string countryCode)
    {
        countryCode = CleanCode(countryCode);
        return gdpData.TryGetValue(countryCode, out var d) ? d : null;
    }

    public CountryData GetCO2CountryDataSmart(string countryCode, string countryName)
    {
        string code = CleanCode(countryCode);
        if (!string.IsNullOrEmpty(code) && co2Data.TryGetValue(code, out var d1))
            return d1;

        string iso3 = Iso2ToIso3(code);
        if (!string.IsNullOrEmpty(iso3) && co2Data.TryGetValue(iso3, out var d2))
            return d2;

        string nameKey = CleanName(countryName);
        if (!string.IsNullOrEmpty(nameKey) && co2ByName.TryGetValue(nameKey, out var d3))
            return d3;

        return null;
    }

    public CountryData GetGDPCountryDataSmart(string countryCode, string countryName)
    {
        string code = CleanCode(countryCode);
        if (!string.IsNullOrEmpty(code) && gdpData.TryGetValue(code, out var d1))
            return d1;

        string iso3 = Iso2ToIso3(code);
        if (!string.IsNullOrEmpty(iso3) && gdpData.TryGetValue(iso3, out var d2))
            return d2;

        string nameKey = CleanName(countryName);
        if (!string.IsNullOrEmpty(nameKey) && gdpByName.TryGetValue(nameKey, out var d3))
            return d3;

        return null;
    }

    public void ToggleDataset()
    {
        var next = currentDataset == DatasetType.CO2_Emissions
            ? DatasetType.GDP_PerCapita
            : DatasetType.CO2_Emissions;

        SwitchDataset(next);
    }

    public void SwitchDataset(DatasetType newDataset)
    {
        currentDataset = newDataset;
        Debug.Log("[DataManager] Switched dataset to: " + currentDataset);

        OnDatasetChanged?.Invoke(currentDataset);
        CountryManager.Instance?.UpdateAllCountryVisuals();
    }
}

[Serializable]
public class CountryData
{
    public string countryCode;
    public string countryName;
    public float value;
    public float normalizedValue;

    public CountryData(string code, string name, float val, float normalized)
    {
        countryCode = code;
        countryName = name;
        value = val;
        normalizedValue = normalized;
    }
}
