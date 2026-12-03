using UnityEngine;
using UnityEngine.UI;

public class EditorHUDui : UIBehaviour, IProjectSettingsListener {

    public UISwitcher.UISwitcher CameraCollisionToggleRef;
    public GameObject MultiviewButton;
    public GameObject FPSEnterButton;
    public GameObject FPSSettingsButton;
    public GameObject SurveyButton;
    [Tooltip("Disabled while there is nothing to save or the project is being saved")]
    public Button SaveButton;

    const float DisabledIconOpacity = 0.4f;
    const string SavedTooltip = "Všechny změny jsou uložené";
    const string SavingTooltip = "Ukládám…";
    EditorManager _subscribedEditorManager;
    TooltipTrigger _saveTooltip;
    string _saveTooltipDefault; // The prefab's text ("Uložit"), shown while there is something to save

    public override void Show() {
        base.Show();
    //    GetComponent<DecorationUI>().ToggleVariantUI(false);
        UIManager.Instance.SetRaycasterFromLatestUI();
    }

    public void OnSettingsChanged(ProjectSettingsSerializable settings) {
        MultiviewButton.SetActive(settings.multiviewAllowed);
        FPSEnterButton.SetActive(settings.firstPersonAllowed);
        FPSSettingsButton.SetActive(settings.firstPersonAllowed);
        SurveyButton.SetActive(settings.surveyAllowed);
    }

    #region Button visual event change

    private void OnEnable() {
        // On scene load the manager may not be awake yet, Start registers again in that case
        if (ProjectSettingsManager.Instance != null)
            ProjectSettingsManager.Instance.AddObserver(this);
        SubscribeToSaveState();
        /*  GlobalSettings.OnSettingsLoadedOrChanged += HandleSettingsUpdated;

          if (GlobalSettings.Instance != null && GlobalSettings.Instance.IsLoaded) {
              HandleSettingsUpdated(GlobalSettings.Instance.Data);
          }*/
    }

    private void Start() {
        if (ProjectSettingsManager.Instance != null)
            ProjectSettingsManager.Instance.AddObserver(this);
        SubscribeToSaveState();
    }

    private void OnDisable() {
        if (ProjectSettingsManager.Instance != null)
            ProjectSettingsManager.Instance.RemoveObserver(this);
        if (_subscribedEditorManager != null) {
            _subscribedEditorManager.SaveStateChanged -= RefreshSaveButton;
            _subscribedEditorManager = null;
        }
        //  GlobalSettings.OnSettingsLoadedOrChanged -= HandleSettingsUpdated;
    }
    /*
    private void HandleSettingsUpdated(GlobalSettings.SettingsData data) {
        CameraCollisionToggleRef.SetWithoutNotify(data.IsCameraCollisionOn);
    }

    public void OnCollisionToggleChangedByUser(bool toggleOn) {
        GlobalSettings.Instance.Set(data => data.IsCameraCollisionOn = toggleOn);
    }
    */
    #endregion

    #region Save button

    // On scene load the manager may not be awake yet in OnEnable, Start subscribes again in that case
    void SubscribeToSaveState() {
        if (_subscribedEditorManager == null && MainManagerBase.Instance is EditorManager editorMgr) {
            _subscribedEditorManager = editorMgr;
            editorMgr.SaveStateChanged += RefreshSaveButton;
        }
        RefreshSaveButton();
    }

    // Disabled = everything is saved (feedback after saving) or a save is uploading (no repeated saves)
    void RefreshSaveButton() {
        if (SaveButton == null) return;
        EditorManager editorMgr = MainManagerBase.Instance as EditorManager;
        bool isSaving = editorMgr != null && editorMgr.IsSaving;
        bool canSave = editorMgr != null && editorMgr.HasUnsavedChanges && !isSaving;
        SaveButton.interactable = canSave;

        // A greyed out button alone doesn't say why, the tooltip does
        if (_saveTooltip == null) {
            _saveTooltip = SaveButton.GetComponentInParent<TooltipTrigger>(true);
            if (_saveTooltip != null) _saveTooltipDefault = _saveTooltip.Content;
        }
        if (_saveTooltip != null)
            _saveTooltip.Content = canSave ? _saveTooltipDefault : isSaving ? SavingTooltip : SavedTooltip;

        // The button tint doesn't reach the icon, a themed icon is dimmed through its opacity
        foreach (ThemedIcon icon in SaveButton.GetComponentsInChildren<ThemedIcon>(true)) {
            if (SaveButton.targetGraphic != null && icon.gameObject == SaveButton.targetGraphic.gameObject) continue;
            icon.Opacity = canSave ? 1f : DisabledIconOpacity;
        }
    }

