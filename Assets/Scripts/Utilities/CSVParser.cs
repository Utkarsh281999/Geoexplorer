using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Utility class for parsing CSV data files
/// </summary>
public static class CSVParser
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    private static string CleanCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return string.Empty;
        return code.Trim().ToUpperInvariant();
    }

    private static string CleanName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return string.Empty;
        return name.Trim();
    }

    /// <summary>
    /// Parse CSV file containing country data
    /// Expected format: CountryCode,CountryName,Value
    /// </summary>
    public static Dictionary<string, CountryData> ParseCountryData(string csvText)
    {
        // ✅ Case-insensitive keys
        Dictionary<string, CountryData> dataDict = new Dictionary<string, CountryData>(StringComparer.OrdinalIgnoreCase);

        string[] lines = csvText.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

        if (lines.Length < 2)
        {
            Debug.LogError("CSV file has insufficient data");
            return dataDict;
        }

        float minValue = float.MaxValue;
        float maxValue = float.MinValue;

        List<(string code, string name, float value)> rows = new List<(string, string, float)>();

        // Skip header (line 0), parse data
        for (int i = 1; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (string.IsNullOrEmpty(line)) continue;

            // NOTE: simple split is OK for unquoted CSV
            string[] fields = line.Split(',');
            if (fields.Length < 3) continue;

            string countryCode = CleanCode(fields[0]);
            string countryName = CleanName(fields[1]);
            string valueStr = fields[2].Trim();

            if (string.IsNullOrEmpty(countryCode))
                continue;

            if (float.TryParse(valueStr, NumberStyles.Float, Invariant, out float value))
            {
                rows.Add((countryCode, countryName, value));
                minValue = Mathf.Min(minValue, value);
                maxValue = Mathf.Max(maxValue, value);
            }
        }

        if (rows.Count == 0)
        {
            Debug.LogWarning("CSV file contained no parseable rows.");
            return dataDict;
        }

        float range = maxValue - minValue;

        foreach (var row in rows)
        {
            float normalized = range > 0f ? (row.value - minValue) / range : 0f;

            CountryData data = new CountryData(row.code, row.name, row.value, normalized);

            // ✅ overwrite duplicates safely
            dataDict[row.code] = data;
        }

        return dataDict;
    }

    /// <summary>
    /// Parse GeoJSON-like coordinates (lon/lat pairs)
    /// </summary>
    public static List<Vector2> ParseCoordinates(string coordinateString)
    {
        List<Vector2> coordinates = new List<Vector2>();

        coordinateString = coordinateString.Replace("[", "").Replace("]", "");
        string[] pairs = coordinateString.Split(new[] { "," }, StringSplitOptions.RemoveEmptyEntries);

        for (int i = 0; i < pairs.Length - 1; i += 2)
        {
            string xStr = pairs[i].Trim();
            string yStr = pairs[i + 1].Trim();

            if (float.TryParse(xStr, NumberStyles.Float, Invariant, out float x) &&
                float.TryParse(yStr, NumberStyles.Float, Invariant, out float y))
            {
                coordinates.Add(new Vector2(x, y));
            }
        }

        return coordinates;
    }
}
