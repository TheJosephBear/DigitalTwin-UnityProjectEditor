using TMPro;
using UnityEngine;

public class GeoLocalizationUI : UIBehaviour {

    public GameObject ExitToMenuButton;
    public TextMeshProUGUI InfoTextReff;
    public TMP_InputField ZoomScaleInputFieldReff;
    public Movable Basemapreff; 
    public UISwitcher.UISwitcher LockToggleRef;
    public UnityEngine.UI.Slider OpacitySliderRef;

    [Tooltip("Hidden while a model is generated instead of uploaded (upload, placing, lock, opacity, leave): the generator's own bar replaces them")]
    [SerializeField] GameObject[] _hiddenWhenGenerating;

    bool _firstOpen = false;
    bool _generating = false;
    bool[] _shownBeforeGenerating;

    void Update() {
        // ESC does what the exit button does, unless a popup or file dialog is open (ESC belongs to it then)
        if (!Input.GetKeyDown(KeyCode.Escape)) return;
        if (SimpleFileBrowser.FileBrowser.IsOpen || FindAnyObjectByType<PopUpAreYouSureUI>() != null) return;
        if (LoadingScreenUI.IsVisible) return; // the model is still being prepared
        if (_generating) return; // the generator's bar has its own "back"
        OnExit();
    }

    #region OnClick

    public void OnUploadMap() {
        ModelUploadManager.Instance.AskForModel((ModelAsset createdAsset) =>
            GeoMapLocalizationManager.Instance.UploadMapCoroutine(createdAsset));
        /*
        ModelUploadManager.Instance.AskForModel((createdAsset) => {
            EditorManager.Instance.MapManager.SetBaseMapModel(createdAsset);
            GeoMapLocalizationManager.Instance.Setup();
        });
        */
    }

    public void OnLockGeoMap() {
        GeoMapLocalizationManager.Instance.ToggleLock();
    }

    public void OnPlaceMapModel() {
        GeoMapLocalizationManager.Instance.PlaceMapModel();
    }

    public void OnExit() {
        if (_firstOpen) {
            GeoMapManager.Instance.LeaveToMenu((exitSuccess) => {
                if (exitSuccess) UIManager.Instance.HideUI(UIType.GeoLocalizationUI);
            });
        } else {
            GeoMapManager.Instance.ExitGeoLocalization();
        }
    }

    public void OnLock(bool toggleValue) {
        GeoMapLocalizationManager.Instance.ToggleLock(toggleValue);
    }

    public void OnShowModelScale() {
        GeoMapLocalizationManager.Instance.ShowModelScale();
    }

    public void OnZoomSliderUpdate(float value) {
        GeoMapLocalizationManager.Instance.ZoomMap(value);
    }

    public void OnOpacitySliderUpdate(float value) {
        GeoMapLocalizationManager.Instance.UpdateCloneOpacity(value);
    }


    #endregion

    public void Initialize(bool firstOpen) {
        _firstOpen = firstOpen;
    }

    /// <summary>The map with only the search and the zoom, for picking the area of a model to generate.</summary>
    public void SetGenerateMode(bool generating) {
        if (_generating == generating) return;
        _generating = generating;
        // Each comes back as it was (some are switched on and off by the placing itself)
        if (generating) _shownBeforeGenerating = new bool[_hiddenWhenGenerating.Length];
        for (int i = 0; i < _hiddenWhenGenerating.Length; i++) {
            GameObject go = _hiddenWhenGenerating[i];
            if (go == null) continue;
            if (generating) {
                _shownBeforeGenerating[i] = go.activeSelf;
                go.SetActive(false);
            } else {
                go.SetActive(_shownBeforeGenerating[i]);
            }
        }
    }

    public void ToggleExitToMenuButtonVisibility(bool toggleOn) {
        ExitToMenuButton.SetActive(toggleOn);
    }

    // The slider shows the copy's opacity (it starts at the manager's ModelTransparency, not at the slider's own value)
    public void SetOpacityVisual(float opacity) {
        if (OpacitySliderRef != null) OpacitySliderRef.SetValueWithoutNotify(opacity);
    }

    public void ChangeLockVisual(bool toggleOn) {
        LockToggleRef.SetWithoutNotify(toggleOn);
    }

    public void PrintInfo(string text) {
        InfoTextReff.text = text;
    }

    public void ZoomToScale() {
        float zoomScale;
        if (float.TryParse(ZoomScaleInputFieldReff.text, out zoomScale)) {
            GeoMapManager.Instance.ZoomToFitScale(zoomScale, 1f);
        }
    }
}
