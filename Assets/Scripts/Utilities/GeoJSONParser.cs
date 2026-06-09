using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// GeoJSON parser for your custom.geo.json format (Polygon + MultiPolygon).
/// Extracts outer rings as Vector2(lon, lat).
/// </summary>
public static class GeoJSONParser
{
    public static Dictionary<string, CountryGeoData> ParseCountries(string geoJsonText)
    {
        Dictionary<string, CountryGeoData> countries = new Dictionary<string, CountryGeoData>();

        try
        {
            Debug.Log($"[GeoJSONParser] Parse started. GeoJSON size: {geoJsonText.Length} chars");

            int startIndex = geoJsonText.IndexOf("\"features\":[", StringComparison.Ordinal);
            if (startIndex == -1)
            {
                Debug.LogError("[GeoJSONParser] Could not find features array in GeoJSON");
                return countries;
            }

            int currentPos = geoJsonText.IndexOf("[{", startIndex, StringComparison.Ordinal);
            if (currentPos == -1)
            {
                Debug.LogError("[GeoJSONParser] Could not find feature array start");
                return countries;
            }

            currentPos += 1;
            Debug.Log($"[GeoJSONParser] Features array found at position {currentPos}");

            int featureCount = 0;

            while (currentPos < geoJsonText.Length)
            {
                int featureStart = geoJsonText.IndexOf("{\"type\":\"Feature\"", currentPos, StringComparison.Ordinal);
                if (featureStart == -1) break;

                int featureEnd = FindMatchingObjectEnd(geoJsonText, featureStart);
                if (featureEnd == -1) break;

                string featureJson = geoJsonText.Substring(featureStart, featureEnd - featureStart);
                CountryGeoData countryData = ParseFeature(featureJson);

                if (countryData != null && !string.IsNullOrEmpty(countryData.countryCode))
                {
                    countries[countryData.countryCode] = countryData;
                    featureCount++;
                }

                currentPos = featureEnd;
            }

            Debug.Log($"[GeoJSONParser] Loaded {featureCount} countries successfully. Dictionary has {countries.Count} entries");
        }
        catch (Exception e)
        {
            Debug.LogError($"[GeoJSONParser] CRITICAL ERROR: {e.Message}\n{e.StackTrace}");
        }

        Debug.Log($"[GeoJSONParser] Final result: {countries.Count} countries parsed");
        return countries;
    }

    private static int FindMatchingObjectEnd(string text, int objectStart)
    {
        int braceCount = 0;
        bool inString = false;

        for (int i = objectStart; i < text.Length; i++)
        {
            char c = text[i];

            if (c == '"' && (i == 0 || text[i - 1] != '\\'))
                inString = !inString;

            if (!inString)
            {
                if (c == '{') braceCount++;
                else if (c == '}') braceCount--;

                if (braceCount == 0)
                    return i + 1;
            }
        }

        return -1;
    }

