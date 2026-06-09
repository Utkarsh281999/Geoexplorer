# 🚀 QUICK START - 5 Minutes to Working Globe

## Step 1: Create Material (1 min)
1. In Assets folder, right-click → Create → Material
2. Name it "CountryMat"
3. Shader: "Universal Render Pipeline/Lit"
4. Color: Light Blue (0.3, 0.6, 1.0)

## Step 2: Assign to CountryManager (1 min)
1. Select CountryManager in Hierarchy
2. Drag "CountryMat" → `defaultMaterial`
3. Duplicate CountryMat, name it "CountryHighlight", color it red (1.0, 0.3, 0.3)
4. Drag to `highlightMaterial`

## Step 3: Find & Assign GeoJSON (1 min)
1. Find `countries.geo.json` in Assets
2. Drag it to CountryManager → `countryBordersGeoJSON`

## Step 4: Assign CSV Files (1 min)
1. Find CO2 CSV file
2. Drag to DataManager → `co2DataCSV`
3. Find GDP CSV file
4. Drag to DataManager → `gdpDataCSV`

## Step 5: Run & Check Console (1 min)
1. Press Play
2. Open Console (Window → General → Console)
3. Look for: `[CountryManager] Initialization complete!`
4. If you see country creation logs → **SUCCESS!**

## If Something's Wrong

1. Check Console for **ERROR** or **WARNING** messages
2. Find the specific error (e.g., "defaultMaterial is NULL")
3. Fix it (e.g., assign the material)
4. Run again

## Expected Console Output
```
[CountryManager] Start() called
[CountryManager] countryPrefab: OK
[CountryManager] earthParent: OK (Earth)
[CountryManager] GeoJSON: OK (123456 chars)
[CountryManager] LoadCountriesFromGeoJSON() started
[GeoJSONParser] Loaded 195 countries successfully
[CountryManager] Parsed 195 countries from GeoJSON
[CountryManager] Created 195 countries, skipped 0.
[CountryManager] Initialization complete!
[DataManager] CO2 CSV loaded: 195 countries
[DataManager] GDP CSV loaded: 195 countries
[CreateCountryMesh] USA: Created! 50 verts, 48 triangles
... more countries ...
```

## If Stuck

1. **Read the console errors** - they tell you exactly what's missing
2. **Check CountryManager Inspector** - every field should have something assigned
3. **Verify files exist** - countries.geo.json, co2_data.csv, gdp_data.csv
4. **Look for patterns** in error messages

## Visual Confirmation
When working correctly, you should see:
- ✅ Blue globe made of country meshes
- ✅ Can grab and rotate with VR controller
- ✅ Point at countries to highlight them
- ✅ Info panel shows country name and data

**That's it! You're done!** 🎉
