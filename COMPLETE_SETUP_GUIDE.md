# 🌍 Geoexplorer VR - Complete Setup & Fix Guide

## What Was Fixed in Code

✅ **CountryManager.cs**
- Added comprehensive debug logging to every step
- Added error checking for materials and components
- Added `GetCountryCount()` and `DebugPrintCountries()` methods
- All mesh creation failures now log specific errors

✅ **DataManager.cs**
- Enhanced logging for CSV file loading
- Clear error messages if files are missing

✅ **GeoJSONParser.cs**
- Detailed logging at each parsing step
- Clear indication if features array not found
- Log actual number of countries parsed

## Before Running: Scene Setup Checklist

### 1. CountryManager GameObject
```
In Inspector, fill these fields:
[ ] Country Prefab - Drag empty GameObject prefab here
[ ] Earth Parent - Drag "Earth" GameObject here (NOT Canvas!)
[ ] Country Borders Geo JSON - Drag .geo.json file here
[ ] Default Material - Drag a material here (see below)
[ ] Highlight Material - Drag another material here
[ ] Data Gradient - Create gradient (left: blue, right: red)
[ ] Earth Radius - 2.5
[ ] Max Vertices Per Country - 50
[ ] Surface Offset - 0.02
```

### 2. DataManager GameObject
```
In Inspector, fill these:
[ ] Co2 Data CSV - Drag CSV file with CO2 data
[ ] Gdp Data CSV - Drag CSV file with GDP data
```

### 3. HUDController (Canvas)
```
[ ] Hud Canvas - Assign the Canvas
[ ] Dataset Title Text - Assign TextMeshPro element
[ ] Country Info Text - Assign TextMeshPro element
[ ] Info Panel - Assign panel GameObject
```

### 4. EarthController
```
On "Earth" GameObject:
[ ] Auto Rotate Speed - 5
[ ] Enable Auto Rotate - true
[ ] XRGrabInteractable component exists
  - trackPosition: FALSE
  - trackRotation: FALSE
  - throwOnDetach: FALSE
```

### 5. Scene Requirements
```
Must have:
[ ] XRInteractionManager
[ ] EventSystem (for UI)
[ ] XR Origin / XR Rig
[ ] Camera with Canvas as child
[ ] Earth GameObject (sphere)
[ ] Earth/Countries folder (empty, for country meshes)
```

### 6. Create Materials if Missing

**Create CountryDefaultMat:**
1. Right-click Assets → Create → Material
2. Name: "CountryDefaultMat"
3. Shader: "Universal Render Pipeline/Lit" (or "Standard")
4. Albedo: Light Blue (0.3, 0.6, 1.0, 1.0)
5. Drag to CountryManager → defaultMaterial

**Create CountryHighlightMat:**
1. Same as above
2. Name: "CountryHighlightMat"
3. Albedo: Bright Red (1.0, 0.3, 0.3, 1.0)
4. Drag to CountryManager → highlightMaterial

### 7. Verify Data Files
```
Your Assets folder must have:
[ ] countries.geo.json (or similar)
    - Should be several MB
    - Contains "features" array
    - Each feature has properties (iso_a3, name)

[ ] co2_data.csv
    - Format: CountryCode,CountryName,Value
    - USA,United States,5234.5
    - etc.

[ ] gdp_data.csv
    - Format: CountryCode,CountryName,Value
    - USA,United States,21000000
    - etc.
```

## Running the Game - What to Expect

### Console Output Order
```
[CountryManager] Start() called
[CountryManager] countryPrefab: OK
[CountryManager] earthParent: OK (Earth)
[CountryManager] GeoJSON: OK (XXXXX chars)
[CountryManager] LoadCountriesFromGeoJSON() started

[GeoJSONParser] Parse started. GeoJSON size: XXXXX chars
[GeoJSONParser] Features array found at position XXXXX
[GeoJSONParser] Loaded XXX countries successfully
[GeoJSONParser] Final result: XXX countries parsed

[CountryManager] Parsed XXX countries from GeoJSON
[CountryManager] Created 195 countries, skipped 0.
[CountryManager] Initialization complete!

[DataManager] LoadAllData() started
[DataManager] CO2 CSV loaded: XXX countries
[DataManager] GDP CSV loaded: XXX countries
[DataManager] Final: XXX CO2 countries, XXX GDP countries

[CreateCountryMesh] USA: Created! 50 verts, 48 triangles
[CreateCountryMesh] CHN: Created! 50 verts, 96 triangles
... (and many more) ...
```

### Visual Result
- You should see a **3D globe** made of colored country meshes
- Each country is raised/extruded based on data
- Colors transition from **blue (low)** to **red (high)**
- You can grab and rotate the globe with VR controllers
- Pointing at countries highlights them

## Troubleshooting

### Problem: Console shows "Parsed 0 countries"
**Fix:**
1. Check GeoJSON file exists and is in Assets/Data/
2. Verify GeoJSON format is correct:
   ```json
   {
     "type": "FeatureCollection",
     "features": [
       {
         "type": "Feature",
         "properties": {
           "iso_a3": "USA",
           "name": "United States"
         },
         "geometry": {...}
       }
     ]
   }
   ```
3. Try opening the file in VS Code to verify it's valid JSON

### Problem: Shows "Parsed 195 countries" but globe is empty
**Fix:**
1. Check defaultMaterial is assigned
2. If material looks transparent, change color to solid blue
3. Check earthParent is "Earth" (not a Canvas or empty)
4. Verify Earth GameObject has no clipping planes cutting off geometry

### Problem: Shows "Created 0 countries, skipped 195"
**Fix:**
1. GeoJSON polygons are missing or empty
2. Check GeoJSON "geometry" section
3. Verify coordinates are properly formatted [lon, lat]

### Problem: No interaction/clicking doesn't select countries
**Fix:**
1. Check XRInteractionManager exists in scene
2. Verify countries have XRSimpleInteractable (should be added automatically)
3. Check colliders are created (should see in Inspector)
4. Verify GlobalInputManager has input action assigned

### Problem: Materials don't show colors/gradients
**Fix:**
1. CountryExtruder applies colors, not CountryManager
2. Make sure defaultMaterial uses Lit/Standard shader
3. Check dataGradient is assigned to CountryManager
4. Toggle dataset to trigger UpdateVisualization()

## Debug Commands

Add these to a test script to debug:

```csharp
// Check countries loaded
CountryManager.Instance?.DebugPrintCountries();

// Check data loaded  
Debug.Log($"CO2 Countries: {DataManager.Instance?.GetActiveData().Count}");

// Force reload
CountryManager.Instance?.LoadCountriesFromGeoJSON();

// Update colors
CountryManager.Instance?.UpdateAllCountryVisuals();
```

## Final Verification Checklist

- [ ] Console shows "Initialization complete!"
- [ ] Console shows "Created XXX countries"
- [ ] Globe is visible in Game view
- [ ] Globe has colored meshes (blue to red gradient)
- [ ] Can grab and rotate globe with VR controller
- [ ] Pointing at country highlights it and shows info
- [ ] Press button to toggle between CO2 and GDP
- [ ] Globe updates colors when dataset changes

## If Still Having Issues

Collect this info and share:
1. Full console output (copy all [CountryManager], [DataManager], [GeoJSON] logs)
2. Screenshot of CountryManager Inspector
3. Screenshot of DataManager Inspector
4. Confirm files exist: countries.geo.json, co2_data.csv, gdp_data.csv

We can then provide targeted fixes!
