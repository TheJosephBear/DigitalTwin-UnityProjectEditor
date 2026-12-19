using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Picking the area of a model to generate, over the geolocalization map (UI Toolkit, ModelGenerator.uxml).
/// First the map moves and zooms as usual; "Vybrat území" stops it and the mouse drags a rectangle instead.
/// The rectangle is kept as coordinates, so it stays on its place when the map moves. Generating is ModelGenerationRunner's.
/// </summary>
[RequireComponent(typeof(UIDocument), typeof(ModelGenerationRunner))]
public class ModelGeneratorUI : MonoBehaviour {

    const float MinSideMeters = 50f;   // smaller is a click, not an area
    const float MinDragPixels = 6f;

    const string BrowseHint = "Najděte místo, které chcete vygenerovat, a klikněte na Vybrat území.";
    const string SelectHint = "Tažením myši vyznačte území, které chcete generovat";

    enum Mode { Browse, Select }

    VisualElement _root, _surface, _selection;
    Label _selectionLabel, _hint;
    Button _back, _clear, _select, _generate;
    ModelGenerationRunner _runner;

    Mode _mode;
    GeneratedModelStyle _style;
    bool _open;
    Action _onLeave;

    // The selection: two opposite corners (lng, lat), set once the drag starts
    bool _hasSelection, _dragging;
    Vector2 _dragStartPanel;
    double _lng1, _lat1, _lng2, _lat2;
    float _widthM, _heightM;

    float AreaKm2 => _widthM * _heightM / 1e6f;
    bool SelectionValid => _hasSelection && !_dragging && _widthM >= MinSideMeters && _heightM >= MinSideMeters
                           && AreaKm2 <= ModelGeneratorTexts.MaxAreaKm2(_style);

    void Awake() {
        _runner = GetComponent<ModelGenerationRunner>();
    }

    void OnEnable() {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        _root = root.Q("root");
        _surface = root.Q("surface");
        _selection = root.Q("selection");
        _selectionLabel = root.Q<Label>("selection-label");
        _hint = root.Q<Label>("hint");
        _back = root.Q<Button>("back");
        _clear = root.Q<Button>("clear");
        _select = root.Q<Button>("select");
        _generate = root.Q<Button>("generate");

        _back.clicked += Back;
        _clear.clicked += () => { ClearSelection(); Refresh(); };
        _select.clicked += () => SetMode(Mode.Select);
        _generate.clicked += Generate;

        _surface.RegisterCallback<PointerDownEvent>(OnPointerDown);
        _surface.RegisterCallback<PointerMoveEvent>(OnPointerMove);
        _surface.RegisterCallback<PointerUpEvent>(OnPointerUp);
        _surface.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag());