    private static CountryGeoData ParseFeature(string featureJson)
    {
        try
        {
            CountryGeoData data = new CountryGeoData();

            // Properties
            int propsStart = featureJson.IndexOf("\"properties\":{", StringComparison.Ordinal);
            int propsEnd = featureJson.IndexOf("},\"geometry\":", StringComparison.Ordinal);

            if (propsStart != -1 && propsEnd != -1 && propsEnd > propsStart)
            {
                string propsJson = featureJson.Substring(propsStart + 14, propsEnd - propsStart - 14);

                data.countryCode = ExtractStringValue(propsJson, "adm0_a3");
            if (string.IsNullOrEmpty(data.countryCode) || data.countryCode == "-99"){
                 data.countryCode = ExtractStringValue(propsJson, "iso_a3");}
            if (string.IsNullOrEmpty(data.countryCode) || data.countryCode == "-99"){
                 data.countryCode = ExtractStringValue(propsJson, "sov_a3");}
            if (string.IsNullOrEmpty(data.countryCode) || data.countryCode == "-99"){
                data.countryCode = ExtractStringValue(propsJson, "adm0_iso");}
            if (string.IsNullOrEmpty(data.countryCode) || data.countryCode == "-99"){
                data.countryCode = ExtractStringValue(propsJson, "iso_a2");}

            // normalize
            if (!string.IsNullOrEmpty(data.countryCode)){
                 data.countryCode = data.countryCode.Trim().ToUpperInvariant();}


                data.countryName = ExtractStringValue(propsJson, "name");
                if (string.IsNullOrEmpty(data.countryName))
                    data.countryName = ExtractStringValue(propsJson, "admin");

                string popStr = ExtractStringValue(propsJson, "pop_est");
                if (!string.IsNullOrEmpty(popStr))
                    float.TryParse(popStr, NumberStyles.Float, CultureInfo.InvariantCulture, out data.population);

                string gdpStr = ExtractStringValue(propsJson, "gdp_md");
                if (!string.IsNullOrEmpty(gdpStr))
                    float.TryParse(gdpStr, NumberStyles.Float, CultureInfo.InvariantCulture, out data.gdpMillions);
            }

            // Geometry (take substring for geometry object only)
            int geoStart = featureJson.IndexOf("\"geometry\":{", StringComparison.Ordinal);
            if (geoStart != -1)
            {
                string geomJson = featureJson.Substring(geoStart);

                // Extract rings from Polygon or MultiPolygon
                data.polygons = ExtractCoordinates(geomJson);
            }

            return data;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GeoJSONParser] Failed to parse feature: {e.Message}");
            return null;
        }
    }

    /// <summary>
    /// Extracts outer rings from geometry.
    /// - Polygon: coordinates = [ [ [lon,lat], ... ] , (holes...) ]
    /// - MultiPolygon: coordinates = [ [ [ [lon,lat], ... ] , (holes...) ] , ... ]
    /// We take ONLY the outer ring (ring 0) of each polygon.
    /// </summary>
    private static List<Vector2[]> ExtractCoordinates(string geometryJson)
    {
        List<Vector2[]> polygons = new List<Vector2[]>();

        int typeIdx = geometryJson.IndexOf("\"type\":\"", StringComparison.Ordinal);
        if (typeIdx == -1) return polygons;
        int typeStart = typeIdx + 8;
        int typeEnd = geometryJson.IndexOf("\"", typeStart, StringComparison.Ordinal);
        if (typeEnd == -1) return polygons;

        string geomType = geometryJson.Substring(typeStart, typeEnd - typeStart);

        int coordKey = geometryJson.IndexOf("\"coordinates\":", StringComparison.Ordinal);
        if (coordKey == -1) return polygons;

        int arrayStart = geometryJson.IndexOf("[", coordKey, StringComparison.Ordinal);
        if (arrayStart == -1) return polygons;

        int arrayEnd = FindMatchingBracketEnd(geometryJson, arrayStart);
        if (arrayEnd == -1) return polygons;

        string coords = geometryJson.Substring(arrayStart, arrayEnd - arrayStart + 1);

        try
        {
            if (geomType == "Polygon")
            {
                // coords = [ rings ]
                // take ring0
                string ring0 = ExtractNthArray(coords, 0);           // ring array: [ [lon,lat], ... ]
                if (!string.IsNullOrEmpty(ring0))
                {
                    Vector2[] pts = ParseRingLonLat(ring0);
                    if (pts != null && pts.Length >= 3)
                        polygons.Add(pts);
                }
            }
            else if (geomType == "MultiPolygon")
            {
                // coords = [ polygons ]
                int polyIndex = 0;
                while (true)
                {
                    string poly = ExtractNthArray(coords, polyIndex); // polygon array: [ rings ]
                    if (string.IsNullOrEmpty(poly)) break;

                    string ring0 = ExtractNthArray(poly, 0);
                    if (!string.IsNullOrEmpty(ring0))
                    {
                        Vector2[] pts = ParseRingLonLat(ring0);
                        if (pts != null && pts.Length >= 3)
                            polygons.Add(pts);
                    }

                    polyIndex++;
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[GeoJSONParser] ExtractCoordinates parse error: {e.Message}");
        }

        return polygons;
    }

    /// <summary>
    /// Finds the matching closing bracket ']' for an array that starts at openIndex.
    /// Respects strings.
    /// </summary>
    private static int FindMatchingBracketEnd(string text, int openIndex)
    {
        int depth = 0;
        bool inString = false;

        for (int i = openIndex; i < text.Length; i++)
        {
            char c = text[i];

            if (c == '"' && (i == 0 || text[i - 1] != '\\'))
                inString = !inString;

            if (inString) continue;

            if (c == '[') depth++;
            else if (c == ']')
            {
                depth--;
                if (depth == 0) return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Returns the Nth direct child array string of a top-level array string.
    /// Example: ExtractNthArray("[[a],[b]]", 0) -> "[a]"
    /// Works by scanning only at depth=1.
    /// </summary>
    private static string ExtractNthArray(string arrayText, int index)
    {
        if (string.IsNullOrEmpty(arrayText)) return null;
        int len = arrayText.Length;
        if (len < 2 || arrayText[0] != '[') return null;

        int depth = 0;
        bool inString = false;
        int found = -1;
        int start = -1;

        for (int i = 0; i < len; i++)
        {
            char c = arrayText[i];

            if (c == '"' && (i == 0 || arrayText[i - 1] != '\\'))
                inString = !inString;

            if (inString) continue;

            if (c == '[')
            {
                depth++;
                // direct child array begins when we enter depth==2 (inside top-level)
                if (depth == 2)
                {
                    found++;
                    if (found == index)
                        start = i;
                }
            }
            else if (c == ']')
            {
                if (depth == 2 && found == index && start != -1)
                {
                    // end of that child array
                    return arrayText.Substring(start, i - start + 1);
                }
                depth--;
            }
        }

        return null;
    }

    /// <summary>
    /// Parses a ring array of points: [ [lon,lat], [lon,lat], ... ]
    /// Returns Vector2(lon, lat).
    /// </summary>
    private static Vector2[] ParseRingLonLat(string ringArrayText)
    {
        if (string.IsNullOrEmpty(ringArrayText)) return null;

        List<Vector2> pts = new List<Vector2>();

        int i = 0;
        int len = ringArrayText.Length;

        while (i < len)
        {
            int ptStart = ringArrayText.IndexOf('[', i);
            if (ptStart == -1) break;

            int ptEnd = ringArrayText.IndexOf(']', ptStart + 1);
            if (ptEnd == -1) break;

            string pair = ringArrayText.Substring(ptStart + 1, ptEnd - ptStart - 1);
            // pair like: "lon,lat" (may have spaces)
            int comma = pair.IndexOf(',');
            if (comma != -1)
            {
                string lonStr = pair.Substring(0, comma).Trim();
                string latStr = pair.Substring(comma + 1).Trim();

                if (float.TryParse(lonStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float lon) &&
                    float.TryParse(latStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float lat))
                {
                    pts.Add(new Vector2(lon, lat));
                }
            }

            i = ptEnd + 1;
        }

        // Remove closing duplicate if last == first
        if (pts.Count > 2 && Vector2.Distance(pts[0], pts[^1]) < 1e-7f)
            pts.RemoveAt(pts.Count - 1);

        return pts.ToArray();
    }

    private static string ExtractStringValue(string json, string key)
    {
        string searchPattern = $"\"{key}\":";
        int keyIndex = json.IndexOf(searchPattern, StringComparison.Ordinal);

        if (keyIndex == -1) return null;

        int valueStart = keyIndex + searchPattern.Length;

        while (valueStart < json.Length && char.IsWhiteSpace(json[valueStart]))
            valueStart++;

        if (valueStart >= json.Length) return null;

        if (json[valueStart] == '"')
        {
            valueStart++;
            int valueEnd = json.IndexOf('"', valueStart);
            if (valueEnd == -1) return null;
            return json.Substring(valueStart, valueEnd - valueStart);
        }
        else
        {
            int valueEnd = valueStart;
            while (valueEnd < json.Length &&
                   (char.IsDigit(json[valueEnd]) || json[valueEnd] == '.' || json[valueEnd] == '-'))
            {
                valueEnd++;
            }
            return json.Substring(valueStart, valueEnd - valueStart);
        }
    }

    /// <summary>
    /// Convert lat/long to 3D sphere coordinates
    /// </summary>
    public static Vector3 LatLongToSphere(float latitude, float longitude, float radius)
    {
        float lat = latitude * Mathf.Deg2Rad;
        float lon = longitude * Mathf.Deg2Rad;

        float x = radius * Mathf.Cos(lat) * Mathf.Cos(lon);
        float y = radius * Mathf.Sin(lat);
        float z = radius * Mathf.Cos(lat) * Mathf.Sin(lon);

        return new Vector3(x, y, z);
    }

    /// <summary>
    /// Convert border array (Vector2(lon,lat)) to sphere coordinates
    /// </summary>
    public static Vector3[] ConvertBorderToSphere(Vector2[] lonLatPoints, float radius)
    {
        Vector3[] spherePoints = new Vector3[lonLatPoints.Length];

        for (int i = 0; i < lonLatPoints.Length; i++)
        {
            // Vector2 is (lon,lat)
            spherePoints[i] = LatLongToSphere(lonLatPoints[i].y, lonLatPoints[i].x, radius);
        }

        return spherePoints;
    }

    /// <summary>
    /// Simplify polygon to reduce vertex count (keeps order; simple stride sampling).
    /// </summary>
    public static Vector2[] SimplifyPolygon(Vector2[] points, int targetCount)
    {
        if (points == null) return points;
        if (points.Length <= targetCount) return points;
        if (targetCount < 3) return points;

        List<Vector2> simplified = new List<Vector2>(targetCount);

        int step = Mathf.Max(1, points.Length / targetCount);

        simplified.Add(points[0]);

        for (int i = step; i < points.Length - 1; i += step)
            simplified.Add(points[i]);

        // Ensure we keep last point, but avoid duplicates
        if (Vector2.Distance(simplified[^1], points[^1]) > 1e-7f)
            simplified.Add(points[^1]);

        // If simplification got too aggressive, ensure at least 3 points
        while (simplified.Count < 3 && simplified.Count < points.Length)
            simplified.Add(points[simplified.Count]);

        return simplified.ToArray();
    }
}

/// <summary>
/// Data structure for country geographic information
/// </summary>
[Serializable]
public class CountryGeoData
{
    public string countryCode;
    public string countryName;
    public float population;
    public float gdpMillions;
    public List<Vector2[]> polygons = new List<Vector2[]>();
}

[Serializable]
public class GeoJSONRoot
{
    public List<object> features;
}
