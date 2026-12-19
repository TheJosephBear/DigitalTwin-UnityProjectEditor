using System;
using Cinemachine;
using UnityEngine;

public class GeoMapManager : Singleton<GeoMapManager> {

    public OnlineMaps OnlineMapsReff;
    public GameObject vcam;
    [Tooltip("The closest the camera zooms in (m above the map). Closer shows the map's pixels: its tiles stop at about zoom 19-20.")]
    public float MinVcamHeight = 200f;
    [Tooltip("The furthest the camera zooms out to fit a big model (m above the map).")]
    public float MaxVcamHeight = 20000f;
    [Tooltip("The map's size against what the camera sees, so its edge isn't seen")]
    public float MapOversize = 1.25f;
    [Tooltip("The map's pixels on its longer side, whatever its size: what it costs to draw and download")]
    public int MapPixels = 2048;
    GeoMapLocalizationManager _localizationManager;
    int _equator = 40075000;
    float _previousZoomValue;
    float _maxVcamHeight; // the vcam's starting height, its height when there's no model
    bool _orthographic;   // the vcam's lens is orthographic (only while the map shows, see Update)

    const double EarthCircumference = 40075016.686; // m along the equator, 2^zoom tiles of 256 px around it
    const double Deg2Rad = Math.PI / 180.0;
    OnlineMapsTileSetControl MapControl => OnlineMapsReff.GetComponent<OnlineMapsTileSetControl>();

    protected override void Awake() {
        base.Awake();
        _localizationManager = GeoMapLocalizationManager.Instance;

        OnlineMapsReff.gameObject.SetActive(false);
        if(vcam!=null) {
            _maxVcamHeight = vcam.transform.position.y;
            vcam.SetActive(false);
        }
    }

