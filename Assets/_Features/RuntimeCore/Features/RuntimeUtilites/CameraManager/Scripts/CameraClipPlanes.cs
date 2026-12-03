using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sets every game camera's near and far clip planes from the loaded model (base map and variants) right before it renders,
/// so the whole model is visible however big it is or however far the camera is:
/// - far reaches the model's farthest corner (never below MinFarClip, the fixed value used before, nor above MaxFarClip),
/// - near grows with the distance to the model, which keeps the 24-bit depth buffer precise enough
///   for the larger far plane (WebGL has no reversed depth, precision depends mostly on the near plane).
/// Runs in Camera.onPreCull, after Cinemachine applied its lens, so it covers the main camera with any vcam,
/// the Multi View cameras, view point renders and screenshots. Without a model the cameras keep their own values.
/// </summary>
public class CameraClipPlanes : MonoBehaviour {

    [Tooltip("The far plane never goes below this (the fixed far plane the cameras had before)")]
    public float MinFarClip = 5000f;
    [Tooltip("The far plane never goes above this. Past it the depth buffer gets too coarse (WebGL, 24 bits) even with the largest near plane")]
    public float MaxFarClip = 100000f;
    [Tooltip("Extra space past the model's farthest corner, as a fraction of that distance")]
    public float FarMargin = 0.05f;

    [Tooltip("Near plane when the camera is in or next to the model")]
    public float MinNearClip = 0.1f;
    [Tooltip("Near plane = this fraction of the distance to the model's bounds. Nothing of the model is closer than that distance, " +
             "so up to 1 can't cut the model; kept small for things floating outside it (view point markers)")]
    [Range(0f, 0.5f)]
    public float NearClipDistanceFraction = 0.05f;
    [Tooltip("The near plane never goes above this")]
    public float MaxNearClip = 25f;

    Bounds _modelBounds;
    bool _hasModelBounds;

    // Maps the bounds were calculated for, with their transforms, to notice an added, removed, replaced or moved map
    readonly List<MapVariant> _trackedMaps = new List<MapVariant>();
    readonly List<Matrix4x4> _trackedMatrices = new List<Matrix4x4>();
    int _boundsFrame = -1;
    int _uiLayer;

    void Awake() {
        _uiLayer = LayerMask.NameToLayer("UI");
    }

    void OnEnable() {
        Camera.onPreCull += OnCameraPreCull;
    }

    void OnDisable() {
        Camera.onPreCull -= OnCameraPreCull;
    }

    void OnCameraPreCull(Camera cam) {
        if (cam.cameraType != CameraType.Game || cam.orthographic) return;
        // Cameras that draw only the UI layer don't see the model
        if (_uiLayer >= 0 && (cam.cullingMask & ~(1 << _uiLayer)) == 0) return;

        // Several cameras render each frame, the maps are checked once per frame
        if (_boundsFrame != Time.frameCount) {
            _boundsFrame = Time.frameCount;
            if (MapsChanged()) RecalculateBounds();
        }
        if (!_hasModelBounds) return;

        Vector3 position = cam.transform.position;

        float farthestSqr = 0f;
        Vector3 min = _modelBounds.min, max = _modelBounds.max;
        for (int i = 0; i < 8; i++) {
            Vector3 corner = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
            farthestSqr = Mathf.Max(farthestSqr, (corner - position).sqrMagnitude);
        }
        float far = Mathf.Clamp(Mathf.Sqrt(farthestSqr) * (1f + FarMargin), MinFarClip, Mathf.Max(MinFarClip, MaxFarClip));

        // 0 inside the bounds
        float distanceToModel = Mathf.Sqrt(_modelBounds.SqrDistance(position));
        float near = Mathf.Clamp(distanceToModel * NearClipDistanceFraction, MinNearClip, MaxNearClip);

        if (cam.nearClipPlane != near) cam.nearClipPlane = near;
        if (cam.farClipPlane != far) cam.farClipPlane = far;
    }

    bool MapsChanged() {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null) return _trackedMaps.Count > 0;

        int index = 0;
        if (!IsTrackedAt(mapManager.GetBaseMap(), ref index)) return true;
        IReadOnlyList<MapVariant> variants = mapManager.VariantsReadOnly;
        for (int i = 0; i < variants.Count; i++) {
            if (!IsTrackedAt(variants[i], ref index)) return true;
        }
        return index != _trackedMaps.Count;
    }

    // Same map at the same place as when the bounds were calculated. Destroyed maps count as missing
    bool IsTrackedAt(MapVariant map, ref int index) {
        if (map == null) return true;
        if (index >= _trackedMaps.Count || _trackedMaps[index] != map || _trackedMatrices[index] != map.transform.localToWorldMatrix) return false;
        index++;
        return true;
    }

    void RecalculateBounds() {
        _trackedMaps.Clear();
        _trackedMatrices.Clear();
        _hasModelBounds = false;

        MapManager mapManager = MapManager.Instance;
        if (mapManager == null) return;

        AddMap(mapManager.GetBaseMap());
        IReadOnlyList<MapVariant> variants = mapManager.VariantsReadOnly;
        for (int i = 0; i < variants.Count; i++) AddMap(variants[i]);
    }

    void AddMap(MapVariant map) {
        if (map == null) return;
        _trackedMaps.Add(map);
        _trackedMatrices.Add(map.transform.localToWorldMatrix);

        if (!FileLoadingManager.TryCalculateBounds(map.gameObject, out Bounds bounds)) return;
        if (_hasModelBounds) {
            _modelBounds.Encapsulate(bounds);
        } else {
            _modelBounds = bounds;
            _hasModelBounds = true;
        }
    }
}
