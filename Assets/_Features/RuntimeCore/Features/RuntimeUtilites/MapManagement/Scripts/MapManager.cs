using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MapManager : Singleton<MapManager> {

    public GameObject MapUIPrefab;
    public Vector3 MapSpawnPosition;
    MapVariant _baseMap;
    List<MapVariant> _mapVariants = new List<MapVariant>();
    GameObject _mapUIInstance;

    // Experimentálně pryč
    /*
    // Do budoucna nastavovat spawn position po posunu v geo mapě
    private void Update() {
        if (_baseMap != null) MapSpawnPosition = _baseMap.transform.position;
    }
    */

    public void ToggleMapUI(bool toggleOn) {
        if (_mapUIInstance == null && toggleOn == true) {
            if (SceneLoadingManager.Instance != null) {
                _mapUIInstance = SceneLoadingManager.Instance.InstantiateObjectInScene(MapUIPrefab);
            } else {
                _mapUIInstance = Instantiate(MapUIPrefab);
            }

            _mapUIInstance.GetComponent<MapUI>().Initialize();
        } else {
            _mapUIInstance.SetActive(toggleOn);
            if (toggleOn) _mapUIInstance.GetComponent<MapUI>().Initialize();
        }
    }

    public void SetBaseMapModel(ModelAsset newMap) {
        CoroutineUtils.RunSync(SetBaseMapModelCoroutine(newMap));
    }

    /// <summary>
    /// <see cref="SetBaseMapModel"/> spread over frames, showing its progress on the loading screen.
    /// </summary>
    public IEnumerator SetBaseMapModelCoroutine(ModelAsset newMap) {
        LoadingScreenUI.SetStatus($"Umísťuji model {newMap.FileName}");
        yield return null;

        Transform originalTransform = null;
        if (_baseMap != null) {
            originalTransform = _baseMap.gameObject.transform;
            AssetManager.Instance.DestroyAsset(_baseMap.GetComponent<ModelAsset>());
            _baseMap = null;
        }

        MapVariant addedMap = newMap.InstantiateModel(MapSpawnPosition).AddComponent<MapVariant>();
        addedMap.ModelAsset = newMap;
        addedMap.gameObject.SetActive(true);
        addedMap.IsBaseMap = true;
        addedMap.Name = newMap.FileName;
        //   addedMap.AddComponent<Movable>();
        if (originalTransform != null) {
            addedMap.gameObject.transform.position = originalTransform.position;
            addedMap.gameObject.transform.rotation = originalTransform.rotation;
        }

        _baseMap = addedMap;
        yield return SpawnMapCoroutine();
    }

    public void SetMapName(MapVariant map, string name) {
        map.Name = name;
    }

    public MapVariant UploadMapVariant(ModelAsset newMap, bool deseralization = false) {
        MapVariant result = null;
        CoroutineUtils.RunSync(UploadMapVariantCoroutine(newMap, deseralization, variant => result = variant));
        return result;
    }

    /// <summary>
    /// <see cref="UploadMapVariant"/> spread over frames, showing its progress on the loading screen.
    /// </summary>
    public IEnumerator UploadMapVariantCoroutine(ModelAsset newMap, bool deseralization = false, Action<MapVariant> done = null) {
        if(!deseralization)
            (EditorManager.Instance as EditorManager).ToggleUnsavedChanges(true);

        LoadingScreenUI.SetStatus($"Umísťuji model {newMap.FileName}");
        yield return null;

        MapVariant addedMap = newMap.InstantiateModel(MapSpawnPosition).AddComponent<MapVariant>();
        addedMap.ModelAsset = newMap;
        addedMap.Name = newMap.FileName;
        addedMap.IsBaseMap = false;
        yield return addedMap.AddColliderCoroutine();
        _mapVariants.Add(addedMap);
        done?.Invoke(addedMap);
    }

    public void UploadMapVariantAgain(MapVariant oldMap, ModelAsset newModel) {
        CoroutineUtils.RunSync(UploadMapVariantAgainCoroutine(oldMap, newModel));
    }

    /// <summary>
    /// <see cref="UploadMapVariantAgain"/> spread over frames, showing its progress on the loading screen.
    /// </summary>
    public IEnumerator UploadMapVariantAgainCoroutine(MapVariant oldMap, ModelAsset newModel) {
        if (oldMap == null || newModel == null) {
            Debug.LogError("UploadMapVariantAgain failed: oldMap or newModel is null.");
            yield break;
        }

        // 1. Find the index of the old variant in your tracking list
        int index = _mapVariants.IndexOf(oldMap);
        if (index == -1) {
            Debug.LogError("The map variant you are trying to replace is not tracked in _mapVariants!");
            yield break;
        }

        LoadingScreenUI.SetStatus($"Umísťuji model {newModel.FileName}");
        yield return null;

        // 2. Capture the exact transform metrics of the old map variant
        Vector3 oldPosition = oldMap.gameObject.transform.position;
        Quaternion oldRotation = oldMap.gameObject.transform.rotation;
        string oldCustomName = oldMap.Name;

        // 3. Clean up the old asset tracking and destroy its GameObject
        if (oldMap.ModelAsset != null) {
            AssetManager.Instance.DestroyAsset(oldMap.ModelAsset);
            Destroy(oldMap.gameObject);
        }

        // 4. Instantiate the replacement model at the exact same location coordinates
        GameObject newGo = newModel.InstantiateModel(oldPosition);
        newGo.gameObject.transform.rotation = oldRotation;

        // 5. Construct and attach the new MapVariant properties
        MapVariant replacementMap = newGo.AddComponent<MapVariant>();
        replacementMap.ModelAsset = newModel;
        replacementMap.IsBaseMap = false;
        yield return replacementMap.AddColliderCoroutine();

        // Retain its old name if it was customized, otherwise fall back to new file name
        replacementMap.Name = string.IsNullOrEmpty(oldCustomName) ? newModel.FileName : oldCustomName;

        // 6. Swap the old reference with our new instance at the identical list index position
        _mapVariants[index] = replacementMap;

        print($"Successfully swapped map variant model to: {newModel.FileName}");
    }

    public void RemoveMapVariant(MapVariant map) {
        _mapVariants.Remove(map);
        Destroy(map.gameObject);
    }

    public void EnterVariantAdjusting(MapVariant map) {
        ToggleMapUI(false);
        EditorManager.Instance.ChangeState(AppState.VariantAdjusting);
        MapVariantAdjustManager.Instance.EnterAdjusting(map);
    }

    public void SpawnMap() {
        CoroutineUtils.RunSync(SpawnMapCoroutine());
    }

    IEnumerator SpawnMapCoroutine() {
        if (_baseMap == null) yield break;
        _baseMap.ToggleMeshVisibility(true);
        yield return _baseMap.AddColliderCoroutine();
    }

    public void ToggleMapVisibility() {
        _baseMap?.ToggleMeshVisibility(!_baseMap.IsVisible);
    }

    public void ClearEverything() {
        _mapVariants.Clear();
        _baseMap = null;
    }

    public bool HasVariant() {
        return _mapVariants.Count > 0;
    }

    public bool IsBaseMapUploaded() {
        return _baseMap != null;
    }

    public MapVariant GetBaseMap() {
        return _baseMap;
    }

    public List<MapVariant> GetVariants() {
        var allVariants = new List<MapVariant>(_mapVariants);
        if (_baseMap != null) allVariants.Add(_baseMap);
        return allVariants;
    }

    public List<MapVariant> GetVariantsWithoutBase() {
        return new List<MapVariant>(_mapVariants);
    }

    /// <summary>The variants without a copy, for checks that run every frame. Don't modify.</summary>
    public IReadOnlyList<MapVariant> VariantsReadOnly => _mapVariants;

    #region Transform offsetting

    /// <summary>
    /// Sets the world position and rotation for any map (Base or Variant) and updates its transform.
    /// </summary>
    public void ApplyAndSaveMapTransform(MapVariant map, Vector3 position, Vector3 rotationEuler) {
        print($"Original transform for ({map.Name}): {map.transform.position} | {map.transform.rotation.eulerAngles}");

        // Save world position and rotation directly on the model
        map.Position = position;
        map.Rotation = rotationEuler;

        // Apply directly to the transform
        map.transform.position = position;
        map.transform.rotation = Quaternion.Euler(rotationEuler);

        print($"New transform for ({map.Name}): {map.transform.position} | {map.transform.rotation.eulerAngles}");
    }

    // Deprecated or simplified: SetBaseMapPositionAndRotation can now just call ApplyAndSaveMapTransform
    public void SetBaseMapPositionAndRotation(Vector3 position, Quaternion rotation) {
        ApplyAndSaveMapTransform(_baseMap, position, rotation.eulerAngles);
    }

    #endregion

    #region Serialization

    public SerializableMapManager Serialize() {
        if (_baseMap == null) return null;

        List<SerializableMapVariant> variantListSerialized = new List<SerializableMapVariant>();
        foreach (var variant in _mapVariants) {
            if (variant != null && variant.ModelAsset != null) {
                variantListSerialized.Add(variant.Serialize());
            }
        }

        return new SerializableMapManager {
            baseMap = _baseMap.Serialize(),
            variants = variantListSerialized
        };
    }

    public void Deserialize(SerializableMapManager serializedMap) {
        CoroutineUtils.RunSync(DeserializeCoroutine(serializedMap));
    }

    /// <summary>
    /// <see cref="Deserialize"/> spread over frames, showing its progress on the loading screen.
    /// </summary>
    public IEnumerator DeserializeCoroutine(SerializableMapManager serializedMap) {
        if (serializedMap == null || serializedMap.baseMap == null) yield break;
        /*
        //    var baseAsset = AssetManager.Instance.FindModelAssetByFileHash(serializableMapManager.baseModelID);
        SetBaseMapModel(AssetManager.Instance.FindModelAssetByFileHash(serializedMap.baseMap.modelFileHash));
        SpawnMap();

        foreach (var variant in serializedMap.variants) {
            var asset = AssetManager.Instance.FindModelAssetByFileHash(variant.modelFileHash);
            UploadMapVariant(asset);
        }
        */
        // JsonUtility never deserializes baseMap as null: a project saved without a base map
        // comes back with an empty hash, which means "no base map yet" (editor opens the upload step)
        if (string.IsNullOrEmpty(serializedMap.baseMap.modelFileHash)) yield break;

        // Missing models are skipped so the rest still loads, then reported together at the end
        List<string> missingModels = new List<string>();

        var baseAsset = AssetManager.Instance.FindModelAssetByFileHash(serializedMap.baseMap.modelFileHash);
        if (baseAsset != null) {
            // Also spawns the base map object (SpawnMap)
            yield return SetBaseMapModelCoroutine(baseAsset);

            // Restore base map transform values and apply to scene
            _baseMap.Deserialize(serializedMap.baseMap);
        } else {
            missingModels.Add("base map " + serializedMap.baseMap.name);
        }

        // 2. Spawn and apply transforms for all variant maps
        if (serializedMap.variants != null) {
            foreach (var variantData in serializedMap.variants) {
                var asset = AssetManager.Instance.FindModelAssetByFileHash(variantData.modelFileHash);
                if (asset == null) {
                    missingModels.Add("variant " + variantData.name);
                    continue;
                }

                // Assuming UploadMapVariant instantiates and returns the created MapVariant reference
                MapVariant spawnedVariant = null;
                yield return UploadMapVariantCoroutine(asset, deseralization: true, done: variant => spawnedVariant = variant);

                if (spawnedVariant != null) {
                    // Restore variant transform values and apply to scene
                    spawnedVariant.Deserialize(variantData);
                }
            }
        }

        if (missingModels.Count > 0)
            throw new InvalidOperationException("Map models not found: " + string.Join(", ", missingModels));
    }

    #endregion

}