    #endregion

    #region ButtonFunctions

    public void OnFPSSettings() {
        FPSManager.Instance.ToggleUI(true);
    }

    public void OnMapUpload() {
        // UIManager.Instance.ShowUI(UIType.MapUI);
        MapManager.Instance.ToggleMapUI(true);
    }

    public void OnGeoMap() {
        EditorManager.Instance.ChangeState(AppState.GeoLocalization);
        GeoMapManager.Instance.ActivateGeoLocalization(false);
    }

    public void OnTwoMapView() {
        EditorManager.Instance.ChangeState(AppState.MultiView);

        /*
        //Togle zobrazeniMapy
        if (EditorManager.Instance.EditorModeCurrent == EditorMode.Freecam) {
            EditorManager.Instance.ChangeEditorMode(EditorMode.TwoMaps);
        } else if (EditorManager.Instance.EditorModeCurrent == EditorMode.TwoMaps) {
            EditorManager.Instance.ChangeEditorMode(EditorMode.Freecam);
        }
        */
    }

    public void OnSurvey() {
        EditorManager.Instance.ChangeState(AppState.Survey);

    }

    public void OnOpenViewerTab() {
        // The viewer loads the project from the server, so unsaved changes won't be in it
        if (MainManagerBase.Instance is EditorManager editorMgr && editorMgr.HasUnsavedChanges) {
            PopUp.Instance.AreYouSurePopUp((sure) => {
                if (sure) OpenViewerTab();
            }, "Máte neuložené změny, prohlížeč zobrazí poslední uložený stav projektu. Chcete ho přesto otevřít?");
            return;
        }

        OpenViewerTab();
    }

    void OpenViewerTab() {
        ProjectManager.Instance.GetOpenedProjectExportURL((url) => {
            WebGLTabOpener.Instance.OpenLinkInNewTab(url);
        });
    }

    public void OnSave() {
        if (MainManagerBase.Instance is EditorManager editorMgr) {
            if (editorMgr.IsSaving) return;
            editorMgr.SaveProject();
        }
    }

    public void OnLeave() {
        if (MainManagerBase.Instance is EditorManager editorMgr) {
            editorMgr.ExitEditor((exitSuccess) => { });
        }
    }

    public void OnColissionToggle(bool toggleOn) {
        CameraManager.Instance.ToggleCameraCollision(toggleOn);
    }

    public void OnSettings() {
        ProjectSettingsManager.Instance.ToggleUI(true);
    }

    #endregion

    /*
     
    public void onPrepnoutNaKameru() {
        EditorManager.Instance.ToggleCameraViewMode();
    }

    

    public void onDekorace() {
  //      UIManager.Instance.ShowUI(UIType.DecorationMain);
    }


    /*
    public void onUploadMap() {
        AudioManager.Instance.PlaySound(SoundType.click);
        FileBrowser.ShowLoadDialog(OnFileSelected, null, FileBrowser.PickMode.Files, false, null, "Select OBJ File", "Select");
    }


    public void onAddNewDecoration() {
        AudioManager.Instance.PlaySound(SoundType.click);
        DecorationManager.Instance.CreateNewDecorationPreset();
    }

    public void onSaveProject() {
        AudioManager.Instance.PlaySound(SoundType.click);
        ProjectSaver.Instance.SaveProject();
    }

    public void onLoadProject() {
        AudioManager.Instance.PlaySound(SoundType.click);
        ProjectSaver.Instance.LoadProject();
    }

    

    void OnFileSelected(string[] paths) {
        if (paths.Length > 0) {
            string path = paths[0];
            if (Path.GetExtension(path).ToLower() == ".obj") {
                MapManager.Instance.UploadMapModel(AssetManager.Instance.CreateNewAssetFromFile(path));
            } else {
                PopUp.Instance.ShowPopUpWindow("Please select .obj file!");
            }
        }
    }

    public void AddDecorationPrefabButton(DecorationPreset decoration) {
        GameObject uiDecorButton = Instantiate(UIDecorationPrefabButton.gameObject);
        uiDecorButton.transform.SetParent(DecorationScrollViewPrefab);
        uiDecorButton.transform.localScale = new Vector3(0.8f, 0.8f, 0.8f);
        uiDecorButton.GetComponent<DecorationButton>().Initialize(decoration);
    }

    public void AddDecorationInSceneButton(GameObject decoration) {
        GameObject uiDecorButton = Instantiate(UIDecorationInSceneButton.gameObject);
        uiDecorButton.transform.SetParent(DecorationScrollViewInScene);
        uiDecorButton.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
        uiDecorButton.GetComponent<DecorationInSceneButton>().Initialize(decoration);
    }
    */
}
