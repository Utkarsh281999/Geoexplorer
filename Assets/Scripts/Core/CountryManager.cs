using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class CountryManager : MonoBehaviour
{
    public static CountryManager Instance { get; private set; }

    [Header("References")]
    public GameObject countryPrefab;

    [Tooltip("Set this to Earth/Markers for marker mode OR Earth/Countries for mesh mode. NOT any Canvas.")]
    public Transform earthParent;

    [Header("Marker Mode (Safe for submission)")]
    public bool markersOnly = true;

    [Tooltip("Prefab for markers (Sphere + Collider + Rigidbody Kinematic + XRSimpleInteractable + VRInteractable).")]
    public GameObject markerPrefab;

    [Tooltip("Scale of markers in LOCAL units.")]
    public float markerScale = 0.05f;

    [Tooltip("Longitude offset to match your Earth texture orientation. Try -90, 0, +90, 180.")]
    public float markerLongitudeOffsetDeg = -90f;
    [Header("Marker Alignment (lon/lat fix)")]
    public bool flipLongitude = true;   // common: GeoJSON lon needs flipping
    public bool flipLatitude = false;   // usually false


    [Header("Earth Radius")]

    [Tooltip("If enabled, earthRadius will be auto-computed from the Earth mesh and adjusted to earthParent local space.")]
    public bool autoComputeEarthRadius = true;

    [Tooltip("Assign the transform that has the Earth MeshFilter (the sphere mesh). Usually the Earth GameObject.")]
    public Transform earthSurfaceTransform;

    [Tooltip("Fallback radius in earthParent LOCAL space if autoComputeEarthRadius fails.")]
    public float earthRadius = 2.5f;

    [Tooltip("Push objects slightly above the Earth surface to avoid z-fighting/occlusion (WORLD units if autoComputeEarthRadius is enabled).")]
    public float surfaceOffset = 0.02f;

    public int maxVerticesPerCountry = 50;

    [Header("GeoJSON Data")]
    public TextAsset countryBordersGeoJSON;

    [Header("Visual Settings")]
    public Gradient dataGradient;
    public Material defaultMaterial;
    public Material highlightMaterial;

    [Header("Triangulation Robustness")]
    public float minProjectedArea = 1e-7f;
    public float pointMergeEpsilon = 1e-6f;
    public float collinearEpsilon = 1e-10f;

    [Tooltip("If true, logs a single warning per country code that fails (reduces spam).")]
    public bool logFailuresOnce = true;

    private readonly Dictionary<string, GameObject> countryObjects = new();
    private readonly HashSet<string> loggedCodes = new();

    private GameObject currentlySelectedCountry;
    private GameObject currentlyHoveredCountry;
    private string selectedCode = null;


    private XRInteractionManager xrInteractionManager;

    // Cached local-space offset (so you can keep specifying surfaceOffset in world units if autoComputeEarthRadius is on)
    private float surfaceOffsetLocal = 0.02f;

    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        xrInteractionManager = FindFirstObjectByType<XRInteractionManager>();
        if (xrInteractionManager == null)
            Debug.LogWarning("CountryManager: XRInteractionManager not found in scene.");
    }

    void Start()
    {
        if (earthParent == null)
        {
            Debug.LogError("CountryManager: earthParent is NOT assigned (set it to Earth/Markers for marker mode).");
            return;
        }

        if (earthParent.name.ToLower().Contains("canvas"))
        {
            Debug.LogError($"CountryManager: earthParent is set to '{earthParent.name}' (a Canvas). " +
                           "Set earthParent to Earth/Markers or Earth/Countries.");
            return;
        }

        if (countryBordersGeoJSON == null)
        {
            Debug.LogError("CountryManager: countryBordersGeoJSON not assigned!");
            return;
        }

        // Mode-specific required refs
        if (markersOnly)
        {
            if (markerPrefab == null)
            {
                Debug.LogError("CountryManager: markersOnly is ON but markerPrefab is NOT assigned.");
                return;
            }
            if (earthSurfaceTransform == null)
            {
                Debug.LogError("CountryManager: markersOnly is ON but earthSurfaceTransform is NOT assigned (set it to Earth).");
                return;
            }
        }
        else
        {
            if (countryPrefab == null)
            {
                Debug.LogError("CountryManager: markersOnly is OFF but countryPrefab is NOT assigned.");
                return;
            }
        }

        if (autoComputeEarthRadius)
            TryAutoComputeEarthRadiusAndOffsets();
        else
            surfaceOffsetLocal = surfaceOffset; // treat as local

        // Clear old spawned objects under earthParent so Play doesn't duplicate
        ClearSpawnedChildren();

        if (markersOnly)
        {
            LoadCountryMarkersFromGeoJSON_TransformSafe_ScaleCorrect();
        }
        else
        {
            LoadCountriesFromGeoJSON();
            UpdateAllCountryVisuals();
        }
    }

    void ClearSpawnedChildren()
    {
        countryObjects.Clear();
        currentlySelectedCountry = null;
        currentlyHoveredCountry = null;

        for (int i = earthParent.childCount - 1; i >= 0; i--)
            Destroy(earthParent.GetChild(i).gameObject);
    }

    void TryAutoComputeEarthRadiusAndOffsets()
    {
        if (earthSurfaceTransform == null)
        {
            Debug.LogWarning("CountryManager: autoComputeEarthRadius is ON but earthSurfaceTransform is not assigned. Using inspector earthRadius.");
            surfaceOffsetLocal = surfaceOffset; // treat as local
            return;
        }

        var mf = earthSurfaceTransform.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null)
        {
            Debug.LogWarning("CountryManager: Could not find MeshFilter/sharedMesh under earthSurfaceTransform. Using inspector earthRadius.");
            surfaceOffsetLocal = surfaceOffset;
            return;
        }

        Vector3 ext = mf.sharedMesh.bounds.extents;
        float meshLocalRadius = Mathf.Max(ext.x, ext.y, ext.z);

        Vector3 earthLossy = earthSurfaceTransform.lossyScale;
        float earthScaleMax = Mathf.Max(earthLossy.x, earthLossy.y, earthLossy.z);
        float earthWorldRadius = meshLocalRadius * earthScaleMax;

        Vector3 parentLossy = earthParent.lossyScale;
        float parentScaleMax = Mathf.Max(parentLossy.x, parentLossy.y, parentLossy.z);
        if (parentScaleMax <= 1e-6f)
        {
            Debug.LogWarning("CountryManager: earthParent scale is near zero; cannot compute local radius reliably. Using inspector earthRadius.");
            surfaceOffsetLocal = surfaceOffset;
            return;
        }

        earthRadius = earthWorldRadius / parentScaleMax;
        surfaceOffsetLocal = surfaceOffset / parentScaleMax;

        Debug.Log($"CountryManager: Auto-computed earthRadius (LOCAL)={earthRadius:F4}, surfaceOffsetLocal={surfaceOffsetLocal:F4}");
    }

    // -------------------- MARKER MODE (TRANSFORM-SAFE + SCALE-CORRECT) --------------------
    void LoadCountryMarkersFromGeoJSON_TransformSafe_ScaleCorrect()
    {
        var countries = GeoJSONParser.ParseCountries(countryBordersGeoJSON.text);

        float offsetToUse = autoComputeEarthRadius ? surfaceOffsetLocal : surfaceOffset;

        // CRITICAL: convert radius from earthParent-local -> earthSurfaceTransform-local
        float parentScaleMax = Mathf.Max(earthParent.lossyScale.x, earthParent.lossyScale.y, earthParent.lossyScale.z);
        float earthScaleMax  = Mathf.Max(earthSurfaceTransform.lossyScale.x, earthSurfaceTransform.lossyScale.y, earthSurfaceTransform.lossyScale.z);

        if (earthScaleMax <= 1e-6f)
        {
            Debug.LogError("CountryManager: earthSurfaceTransform scale invalid/zero.");
            return;
        }

        int created = 0;
        int failed = 0;

        foreach (var kvp in countries)
        {
            string code = kvp.Key;
            CountryGeoData geo = kvp.Value;

            if (geo.polygons == null || geo.polygons.Count == 0)
                continue;

            Vector2[] border = PickBestPolygon(geo.polygons);
            if (border == null || border.Length < 3)
            {
                FailOnce(code, $"No valid polygon points for marker (len={border?.Length ?? 0})");
                failed++;
                continue;
            }

            // centroid (lon, lat)
            Vector2 centroid = GetMarkerPointLonLat(border);

            // apply lon/lat alignment fix
            float lon = (flipLongitude ? -centroid.x : centroid.x) + markerLongitudeOffsetDeg;
            float lat = (flipLatitude ? -centroid.y : centroid.y);

            // unit direction from lat/lon
            Vector3 dir = LatLonToDir(lat, lon);

            // radius in parent-local space (your inspector value)
            float rParentLocal = earthRadius + offsetToUse;

            // convert to earth-local radius so TransformPoint uses correct unit length
            float rEarthLocal = rParentLocal * (parentScaleMax / earthScaleMax);

            // earth-local position -> world -> parent-local
            Vector3 earthLocalPos = dir * rEarthLocal;
            Vector3 worldPos = earthSurfaceTransform.TransformPoint(earthLocalPos);
            Vector3 parentLocalPos = earthParent.InverseTransformPoint(worldPos);

            // Spawn
            GameObject go = Instantiate(markerPrefab, earthParent);
            go.name = $"Marker_{code}";
            go.transform.localPosition = parentLocalPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one * markerScale;

            // Face outward
            go.transform.up = parentLocalPos.normalized;

            // Metadata (FIXED: single source of truth)
            var meta = go.GetComponent<VRInteractable>() ?? go.AddComponent<VRInteractable>();
            meta.SetCountryInfo(geo.countryName, code);

            // Collider + RB
            var col = go.GetComponent<Collider>() ?? go.AddComponent<SphereCollider>();
            var rb = go.GetComponent<Rigidbody>() ?? go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            // XR Interactable wiring (handlers / "holders")
            var xr = go.GetComponent<XRSimpleInteractable>() ?? go.AddComponent<XRSimpleInteractable>();
            xr.enabled = true;

            if (xrInteractionManager != null)
                xr.interactionManager = xrInteractionManager;

            xr.colliders.Clear();
            xr.colliders.Add(col);

            xr.hoverEntered.RemoveAllListeners();
            xr.hoverExited.RemoveAllListeners();
            xr.selectEntered.RemoveAllListeners();

            xr.hoverEntered.AddListener(_ => meta.OnHoverEnter());
            xr.hoverExited.AddListener(_ => meta.OnHoverExit());
            xr.selectEntered.AddListener(_ => meta.OnSelect());

            countryObjects[code] = go;
            created++;
        }

        Debug.Log($"CountryManager(markersOnly): Created {created} markers. Failed={failed}. parentScaleMax={parentScaleMax:F3}, earthScaleMax={earthScaleMax:F3}");
    }

    static Vector3 LatLonToDir(float latDeg, float lonDeg)
    {
        float lat = latDeg * Mathf.Deg2Rad;
        float lon = lonDeg * Mathf.Deg2Rad;

        float x = Mathf.Cos(lat) * Mathf.Cos(lon);
        float y = Mathf.Sin(lat);
        float z = Mathf.Cos(lat) * Mathf.Sin(lon);

        return new Vector3(x, y, z).normalized;
    }

    Vector2 AverageCentroid(Vector2[] lonLat)
    {
        float lonSum = 0f, latSum = 0f;
        for (int i = 0; i < lonLat.Length; i++)
        {
            lonSum += lonLat[i].x;
            latSum += lonLat[i].y;
        }
        return new Vector2(lonSum / lonLat.Length, latSum / lonLat.Length);
    }

    Vector2 GetMarkerPointLonLat(Vector2[] polyLonLat)
    {
        // 1) Best guess: proper polygon centroid (area-weighted)
        Vector2 c = PolygonCentroid(polyLonLat);

        // 2) If centroid is not inside (common for concave / islands), fall back
        if (!PointInPolygon(c, polyLonLat))
        {
            // bounding-box center often works better than centroid for long shapes
            Vector2 bb = BoundsCenter(polyLonLat);
            if (PointInPolygon(bb, polyLonLat))
                return bb;

            // last resort: pick a vertex closest to bbox center (guaranteed on the border)
            int best = 0;
            float bestD = float.PositiveInfinity;
            for (int i = 0; i < polyLonLat.Length; i++)
            {
                float d = (polyLonLat[i] - bb).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            return polyLonLat[best];
        }

        return c;
    }

    // Shoelace centroid on lon/lat polygon (treat as planar for marker placement)
    Vector2 PolygonCentroid(Vector2[] p)
    {
        // Fallback if polygon is weird
        if (p == null || p.Length < 3) return Vector2.zero;

        double a = 0.0;
        double cx = 0.0;
        double cy = 0.0;

        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
        {
            double x0 = p[j].x, y0 = p[j].y;
            double x1 = p[i].x, y1 = p[i].y;
            double cross = x0 * y1 - x1 * y0;

            a += cross;
            cx += (x0 + x1) * cross;
            cy += (y0 + y1) * cross;
        }

        a *= 0.5;
        if (System.Math.Abs(a) < 1e-12)
        {
            // Degenerate polygon → use average as fallback
            return AverageCentroid(p);
        }

        cx /= (6.0 * a);
        cy /= (6.0 * a);
        return new Vector2((float)cx, (float)cy);
    }

    Vector2 BoundsCenter(Vector2[] p)
    {
        float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
        float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;

        for (int i = 0; i < p.Length; i++)
        {
            if (p[i].x < minX) minX = p[i].x;
            if (p[i].x > maxX) maxX = p[i].x;
            if (p[i].y < minY) minY = p[i].y;
            if (p[i].y > maxY) maxY = p[i].y;
        }

        return new Vector2((minX + maxX) * 0.5f, (minY + maxY) * 0.5f);
    }

    // Ray-casting point-in-polygon test (lon/lat plane)
    bool PointInPolygon(Vector2 pt, Vector2[] poly)
    {
        bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[j];
            Vector2 b = poly[i];

            bool intersect = ((a.y > pt.y) != (b.y > pt.y)) &&
                             (pt.x < (b.x - a.x) * (pt.y - a.y) / (b.y - a.y + 1e-12f) + a.x);
            if (intersect) inside = !inside;
        }
        return inside;
    }

    // -------------------- MESH MODE (YOUR ORIGINAL) --------------------
    void LoadCountriesFromGeoJSON()
    {
        var countries = GeoJSONParser.ParseCountries(countryBordersGeoJSON.text);

        int created = 0;
        int failed = 0;

        foreach (var kvp in countries)
        {
            string code = kvp.Key;
            CountryGeoData geo = kvp.Value;

            if (geo.polygons == null || geo.polygons.Count == 0)
                continue;

            Vector2[] border = PickBestPolygon(geo.polygons);
            if (border == null || border.Length < 3)
            {
                FailOnce(code, $"No valid polygon points (len={border?.Length ?? 0})");
                failed++;
                continue;
            }

            if (border.Length > maxVerticesPerCountry)
            {
                var simplified = GeoJSONParser.SimplifyPolygon(border, maxVerticesPerCountry);
                if (simplified != null && simplified.Length >= 3)
                    border = simplified;
            }

            float offsetToUse = autoComputeEarthRadius ? surfaceOffsetLocal : surfaceOffset;
            Vector3[] spherePoints = GeoJSONParser.ConvertBorderToSphere(border, earthRadius + offsetToUse);

            if (CreateCountryMesh(code, geo.countryName, spherePoints, border))
                created++;
            else
                failed++;
        }

        Debug.Log($"CountryManager: Created {created} countries. Failed={failed}.");
    }

    Vector2[] PickBestPolygon(List<Vector2[]> polygons)
    {
        if (polygons == null || polygons.Count == 0) return null;

        Vector2[] best = null;
        double bestAbsArea = double.NegativeInfinity;

        foreach (var p in polygons)
        {
            if (p == null || p.Length < 3) continue;

            double a = 0.0;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
                a += (double)p[j].x * p[i].y - (double)p[i].x * p[j].y;

            double absA = System.Math.Abs(a) * 0.5;
            if (absA > bestAbsArea)
            {
                bestAbsArea = absA;
                best = p;
            }
        }

        return best;
    }

    // -------------------- FIXED MESH CREATION --------------------
    bool CreateCountryMesh(string code, string name, Vector3[] verts3D, Vector2[] lonLat)
    {
        if (verts3D == null || verts3D.Length < 3)
        {
            FailOnce(code, $"verts3D too small ({verts3D?.Length ?? 0})");
            return false;
        }

        if (countryObjects.TryGetValue(code, out var existing) && existing != null)
            return true;

        Vector2[] pts2D = ProjectToTangentPlane(verts3D);
        if (pts2D == null || pts2D.Length < 3)
        {
            FailOnce(code, $"pts2D too small ({pts2D?.Length ?? 0})");
            return false;
        }

        // Keep mapping while cleaning
        List<int> idx = new List<int>(pts2D.Length);
        for (int i = 0; i < pts2D.Length; i++) idx.Add(i);

        RemoveNearDuplicatePointsInPlace(pts2D, idx, pointMergeEpsilon);
        RemoveCollinearPointsInPlace(pts2D, idx, collinearEpsilon);

        if (idx.Count < 3)
        {
            FailOnce(code, $"too few points after cleanup ({idx.Count})");
            return false;
        }

        float areaAbs = Mathf.Abs(SignedAreaFromIndices(pts2D, idx));
        if (areaAbs < minProjectedArea)
        {
            FailOnce(code, $"degenerate projected area {areaAbs:E2} (pts={idx.Count})");
            return false;
        }

        int[] trisOriginal = TriangulateEarClipping(pts2D, idx);
        if (trisOriginal == null || trisOriginal.Length < 3)
        {
            FailOnce(code, $"Triangulation failed (pts={idx.Count}, verts3D={verts3D.Length})");
            return false;
        }

        // Build compact vertex list that matches the cleaned polygon order
        Dictionary<int, int> remap = new Dictionary<int, int>(idx.Count);
        Vector3[] compactVerts = new Vector3[idx.Count];

        for (int i = 0; i < idx.Count; i++)
        {
            remap[idx[i]] = i;
            compactVerts[i] = verts3D[idx[i]];
        }

        // Remap triangle indices
        int[] tris = new int[trisOriginal.Length];
        for (int i = 0; i < trisOriginal.Length; i++)
            tris[i] = remap[trisOriginal[i]];

        // Instantiate + Mesh
        GameObject go = Instantiate(countryPrefab, earthParent);
        go.name = $"Country_{code}";
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        var mf = go.GetComponent<MeshFilter>() ?? go.AddComponent<MeshFilter>();
        var mr = go.GetComponent<MeshRenderer>() ?? go.AddComponent<MeshRenderer>();

        Mesh mesh = new Mesh { name = $"Mesh_{code}" };
        mesh.vertices = compactVerts;
        mesh.triangles = tris;

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EnsureOutwardFacing(mesh);

        mf.sharedMesh = mesh;

        if (defaultMaterial != null)
            mr.sharedMaterial = defaultMaterial;

        // Collider
        var oldCol = go.GetComponent<MeshCollider>();
        if (oldCol != null) Destroy(oldCol);

        var col = go.AddComponent<MeshCollider>();
        col.sharedMesh = mesh;
        col.convex = false;

        // Rigidbody
        var rb = go.GetComponent<Rigidbody>() ?? go.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        // Extruder
        var extruder = go.GetComponent<CountryExtruder>() ?? go.AddComponent<CountryExtruder>();
        extruder.countryMaterial = defaultMaterial;
        extruder.valueGradient = dataGradient;
        extruder.Initialize(code, lonLat);

        // Metadata (FIXED: use the 'name' parameter, geo is not in scope here)
        var meta = go.GetComponent<VRInteractable>() ?? go.AddComponent<VRInteractable>();
        meta.SetCountryInfo(name, code);

        // XR Interactable
        var xr = go.GetComponent<XRSimpleInteractable>() ?? go.AddComponent<XRSimpleInteractable>();
        xr.enabled = true;

        if (xrInteractionManager != null)
            xr.interactionManager = xrInteractionManager;

        xr.colliders.Clear();
        xr.colliders.Add(col);

        xr.hoverEntered.RemoveAllListeners();
        xr.hoverExited.RemoveAllListeners();
        xr.selectEntered.RemoveAllListeners();

        xr.hoverEntered.AddListener(_ => meta.OnHoverEnter());
        xr.hoverExited.AddListener(_ => meta.OnHoverExit());
        xr.selectEntered.AddListener(_ => meta.OnSelect());

        countryObjects[code] = go;
        return true;
    }

    // -------------------- Mapping-safe cleanup --------------------
    void RemoveNearDuplicatePointsInPlace(Vector2[] pts, List<int> idx, float eps)
    {
        for (int i = idx.Count - 1; i > 0; i--)
        {
            Vector2 a = pts[idx[i - 1]];
            Vector2 b = pts[idx[i]];
            if (Vector2.Distance(a, b) <= eps)
                idx.RemoveAt(i);
        }

        if (idx.Count > 2 && Vector2.Distance(pts[idx[0]], pts[idx[^1]]) <= eps)
            idx.RemoveAt(idx.Count - 1);
    }

    void RemoveCollinearPointsInPlace(Vector2[] pts, List<int> idx, float eps)
    {
        int i = 0;
        while (idx.Count >= 3 && i < idx.Count)
        {
            int iPrev = (i - 1 + idx.Count) % idx.Count;
            int iNext = (i + 1) % idx.Count;

            Vector2 prev = pts[idx[iPrev]];
            Vector2 curr = pts[idx[i]];
            Vector2 next = pts[idx[iNext]];

            float cross = (curr.x - prev.x) * (next.y - prev.y) - (curr.y - prev.y) * (next.x - prev.x);
            if (Mathf.Abs(cross) < eps)
                idx.RemoveAt(i);
            else
                i++;
        }
    }

    float SignedAreaFromIndices(Vector2[] pts, List<int> idx)
    {
        float a = 0f;
        for (int i = 0; i < idx.Count; i++)
        {
            Vector2 p = pts[idx[i]];
            Vector2 q = pts[idx[(i + 1) % idx.Count]];
            a += (p.x * q.y - q.x * p.y);
        }
        return 0.5f * a;
    }

    void FailOnce(string code, string msg)
    {
        if (!logFailuresOnce)
        {
            Debug.LogWarning($"[CountryManager] {code}: {msg}");
            return;
        }

        if (loggedCodes.Contains(code)) return;
        loggedCodes.Add(code);
        Debug.LogWarning($"[CountryManager] {code}: {msg}");
    }

    Vector2[] ProjectToTangentPlane(Vector3[] verts3D)
    {
        Vector3 n = Vector3.zero;
        for (int i = 0; i < verts3D.Length; i++)
            n += verts3D[i].normalized;
        n.Normalize();

        Vector3 up = Mathf.Abs(Vector3.Dot(n, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
        Vector3 right = Vector3.Cross(up, n).normalized;
        Vector3 forward = Vector3.Cross(n, right).normalized;

        Vector2[] pts2D = new Vector2[verts3D.Length];
        for (int i = 0; i < verts3D.Length; i++)
        {
            Vector3 v = verts3D[i];
            pts2D[i] = new Vector2(Vector3.Dot(v, right), Vector3.Dot(v, forward));
        }

        return pts2D;
    }

    void EnsureOutwardFacing(Mesh mesh)
    {
        var verts = mesh.vertices;
        var norms = mesh.normals;
        if (verts == null || norms == null || verts.Length == 0 || norms.Length != verts.Length)
            return;

        Vector3 avgPos = Vector3.zero;
        Vector3 avgNorm = Vector3.zero;

        for (int i = 0; i < verts.Length; i++)
        {
            avgPos += verts[i].normalized;
            avgNorm += norms[i];
        }

        avgPos.Normalize();
        avgNorm.Normalize();

        if (Vector3.Dot(avgNorm, avgPos) < 0f)
        {
            int[] t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                int tmp = t[i];
                t[i] = t[i + 1];
                t[i + 1] = tmp;
            }
            mesh.triangles = t;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }
    }

    // ✅ REQUIRED by VRInteractable.cs
    public void HoverCountry(string code, bool isHovering)
    {
        if (!countryObjects.TryGetValue(code, out var country) || country == null)
            return;

        if (isHovering)
        {
            if (currentlyHoveredCountry != null &&
                currentlyHoveredCountry != country &&
                currentlyHoveredCountry != currentlySelectedCountry)
            {
                RestoreCountryMaterial(currentlyHoveredCountry);
            }

            currentlyHoveredCountry = country;

            if (country != currentlySelectedCountry)
                ApplyHighlight(country);
        }
        else
        {
            if (currentlyHoveredCountry == country)
                currentlyHoveredCountry = null;

            if (country != currentlySelectedCountry)
                RestoreCountryMaterial(country);
        }
    }

    public void UpdateAllCountryVisuals()
    {
        foreach (var kvp in countryObjects)
        {
            if (kvp.Value == null) continue;
            var extruder = kvp.Value.GetComponent<CountryExtruder>();
            if (extruder != null) extruder.UpdateVisualization();
        }
    }

    public void SelectCountry(string code)
    {
        // --- Exclusive selection: turn off previous marker ---
        if (!string.IsNullOrEmpty(selectedCode) &&
         countryObjects.TryGetValue(selectedCode, out var prev) &&
        prev != null)
        {
            var prevMeta = prev.GetComponent<VRInteractable>();
            if (prevMeta != null)
                prevMeta.SetSelected(false);
        }

        if (!countryObjects.TryGetValue(code, out var country) || country == null)
            return;

        if (currentlySelectedCountry != null)
            RestoreCountryMaterial(currentlySelectedCountry);

        selectedCode = code;
        var curMeta = country.GetComponent<VRInteractable>();
        if (curMeta != null)
            curMeta.SetSelected(true);

        currentlySelectedCountry = country;
        ApplyHighlight(country);

        UIController.Instance?.ShowCountryInfo(code);
        HUDController.Instance?.ShowCountryInfo(code);

        Debug.Log($"Selected country: {code}");
    }

    void ApplyHighlight(GameObject country)
    {
        var r = country.GetComponent<MeshRenderer>();
        if (r != null && highlightMaterial != null)
            r.sharedMaterial = highlightMaterial;
    }

    void RestoreCountryMaterial(GameObject country)
    {
        var r = country.GetComponent<MeshRenderer>();
        if (r != null && defaultMaterial != null)
            r.sharedMaterial = defaultMaterial;

        var e = country.GetComponent<CountryExtruder>();
        if (e != null) e.UpdateVisualization();
    }

    // -------------------- Ear clipping (INDEXED) --------------------
    int[] TriangulateEarClipping(Vector2[] points, List<int> indexListInput)
    {
        List<int> triangles = new();
        List<int> indexList = new(indexListInput);

        if (indexList.Count < 3) return new int[0];

        if (GetPolygonArea(points, indexList) < 0)
            indexList.Reverse();

        int guard = 0;
        int guardMax = indexList.Count * 10;

        while (indexList.Count > 3 && guard < guardMax)
        {
            bool earFound = false;

            for (int i = 0; i < indexList.Count; i++)
            {
                int iPrev = (i - 1 + indexList.Count) % indexList.Count;
                int iNext = (i + 1) % indexList.Count;

                int a = indexList[iPrev];
                int b = indexList[i];
                int c = indexList[iNext];

                if (IsEar(points, a, b, c, indexList))
                {
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                    indexList.RemoveAt(i);
                    earFound = true;
                    break;
                }
            }

            if (!earFound) break;
            guard++;
        }

        if (indexList.Count == 3)
        {
            triangles.Add(indexList[0]);
            triangles.Add(indexList[1]);
            triangles.Add(indexList[2]);
        }

        return triangles.ToArray();
    }

    bool IsEar(Vector2[] points, int a, int b, int c, List<int> remaining)
    {
        Vector2 pA = points[a];
        Vector2 pB = points[b];
        Vector2 pC = points[c];

        if (Cross(pA, pB, pC) <= 1e-9f) return false;

        for (int i = 0; i < remaining.Count; i++)
        {
            int idx = remaining[i];
            if (idx == a || idx == b || idx == c) continue;
            if (IsPointInTriangle(points[idx], pA, pB, pC)) return false;
        }

        return true;
    }

    float Cross(Vector2 a, Vector2 b, Vector2 c)
        => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

    bool IsPointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float v0x = c.x - a.x, v0y = c.y - a.y;
        float v1x = b.x - a.x, v1y = b.y - a.y;
        float v2x = p.x - a.x, v2y = p.y - a.y;

        float dot00 = v0x * v0x + v0y * v0y;
        float dot01 = v0x * v1x + v0y * v1y;
        float dot02 = v0x * v2x + v0y * v2y;
        float dot11 = v1x * v1x + v1y * v1y;
        float dot12 = v1x * v2x + v1y * v2y;

        float denom = (dot00 * dot11 - dot01 * dot01);
        if (Mathf.Abs(denom) < 1e-9f) return false;

        float inv = 1f / denom;
        float u = (dot11 * dot02 - dot01 * dot12) * inv;
        float v = (dot00 * dot12 - dot01 * dot02) * inv;

        return (u >= -1e-9f) && (v >= -1e-9f) && (u + v <= 1f + 1e-9f);
    }

    float GetPolygonArea(Vector2[] points, List<int> indices)
    {
        float area = 0f;
        for (int i = 0; i < indices.Count; i++)
        {
            Vector2 p1 = points[indices[i]];
            Vector2 p2 = points[indices[(i + 1) % indices.Count]];
            area += (p2.x - p1.x) * (p2.y + p1.y);
        }
        return area / 2f;
    }
}
