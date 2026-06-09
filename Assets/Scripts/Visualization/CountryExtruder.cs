using UnityEngine;

/// <summary>
/// Extrudes an existing country mesh outward based on the current dataset value.
/// - Does NOT rebuild meshes (CountryManager already builds them)
/// - Extrusion is always applied from a cached "base" mesh (no cumulative drifting)
/// - Uses MaterialPropertyBlock for color (no material instancing explosion)
/// </summary>
[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class CountryExtruder : MonoBehaviour
{
    [Header("Extrusion Settings")]
    public float minExtrusionHeight = 0.05f;
    public float maxExtrusionHeight = 0.8f;
    public float extrusionSpeed = 8.0f;

    [Header("Visual Settings")]
    public Material countryMaterial;
    public Gradient valueGradient;

    [Header("Debug")]
    public bool debugLogging = false;
    [Tooltip("Logs only these country codes (leave empty to log all).")]
    public string[] debugCodes = new[] { "USA", "CHN", "IND" };
    public float debugLogIntervalSeconds = 2f;

    [HideInInspector] public string countryCode;

    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;

    private Vector3[] baseVertices;
    private Vector3[] baseNormals;

    private float currentHeight = 0f;
    private float targetHeight = 0f;
    private float lastLoggedTime = -999f;

    private bool isReady = false;

    // Color without instantiating materials per object
    private MaterialPropertyBlock mpb;
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit
    private static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in fallback

    void Awake()
    {
        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();
        mpb = new MaterialPropertyBlock();

        // Assign material once (shared is fine; color is set via MPB)
        if (meshRenderer != null && countryMaterial != null)
            meshRenderer.sharedMaterial = countryMaterial;
    }

    /// <summary>
    /// Called by CountryManager after it creates and assigns the mesh (and collider).
    /// latLongPoints is unused here (kept to match your existing call signature).
    /// </summary>
    public void Initialize(string code, Vector2[] latLongPoints)
    {
        countryCode = code;

        CacheBaseMesh();       // caches vertices/normals from an instanced mesh
        ApplyExtrusion(0f);    // start un-extruded (base)
        UpdateVisualization(); // sets targetHeight + color for current dataset
    }

    private void CacheBaseMesh()
    {
        // Source mesh could be in sharedMesh or mesh depending on how CountryManager assigns it
        var src = meshFilter.sharedMesh != null ? meshFilter.sharedMesh : meshFilter.mesh;

        if (src == null || src.vertexCount == 0)
        {
            Debug.LogWarning($"[{name}] No mesh to extrude. Ensure CountryManager assigns MeshFilter.mesh before Initialize().");
            isReady = false;
            return;
        }

        // Work on an instance mesh so we never mutate shared data
        var inst = Instantiate(src);

        // Ensure normals exist
        if (inst.normals == null || inst.normals.Length != inst.vertexCount)
            inst.RecalculateNormals();

        // Assign instance mesh and cache its base geometry
        meshFilter.mesh = inst;
        baseVertices = inst.vertices;
        baseNormals = inst.normals;

        isReady = true;
    }

    /// <summary>
    /// Call this whenever dataset changes to update target height and color.
    /// </summary>
    public void UpdateVisualization()
    {
        if (!isReady || DataManager.Instance == null) return;

        float normalizedValue = Mathf.Clamp01(DataManager.Instance.GetNormalizedValue(countryCode));
        targetHeight = Mathf.Lerp(minExtrusionHeight, maxExtrusionHeight, normalizedValue);

        // Set color using gradient (if assigned)
        if (meshRenderer != null && valueGradient != null)
        {
            Color c = valueGradient.Evaluate(normalizedValue);

            meshRenderer.GetPropertyBlock(mpb);

            // URP Lit uses _BaseColor; built-in often uses _Color
            mpb.SetColor(BaseColorId, c);
            mpb.SetColor(ColorId, c);

            meshRenderer.SetPropertyBlock(mpb);
        }

        // Debug: print the important values (but not too often)
        if (debugLogging && ShouldLogThisCode(countryCode) && Time.time - lastLoggedTime >= debugLogIntervalSeconds)
        {
            lastLoggedTime = Time.time;
            Debug.Log($"[CountryExtruder] {countryCode} normalized={normalizedValue:0.000} targetHeight={targetHeight:0.000}");
        }
    }

    void Update()
    {
        if (!isReady) return;

        // Smooth towards target height
        currentHeight = Mathf.Lerp(currentHeight, targetHeight, Time.deltaTime * extrusionSpeed);
        ApplyExtrusion(currentHeight);
    }

    private void ApplyExtrusion(float height)
    {
        var mesh = meshFilter.mesh;
        if (mesh == null || baseVertices == null || baseNormals == null) return;

        // Extrude from base each frame (no cumulative drift)
        var v = new Vector3[baseVertices.Length];
        for (int i = 0; i < v.Length; i++)
            v[i] = baseVertices[i] + baseNormals[i] * height;

        mesh.vertices = v;
        mesh.RecalculateBounds();
        // Normals remain fine (we extrude along existing normals); avoid RecalculateNormals every frame
    }

    private bool ShouldLogThisCode(string code)
    {
        if (debugCodes == null || debugCodes.Length == 0) return true;
        for (int i = 0; i < debugCodes.Length; i++)
        {
            if (!string.IsNullOrEmpty(debugCodes[i]) && debugCodes[i].Equals(code))
                return true;
        }
        return false;
    }
}