    /// <summary>
    /// While the map shows, the camera is orthographic: the model then lies on the map without its tall parts leaning
    /// away from the centre. Switched once the blend to the map's vcam has ended (Cinemachine would flip it halfway
    /// through), with the size that frames what the perspective view did at the map's level.
    /// </summary>
    void Update() {
        if (vcam == null || !vcam.activeInHierarchy) return;
        CinemachineVirtualCamera cm = vcam.GetComponent<CinemachineVirtualCamera>();
        float tanHalf = Mathf.Tan(cm.m_Lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        float aboveMap = Mathf.Max(1f, vcam.transform.position.y - OnlineMapsReff.transform.position.y);
        cm.m_Lens.FarClipPlane = aboveMap + 1000f; // the map is seen from up to MaxVcamHeight
        FollowCamera(aboveMap, tanHalf);
        if (!_orthographic) {
            CinemachineBrain brain = Camera.main != null ? Camera.main.GetComponent<CinemachineBrain>() : null;
            if (brain == null || brain.IsBlending || !brain.IsLive(cm)) return;
            _orthographic = true;
            cm.m_Lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
        }
        cm.m_Lens.OrthographicSize = aboveMap * tanHalf;
    }

    /// <summary>
    /// The map covers what the camera sees, with MapPixels pixels on its longer side: as sharp as the screen at any
    /// height, and the same cost whatever the model's size. Resized only when it no longer covers the view, or is
    /// over twice too big, or isn't under the camera; it keeps its scale and the place under the camera.
    /// </summary>
    void FollowCamera(float aboveMap, float tanHalf) {
        float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
        float needZ = 2f * aboveMap * tanHalf, needX = needZ * aspect;
        OnlineMapsTileSetControl control = MapControl;
        Vector2 size = control.sizeInScene;
        Vector3 under = new Vector3(vcam.transform.position.x, OnlineMapsReff.transform.position.y, vcam.transform.position.z);
        Vector2 offset = MapOffset(under); // 0 = the map's centre, +-0.5 = its edges
        bool covers = size.x >= needX && size.y >= needZ;
        bool tooBig = size.x > 2f * MapOversize * needX && size.y > 2f * MapOversize * needZ;
        if (covers && !tooBig && Mathf.Abs(offset.x) < 0.05f && Mathf.Abs(offset.y) < 0.05f) return;

        // What the map shows under the camera, kept through the resize
        WorldToCoords(under, out double lng, out double lat);
        double metersPerUnit = MetersPerUnit(lat);

        int width = MapPixels, height = MapPixels;
        int tile = OnlineMapsUtils.tileSize;
        if (aspect >= 1f) height = Mathf.Clamp(Mathf.RoundToInt(MapPixels / aspect / tile) * tile, tile, MapPixels);
        else width = Mathf.Clamp(Mathf.RoundToInt(MapPixels * aspect / tile) * tile, tile, MapPixels);
        float sizeX = Mathf.Max(needX, needZ * width / height) * MapOversize;
        Vector2 newSize = new Vector2(sizeX, sizeX * height / width); // square pixels

        // The tileset spreads from its transform to -X and +Z: centred under the camera
        Transform t = OnlineMapsReff.transform;
        t.position = under - t.rotation * new Vector3(-newSize.x / 2f, 0f, newSize.y / 2f);
        control.Resize(width, height, newSize);
        ShowCoordinatesAt(under, lat, lng, metersPerUnit);
    }

    // A world point's place on the map, as the map's GetTileByWorldPosition counts it: 0 = centre, +-0.5 = edges.
    // From the map's own settings: its GetCoordsByWorldPosition reads the pixel size only after the next redraw.
    Vector2 MapOffset(Vector3 worldPoint) {
        Transform t = OnlineMapsReff.transform;
        Vector2 size = MapControl.sizeInScene;
        Vector3 local = Quaternion.Inverse(t.rotation) * (worldPoint - t.position);
        return new Vector2(-local.x / size.x - 0.5f, (size.y - local.z) / size.y - 0.5f);
    }

    /// <summary>The coordinates on the map under a world point.</summary>
    public void WorldToCoords(Vector3 worldPoint, out double lng, out double lat) {
        OnlineMaps map = OnlineMapsReff;
        Vector2 r = MapOffset(worldPoint);
        map.GetTilePosition(out double tx, out double ty);
        tx += map.width / (double)OnlineMapsUtils.tileSize * r.x * map.zoomFactor;
        ty -= map.height / (double)OnlineMapsUtils.tileSize * r.y * map.zoomFactor;
        map.projection.TileToCoordinates(tx, ty, map.zoom, out lng, out lat);
    }

    /// <summary>The meters a world unit covers on the map at the latitude; 1 = the models' scale.</summary>
    public double MetersPerUnit(double lat) {
        double pixelsPerUnit = OnlineMapsReff.width / (double)MapControl.sizeInScene.x;
        return pixelsPerUnit * EarthCircumference * Math.Cos(lat * Deg2Rad)
               / (OnlineMapsUtils.tileSize * Math.Pow(2, OnlineMapsReff.floatZoom));
    }

    /// <summary>Back to perspective as the map closes, so the blend back to the free camera is in perspective.</summary>
    void SetPerspective() {
        _orthographic = false;
        if (vcam != null) vcam.GetComponent<CinemachineVirtualCamera>().m_Lens.ModeOverride = LensSettings.OverrideModes.None;
        // The brain leaves the camera's mode as the last override set it
        if (Camera.main != null) Camera.main.orthographic = false;
    }

    /// <summary>
    /// Moves the vcam (looking straight down) on the Y axis only, so the bounds fit in its view with some padding.
    /// It stays between MinVcamHeight and MaxVcamHeight.
    /// </summary>
    public void FocusVcamOnBounds(Bounds bounds, float padding = 1.2f) {
        if (vcam == null) return;

        float tanHalfVertical = Mathf.Tan(vcam.GetComponent<CinemachineVirtualCamera>().m_Lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        float tanHalfHorizontal = tanHalfVertical * Camera.main.aspect;

        // The vcam doesn't move on X/Z, so the bounds' offset from it counts too.
        // Looking down, the screen's horizontal axis is world X and its vertical axis is world Z.
        Vector3 camPos = vcam.transform.position;
        float halfX = (Mathf.Abs(bounds.center.x - camPos.x) + bounds.extents.x) * padding;
        float halfZ = (Mathf.Abs(bounds.center.z - camPos.z) + bounds.extents.z) * padding;
        float distance = Mathf.Max(halfX / tanHalfHorizontal, halfZ / tanHalfVertical);

        camPos.y = Mathf.Clamp(bounds.max.y + distance, MinVcamHeight, MaxVcamHeight);
        vcam.transform.position = camPos;
    }

    /// <summary>
    /// Zooms and moves the map so <paramref name="worldPoint"/> is over lat/lng and a unit covers
    /// <paramref name="metersPerUnit"/> m: 1 is the models' scale, where a geolocated model lies on its place.
    /// </summary>
    public void ShowCoordinatesAt(Vector3 worldPoint, double lat, double lng, double metersPerUnit = 1.0) {
        OnlineMaps map = OnlineMapsReff;
        double pixelsPerUnit = map.width / (double)MapControl.sizeInScene.x;
        map.floatZoom = (float)Math.Log(pixelsPerUnit * EarthCircumference * Math.Cos(lat * Deg2Rad)
                                        / (OnlineMapsUtils.tileSize * metersPerUnit), 2);
        // The map's centre: the point's tile, less its offset from the centre
        Vector2 r = MapOffset(worldPoint);
        map.projection.CoordinatesToTile(lng, lat, map.zoom, out double tx, out double ty);
        tx -= map.width / (double)OnlineMapsUtils.tileSize * r.x * map.zoomFactor;
        ty += map.height / (double)OnlineMapsUtils.tileSize * r.y * map.zoomFactor;
        map.projection.TileToCoordinates(tx, ty, map.zoom, out double centerLng, out double centerLat);
        map.SetPosition(centerLng, centerLat);
    }

    /// <summary>The map at the models' scale (1 unit = 1 m), keeping what is under the world point.</summary>
    public void ShowModelScaleAt(Vector3 worldPoint) {
        WorldToCoords(worldPoint, out double lng, out double lat);
        ShowCoordinatesAt(worldPoint, lat, lng);
    }

    public void ResetVcamHeight() {
        if (vcam == null) return;
        Vector3 camPos = vcam.transform.position;
        camPos.y = _maxVcamHeight;
        vcam.transform.position = camPos;
    }

    public void ActivateGeoLocalization(bool firstOpen = true) {
    //    UIManager.Instance.ShowUI(UIType.GeoLocalizationUI);
        ToggleGeoMap(true);
        GeoMapLocalizationManager.Instance.Setup(firstOpen);
    }

    public void ExitGeoLocalization() {
    //    UIManager.Instance.HideUI(UIType.GeoLocalizationUI);
        ToggleGeoMap(false);
        GeoMapLocalizationManager.Instance.Exit();
        EditorManager.Instance.ChangeState(AppState.Freecam);
    }

    public void LeaveToMenu(Action<bool> onComplete = null) {
        if(MainManagerBase.Instance is EditorManager editorMan) {
            editorMan.ExitEditor((exitSuccess) => {
                onComplete.Invoke(true);
            });
        }

        onComplete.Invoke(false);
        // TO IMPLEMENT PROPERLY

        //UIManager.Instance.HideUI(UIType.GeoLocalizationUI);
        //ToggleGeoMap(false);
        //GeoMapLocalizationManager.Instance.Exit();
        //if (MainManagerBase.Instance is EditorManager editorMgr) {
        //    editorMgr.ExitEditor();
        //}
    }

    public void ZoomMap(float zoomValue) {
        float delta = zoomValue - _previousZoomValue;
        OnlineMapsReff.floatZoom += delta;
        _previousZoomValue = zoomValue;
    }

    public void ResetZoomBaseline(float defaultValue = 0.5f) {
        _previousZoomValue = defaultValue;
    }

    public void ToggleGeoMap() {
        ToggleGeoMap(!OnlineMapsReff.gameObject.activeSelf);
    }

    public void ToggleGeoMap(bool toggleOn) {
        OnlineMapsReff.gameObject.SetActive(toggleOn);
        if (vcam != null) vcam.SetActive(toggleOn);
        if (!toggleOn) SetPerspective();
    }

    public void ToggleGeoMapControl() {
        OnlineMapsReff.GetComponent<OnlineMapsTileSetControl>().enabled = !OnlineMapsReff.GetComponent<OnlineMapsTileSetControl>().enabled;
    }

    public void ToggleGeoMapControl(bool toggleOn) {
        OnlineMapsReff.GetComponent<OnlineMapsTileSetControl>().enabled = toggleOn;
    }

    // Returns maps current map to ground scale as an int (1 : returned value)
    public float GetCurrentMapScale() {
        float size;
        if (OnlineMapsReff.zoom < 5) size = (_equator / (1 << OnlineMapsReff.zoom) * OnlineMapsReff.zoomFactor * OnlineMapsReff.width / OnlineMapsUtils.tileSize);
        else size = (OnlineMapsUtils.DistanceBetweenPoints(OnlineMapsReff.topLeftPosition, OnlineMapsReff.bottomRightPosition).x * 1000);
        return size / OnlineMapsReff.width;
    }

    // Zoom the Geo map to fit the given scale (1 : wanted scale)
    public void ZoomToFitScale(float requiredScale, float threshold = 0.1f) {
        float step = 0.01f;
        OnlineMapsReff.floatZoom = 3f;

        // Currently bruteforcing because i have no idea how else to do it
        while (Mathf.Abs(GetCurrentMapScale() - requiredScale) >= threshold) {
            OnlineMapsReff.floatZoom += step;
            if (OnlineMapsReff.floatZoom > 20) return;
        }
    }

    // Returns Vector2.zero if the project hasn't been geolocated yet (e.g. new project)
    public Vector2 GetCoordinates() {
        GeoLocalizationData data = GeoMapLocalizationManager.Instance?.GetPlacementMapData();
        if (data == null) return Vector2.zero;
        return new Vector2(data.latitude, data.longtitude);
    }

    public SerializableGeoMapManager SerializeManager() {
        return new SerializableGeoMapManager {
            geoData = GeoMapLocalizationManager.Instance.GetPlacementMapData(),
            pendingGeneration = GeoMapLocalizationManager.Instance.PendingGeneration ?? ""
        };
    }

    public void DeserializeManager(SerializableGeoMapManager serializedData) {
        // Null geoData clears data left over from a previously opened project
        GeoMapLocalizationManager.Instance?.InitializeWithPlacementMapData(serializedData?.geoData);
        if (GeoMapLocalizationManager.Instance != null)
            GeoMapLocalizationManager.Instance.PendingGeneration = serializedData?.pendingGeneration;
    }
}