        _root.style.display = _open ? DisplayStyle.Flex : DisplayStyle.None;
    }

    /// <summary>Shows the area picking for a model of <paramref name="style"/>; <paramref name="onLeave"/> is "← Zpět" from the map browsing (leaving the project).</summary>
    public void Open(GeneratedModelStyle style, Action onLeave) {
        _style = style;
        _onLeave = onLeave;
        _open = true;
        _root.style.display = DisplayStyle.Flex;
        ClearSelection();
        SetMode(Mode.Browse);
    }

    /// <summary>Shows the progress of a generation that already runs (the page was reloaded), or places a finished one.</summary>
    public void Follow(GeneratorJob job, Action onLeave) {
        Open(job.Style, onLeave);
        _runner.Follow(job);
    }

    public void Close() {
        _open = false;
        _runner.Stop();
        if (_root != null) _root.style.display = DisplayStyle.None;
    }

    /// <summary>Back to picking after a cancelled generation, with the selection as it was.</summary>
    public void ShowSelection() {
        SetMode(_hasSelection ? Mode.Select : Mode.Browse);
    }

    /// <summary>Called by the runner when a generation didn't end with a model: the selection is still there to change.</summary>
    public void ShowError(string message) {
        SetMode(_hasSelection ? Mode.Select : Mode.Browse);
        _hint.text = message;
        _hint.EnableInClassList("generator-hint--error", true);
    }

    void Update() {
        if (!_open) return;
        if (Input.GetKeyDown(KeyCode.Escape) && !LoadingScreenUI.IsVisible) Back();
        if (_hasSelection && !_dragging) DrawSelectionFromCoordinates();
    }

    void SetMode(Mode mode) {
        _mode = mode;
        bool select = mode == Mode.Select;
        _surface.EnableInClassList("dt-hidden", !select);
        _select.EnableInClassList("dt-hidden", select);
        _clear.EnableInClassList("dt-hidden", !select);
        _generate.EnableInClassList("dt-hidden", !select);
        // While selecting, the mouse draws instead of moving the map
        GeoMapManager.Instance.ToggleGeoMapControl(!select);
        _hint.text = select ? SelectHint : BrowseHint;
        _hint.EnableInClassList("generator-hint--error", false);
        Refresh();
    }

    void Back() {
        if (_mode == Mode.Select) {
            ClearSelection();
            SetMode(Mode.Browse);
        } else {
            _onLeave?.Invoke();
        }
    }

    void Generate() {
        if (!SelectionValid) return;
        // The server wants the north-west and the south-east corner
        string nw = FormatCorner(Math.Max(_lat1, _lat2), Math.Min(_lng1, _lng2));
        string se = FormatCorner(Math.Min(_lat1, _lat2), Math.Max(_lng1, _lng2));
        _runner.Generate(nw, se, _style);
    }

    static string FormatCorner(double lat, double lng) {
        return lat.ToString("0.0000000", CultureInfo.InvariantCulture) + ", " + lng.ToString("0.0000000", CultureInfo.InvariantCulture);
    }

    #region Drawing the selection

    void OnPointerDown(PointerDownEvent e) {
        if (e.button != 0) return;
        if (!TryGetCoordinates(e.localPosition, out _lng1, out _lat1)) return; // off the map
        _lng2 = _lng1;
        _lat2 = _lat1;
        _dragStartPanel = e.localPosition;
        _dragging = true;
        _hasSelection = true;
        _surface.CapturePointer(e.pointerId);
        DrawSelection(_dragStartPanel, _dragStartPanel);
        _hint.text = SelectHint;
        _hint.EnableInClassList("generator-hint--error", false);
        Refresh();
    }

    void OnPointerMove(PointerMoveEvent e) {
        if (!_dragging) return;
        if (TryGetCoordinates(e.localPosition, out double lng, out double lat)) {
            _lng2 = lng;
            _lat2 = lat;
        }
        DrawSelection(_dragStartPanel, e.localPosition);
        Refresh();
    }

    void OnPointerUp(PointerUpEvent e) {
        if (!_dragging) return;
        bool click = Vector2.Distance(_dragStartPanel, e.localPosition) < MinDragPixels;
        if (_surface.HasPointerCapture(e.pointerId)) _surface.ReleasePointer(e.pointerId);
        EndDrag();
        if (click) ClearSelection();
        Refresh();
    }

    void EndDrag() {
        _dragging = false;
    }

    void ClearSelection() {
        _hasSelection = false;
        _dragging = false;
        _widthM = _heightM = 0f;
        _selection.EnableInClassList("dt-hidden", true);
    }

    // The same as the server counts it (generator_cuzk.rohy)
    void UpdateSize() {
        double north = Math.Max(_lat1, _lat2), south = Math.Min(_lat1, _lat2);
        _widthM = (float)(Math.Abs(_lng2 - _lng1) * 111320.0 * Math.Cos((north + south) / 2.0 * Math.PI / 180.0));
        _heightM = (float)((north - south) * 111200.0);
    }

    void DrawSelection(Vector2 a, Vector2 b) {
        _selection.style.left = Mathf.Min(a.x, b.x);
        _selection.style.top = Mathf.Min(a.y, b.y);
        _selection.style.width = Mathf.Abs(a.x - b.x);
        _selection.style.height = Mathf.Abs(a.y - b.y);
        _selection.EnableInClassList("dt-hidden", false);
    }

    void DrawSelectionFromCoordinates() {
        OnlineMapsTileSetControl control = MapControl;
        if (control == null || _surface.panel == null) return;
        Vector2 a = ScreenToPanel(control.GetScreenPosition(_lng1, _lat1));
        Vector2 b = ScreenToPanel(control.GetScreenPosition(_lng2, _lat2));
        DrawSelection(a, b);
    }

    // Buttons and labels follow the selection
    void Refresh() {
        if (_hasSelection) UpdateSize();
        _clear.SetEnabled(_hasSelection);
        _generate.SetEnabled(SelectionValid);

        if (!_hasSelection) return;
        string area = $"Vybrané území ≈ {FormatArea(AreaKm2)}";
        bool tooLarge = AreaKm2 > ModelGeneratorTexts.MaxAreaKm2(_style);
        bool tooSmall = !_dragging && (_widthM < MinSideMeters || _heightM < MinSideMeters);
        if (tooLarge) area += $" – nejvýš {ModelGeneratorTexts.MaxAreaKm2(_style):0.#} km²";
        else if (tooSmall) area += $" – nejméně {MinSideMeters:0} × {MinSideMeters:0} m";
        _selectionLabel.text = area;
        _selection.EnableInClassList("generator-selection--invalid", tooLarge || tooSmall);
    }

    // Czech number format by hand: WebGL builds may have no culture data
    static string FormatArea(float km2) {
        if (km2 < 0.1f) return (km2 * 1e6f).ToString("#,0", CultureInfo.InvariantCulture).Replace(',', ' ') + " m²";
        return km2.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',') + " km²";
    }

    #endregion

    #region Map and panel coordinates

    static OnlineMapsTileSetControl MapControl =>
        GeoMapManager.Instance != null ? GeoMapManager.Instance.OnlineMapsReff.GetComponent<OnlineMapsTileSetControl>() : null;

    bool TryGetCoordinates(Vector2 panelPosition, out double lng, out double lat) {
        lng = lat = 0;
        OnlineMapsTileSetControl control = MapControl;
        return control != null && control.GetCoords(PanelToScreen(panelPosition), out lng, out lat);
    }

    // Screen: pixels from the bottom left. Panel: the UI's own units from the top left (scaled by the panel settings).
    Vector2 ScreenToPanel(Vector2 screen) {
        return RuntimePanelUtils.ScreenToPanel(_surface.panel, new Vector2(screen.x, Screen.height - screen.y));
    }

    Vector2 PanelToScreen(Vector2 panelPosition) {
        Vector2 origin = RuntimePanelUtils.ScreenToPanel(_surface.panel, Vector2.zero);
        Vector2 unit = RuntimePanelUtils.ScreenToPanel(_surface.panel, new Vector2(100f, 100f)) - origin;
        Vector2 topLeft = new Vector2((panelPosition.x - origin.x) / unit.x * 100f, (panelPosition.y - origin.y) / unit.y * 100f);
        return new Vector2(topLeft.x, Screen.height - topLeft.y);
    }

    #endregion
}
