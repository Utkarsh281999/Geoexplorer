using UnityEngine;
using System.Collections.Generic;

namespace Experiments
{
    /// <summary>
    /// A simple experiment to extrude a cylinder from a sphere's surface
    /// based on Latitude and Longitude.
    /// The cylinder's bottom is curved to fit the Earth's surface.
    /// </summary>
    [ExecuteInEditMode]
    public class CylinderExtruder : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("The Earth GameObject. If null, uses this object's transform.")]
        public Transform earthTransform;

        [Header("Data Connection")]
        [Tooltip("If set, height will be driven by this country's data.")]
        public string countryCode;
        public float minHeight = 0.5f;
        public float maxHeight = 5.0f;
        public float animationSpeed = 2.0f;

        [Header("Location Settings")]
        [Range(-90f, 90f)] 
        public float latitude = 0f;
        
        [Range(-180f, 180f)] 
        public float longitude = 0f;

        [Header("Extrusion Settings")]
        public float height = 2.0f;
        public float width = 0.5f; // Radius of the cylinder
        public int segments = 32;
        [Header("Visual Settings")]
        public Material material;
        public Color minColor = Color.blue;
        public Color maxColor = Color.red;
        private Color currentColor;
        
        [Tooltip("If true, uses Raycast to find exact surface position and normal.")]
        public bool snapToSurface = true;

        private GameObject cylinderObj;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private Mesh mesh;

        // Animation
        private float targetHeight;
        private bool isAnimating = false;

        void Start()
        {
            if (Application.isPlaying && DataManager.Instance != null)
            {
                DataManager.Instance.OnDatasetChanged += OnDatasetChanged;
                // Init height
                UpdateTargetHeight();
                height = targetHeight; // Start at target
            }
            else if (Application.isPlaying)
            {
                Debug.LogError("[CylinderExtruder] DataManager Instance is null in Start! Make sure DataManager is in the scene.");
            }
        }

        void OnDestroy()
        {
            if (Application.isPlaying && DataManager.Instance != null)
            {
                DataManager.Instance.OnDatasetChanged -= OnDatasetChanged;
            }
        }

        void OnDatasetChanged(DataManager.DatasetType type)
        {
            Debug.Log($"[CylinderExtruder] Dataset changed to {type}. Updating target height.");
            UpdateTargetHeight();
            isAnimating = true;
        }

        void UpdateTargetHeight()
        {
            float normalizedVal = 0f;

            if (!string.IsNullOrEmpty(countryCode))
            {
                // Use real data
                normalizedVal = DataManager.Instance.GetNormalizedValue(countryCode);
                Debug.Log($"[CylinderExtruder] Country {countryCode} normalized value: {normalizedVal}");
            }
            else
            {
                // Random fallback for experiment
                normalizedVal = Random.value;
                Debug.Log($"[CylinderExtruder] Random normalized value: {normalizedVal}");
            }

            // Direct mapping: Height = NormalizedValue * MaxHeight
            // Example: If Val=0.48 and MaxHeight=1, Height=0.48
            // Example: If Val=0.48 and MaxHeight=10, Height=4.8
            targetHeight = normalizedVal; //* maxHeight;
            
            // Optional: Clamp to a tiny minimum to avoid invisible/glitchy meshes at 0
            targetHeight = Mathf.Max(targetHeight, 0.01f);
            
            Debug.Log($"[CylinderExtruder] New Target Height: {targetHeight} (Norm: {normalizedVal} * Max: {maxHeight})");
        }

        void Update()
        {
            if (Application.isPlaying && isAnimating)
            {
                // Smoothly interpolate height
                if (Mathf.Abs(height - targetHeight) > 0.01f)
                {
                    height = Mathf.Lerp(height, targetHeight, Time.deltaTime * animationSpeed);
                    CreateOrUpdateCylinder(); // Regenerate mesh with new height
                }
                else
                {
                    height = targetHeight;
                    isAnimating = false;
                    CreateOrUpdateCylinder();
                }
            }
            else if (!Application.isPlaying || cylinderObj == null)
            {
                CreateOrUpdateCylinder();
            }
        }

        void CreateOrUpdateCylinder()
        {
            if (cylinderObj == null)
            {
                Transform existing = transform.Find("ExtrudedCylinder");
                if (existing != null)
                {
                    cylinderObj = existing.gameObject;
                }
                else
                {
                    cylinderObj = new GameObject("ExtrudedCylinder");
                    cylinderObj.transform.SetParent(transform);
                }

                meshFilter = cylinderObj.GetComponent<MeshFilter>();
                if (meshFilter == null) meshFilter = cylinderObj.AddComponent<MeshFilter>();

                meshRenderer = cylinderObj.GetComponent<MeshRenderer>();
                if (meshRenderer == null) meshRenderer = cylinderObj.AddComponent<MeshRenderer>();
            }

            // Ensure parentage
            if (cylinderObj.transform.parent != transform)
            {
                cylinderObj.transform.SetParent(transform);
            }

            // Calculate color based on current height
            float t = Mathf.InverseLerp(minHeight, maxHeight, height);
            currentColor = Color.Lerp(minColor, maxColor, t);

            UpdateCylinderVisuals();
            GenerateCurvedMesh();
            UpdateCylinderTransform();
        }

        void UpdateCylinderVisuals()
        {
            if (meshRenderer == null) return;

            // 1. Ensure we have a material
            if (meshRenderer.sharedMaterial == null)
            {
                if (material != null)
                {
                    meshRenderer.sharedMaterial = material;
                }
                else
                {
                    // Create a default material if missing
                    Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader == null) shader = Shader.Find("Standard");
                    if (shader == null) shader = Shader.Find("Diffuse");

                    if (shader != null)
                    {
                        meshRenderer.sharedMaterial = new Material(shader);
                    }
                }
            }
            else if (material != null && meshRenderer.sharedMaterial != material)
            {
                meshRenderer.sharedMaterial = material;
            }

            // 2. Apply color using MaterialPropertyBlock (Performance + URP Support)
            MaterialPropertyBlock propBlock = new MaterialPropertyBlock();
            meshRenderer.GetPropertyBlock(propBlock);
            
            // Set both _Color (Standard) and _BaseColor (URP) to be safe
            propBlock.SetColor("_Color", currentColor);
            propBlock.SetColor("_BaseColor", currentColor);
            
            meshRenderer.SetPropertyBlock(propBlock);
        }

        void GenerateCurvedMesh()
        {
            if (mesh == null)
            {
                mesh = new Mesh();
                mesh.name = "CurvedCylinder";
                meshFilter.mesh = mesh;
            }

            mesh.Clear();

            float earthR = 5.0f;
            if (earthTransform != null) earthR = 5.0f * earthTransform.lossyScale.x;

            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            List<Vector3> normals = new List<Vector3>();

            // We generate the mesh in Local Space where (0,0,0) is the anchor point on the surface.
            // Y axis is "Up" (away from Earth center).
            
            // Top and Bottom rings
            // Bottom ring needs to be curved.
            // Equation of sphere centered at (0, -R, 0) with radius R:
            // x^2 + (y+R)^2 + z^2 = R^2
            // (y+R)^2 = R^2 - x^2 - z^2
            // y = sqrt(R^2 - x^2 - z^2) - R
            
            // Vertices
            // 0..segments: Bottom Cap Center + Ring
            // segments+1..2*segments+1: Top Cap Center + Ring
            // + Side vertices (duplicated for sharp normals)

            // Let's do simple separate parts for sharp edges: Bottom Cap, Top Cap, Sides.

            // --- Bottom Cap (Concave) ---
            int bottomCenterIdx = vertices.Count;
            // Center point at (0,0,0) - technically curvature is 0 at center
            vertices.Add(new Vector3(0, 0, 0)); 
            normals.Add(Vector3.down); // Approximate normal for cap

            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2;
                float x = Mathf.Cos(angle) * width;
                float z = Mathf.Sin(angle) * width;
                
                // Calculate curved Y
                // We want the cylinder to "cup" the sphere.
                // The pivot is at the surface.
                // The sphere surface curves DOWN away from the pivot plane.
                // So y should be negative.
                float y = Mathf.Sqrt(Mathf.Max(0, earthR * earthR - x * x - z * z)) - earthR;

                vertices.Add(new Vector3(x, y, z));
                normals.Add(Vector3.down);
            }

            // Bottom Cap Triangles
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(bottomCenterIdx);
                triangles.Add(bottomCenterIdx + 1 + i);
                triangles.Add(bottomCenterIdx + 1 + i + 1);
            }

            // --- Top Cap (Flat) ---
            int topCenterIdx = vertices.Count;
            vertices.Add(new Vector3(0, height, 0));
            normals.Add(Vector3.up);

            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2;
                float x = Mathf.Cos(angle) * width;
                float z = Mathf.Sin(angle) * width;
                vertices.Add(new Vector3(x, height, z));
                normals.Add(Vector3.up);
            }

            // Top Cap Triangles
            for (int i = 0; i < segments; i++)
            {
                triangles.Add(topCenterIdx);
                triangles.Add(topCenterIdx + 1 + i + 1);
                triangles.Add(topCenterIdx + 1 + i);
            }

            // --- Sides ---
            int sideStartIdx = vertices.Count;
            for (int i = 0; i <= segments; i++)
            {
                float angle = (float)i / segments * Mathf.PI * 2;
                float x = Mathf.Cos(angle) * width;
                float z = Mathf.Sin(angle) * width;
                Vector3 normal = new Vector3(x, 0, z).normalized;

                // Bottom vertex (curved)
                float yBottom = Mathf.Sqrt(Mathf.Max(0, earthR * earthR - x * x - z * z)) - earthR;
                vertices.Add(new Vector3(x, yBottom, z));
                normals.Add(normal);

                // Top vertex (flat)
                vertices.Add(new Vector3(x, height, z));
                normals.Add(normal);
            }

            // Side Triangles
            for (int i = 0; i < segments; i++)
            {
                int current = sideStartIdx + i * 2;
                int next = sideStartIdx + (i + 1) * 2;

                // Quad formed by current, current+1, next+1, next
                // Tri 1
                triangles.Add(current);
                triangles.Add(current + 1);
                triangles.Add(next);

                // Tri 2
                triangles.Add(next);
                triangles.Add(current + 1);
                triangles.Add(next + 1);
            }

            mesh.vertices = vertices.ToArray();
            mesh.triangles = triangles.ToArray();
            mesh.normals = normals.ToArray();
            
            // Recalculate bounds
            mesh.RecalculateBounds();
        }

        void UpdateCylinderTransform()
        {
            if (cylinderObj == null || earthTransform == null) return;

            float latRad = latitude * Mathf.Deg2Rad;
            float lonRad = longitude * Mathf.Deg2Rad;

            Vector3 localDir = new Vector3(
                Mathf.Cos(latRad) * Mathf.Cos(lonRad),
                Mathf.Sin(latRad),
                Mathf.Cos(latRad) * Mathf.Sin(lonRad)
            );

            Vector3 worldDir = earthTransform.TransformDirection(localDir);
            Vector3 earthCenter = earthTransform.position;

            Vector3 finalPosition;
            Vector3 finalUp;

            if (snapToSurface)
            {
                float searchDist = 20.0f * earthTransform.lossyScale.x; 
                Vector3 rayStart = earthCenter + (worldDir * searchDist);
                
                RaycastHit hit;
                if (Physics.Raycast(rayStart, -worldDir, out hit, searchDist * 2f))
                {
                    finalPosition = hit.point; // Pivot is at the bottom center
                    finalUp = hit.normal;
                }
                else
                {
                    float radius = 5.0f * earthTransform.lossyScale.x;
                    finalPosition = earthCenter + (worldDir * radius);
                    finalUp = worldDir;
                }
            }
            else
            {
                float radius = 5.0f * earthTransform.lossyScale.x; 
                finalPosition = earthCenter + (worldDir * radius);
                finalUp = worldDir;
            }

            cylinderObj.transform.position = finalPosition;
            cylinderObj.transform.rotation = Quaternion.FromToRotation(Vector3.up, finalUp);
            
            // Scale is 1,1,1 because we baked dimensions into the mesh
            cylinderObj.transform.localScale = Vector3.one;
        }
    }
}
