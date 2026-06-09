# Geoexplorer VR Setup Checklist

## Scene Inspector Verification

### CountryManager (in Scene)
- [ ] **countryPrefab**: Assign an empty GameObject prefab OR create one if missing
- [ ] **earthParent**: Set to "Earth" or "Earth/Countries" transform (NOT Canvas!)
- [ ] **countryBordersGeoJSON**: Assign the `.geo.json` file (locate in Assets/Data/)
- [ ] **earthRadius**: Should be ~2.5 (or match your globe size)
- [ ] **maxVerticesPerCountry**: 50 is good
- [ ] **dataGradient**: Assign a color gradient (Blue → Red recommended)
- [ ] **defaultMaterial**: Assign a material for countries
- [ ] **highlightMaterial**: Assign a brighter material for hover/select

### DataManager (in Scene)
- [ ] **co2DataCSV**: Assign CO2 data CSV file
- [ ] **gdpDataCSV**: Assign GDP data CSV file

### HUDController (in Scene)
- [ ] **hudCanvas**: Assign the HUD Canvas
- [ ] **datasetTitleText**: Assign TextMeshPro text element
- [ ] **countryInfoText**: Assign TextMeshPro text element
- [ ] **infoPanel**: Assign the panel GameObject

### EarthController (on Earth GameObject)
- [ ] **autoRotateSpeed**: ~5
- [ ] **enableAutoRotate**: true
- [ ] XRGrabInteractable component exists with:
  - [ ] trackPosition = false
  - [ ] trackRotation = false
  - [ ] throwOnDetach = false

### GlobalInputManager (in Scene)
- [ ] **switchDatasetAction**: Assign an Input Action for dataset toggle

## File Locations to Check
- GeoJSON file: `Assets/Data/countries.geo.json` (or similar)
- CO2 CSV: `Assets/Data/co2_data.csv`
- GDP CSV: `Assets/Data/gdp_data.csv`

## Console Output (After Running)
Watch the Console for these messages:
```
[CountryManager] Start() called
[CountryManager] countryPrefab: OK
[CountryManager] earthParent: OK (Earth)
[CountryManager] GeoJSON: OK (XXXXX chars)
[CountryManager] LoadCountriesFromGeoJSON() started
[CountryManager] Parsed XXX countries from GeoJSON
[CountryManager] Created XXX countries, skipped 0.
[CountryManager] Initialization complete!

[DataManager] LoadAllData() started
[DataManager] CO2 CSV loaded: XXX countries
[DataManager] GDP CSV loaded: XXX countries
[DataManager] Final: XXX CO2 countries, XXX GDP countries
```

## If Data Not Loading

### Issue: "countryBordersGeoJSON not assigned"
- **Fix**: Locate the `.geo.json` file in your Assets folder and drag it to the CountryManager's `countryBordersGeoJSON` field

### Issue: "earthParent is NOT assigned"
- **Fix**: In Hierarchy, find the "Earth" GameObject and drag it to CountryManager's `earthParent` field
- **Common Mistake**: DO NOT assign a Canvas!

### Issue: "co2DataCSV not assigned" or "gdpDataCSV not assigned"
- **Fix**: Find the CSV files in Assets/Data/ and assign them in DataManager
- **Verify**: Files should end with `.csv` extension

### Issue: Parsed 0 countries
- **Fix**: Check that the GeoJSON file is valid
- **Verify**: File should contain "features" array with country data

### Issue: Countries created but not visible
- **Fix 1**: Check that materials are assigned (defaultMaterial, highlightMaterial)
- **Fix 2**: Verify earthRadius matches your Earth GameObject scale
- **Fix 3**: Check that countries are children of earthParent

### Issue: No interaction/clicking not working
- **Fix 1**: Verify XRInteractionManager exists in scene
- **Fix 2**: Verify GlobalInputManager is assigned
- **Fix 3**: Check that countries have XRSimpleInteractable (added automatically)

## Debug Commands (Add to Console if needed)
```csharp
// Force reload data
DataManager.Instance?.LoadAllData();

// Update visuals
CountryManager.Instance?.UpdateAllCountryVisuals();

// Check loaded countries
Debug.Log(CountryManager.Instance.GetCountryCount());
```
