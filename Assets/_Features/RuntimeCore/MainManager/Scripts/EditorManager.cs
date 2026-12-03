using Cinemachine;
using System;
using System.Collections;
using System.Linq;
using UnityEngine;

public class EditorManager : MainManagerBase {

    bool _hasUnsavedChanges = false;
    public bool HasUnsavedChanges => _hasUnsavedChanges;

    int _savesInProgress = 0;
    /// <summary>True while the project data is being uploaded.</summary>
    public bool IsSaving => _savesInProgress > 0;

    /// <summary>Raised when HasUnsavedChanges or IsSaving changes (e.g. to enable/disable the save button).</summary>
    public event Action SaveStateChanged;

    // How often unsaved edits in open panels (survey, pin, view point, FPS settings) are checked for the browser leave warning
    const float LeaveWarningCheckSeconds = 1f;
    const float SavedMessageSeconds = 3f;

    public void ToggleUnsavedChanges(bool unsavedChanges) {
        if (_hasUnsavedChanges == unsavedChanges) return;
        _hasUnsavedChanges = unsavedChanges;
        OnSaveStateChanged();
    }

    /// <summary>
    /// Marks the opened project as changed. Does nothing outside the editor (in the viewer).
    /// </summary>
    public static void MarkProjectUnsaved() {
        if (Instance is EditorManager editorManager) editorManager.ToggleUnsavedChanges(true);
    }

    // Not guarded against a save already uploading: saving on exit must serialize the current state right away
    // (the managers are cleared after it). The save button stays disabled while uploading instead.
    public void SaveProject() {
        _savesInProgress++;

    //    MessageDisplayManager.Instance.DisplayMessage("SaveProject()");
        ProjectManager.Instance.SaveProject(ProjectSerializer.SerializeProject(), (success) => {
            _savesInProgress--;
            if (!success) {
                // Not on the server, ask again on exit
                _hasUnsavedChanges = true;
                if (MessageDisplayManager.Instance != null) MessageDisplayManager.Instance.ShowMessage("Uložení projektu se nezdařilo.");
            } else if (MessageDisplayManager.Instance != null) {
                // The greyed out save button alone doesn't say the save went through
                MessageDisplayManager.Instance.ShowMessage("Projekt byl uložen.", SavedMessageSeconds);
            }
            // This manager may already be destroyed (saved on exit), the leave warning still has to be cleared
            if (this != null) {
                OnSaveStateChanged();
            } else if (_savesInProgress == 0) {
                BrowserLeaveGuard.Set(false);
            }
        });
        _hasUnsavedChanges = false;
        OnSaveStateChanged();
        UpdateProjectPreview();
    }

    void OnSaveStateChanged() {
        UpdateLeaveWarning();
        SaveStateChanged?.Invoke();
    }

    #region Browser leave warning

    void Start() {
        StartCoroutine(LeaveWarningCoroutine());
    }

    void OnDestroy() {
        // Back on the project list there is nothing to lose, unless the last save is still uploading
        if (!IsSaving) BrowserLeaveGuard.Set(false);
    }

    IEnumerator LeaveWarningCoroutine() {
        var wait = new WaitForSecondsRealtime(LeaveWarningCheckSeconds);
        while (true) {
            UpdateLeaveWarning();
            yield return wait;
        }
    }

    /// <summary>
    /// The browser asks before closing the tab, reloading or going back while something would be lost.
    /// </summary>
    void UpdateLeaveWarning() {
        BrowserLeaveGuard.Set(_hasUnsavedChanges || IsSaving || HasUnsavedDrafts());
    }

    // Edits in open panels that have their own save button and aren't in the project yet
    bool HasUnsavedDrafts() {
        if (ActiveState == AppState.Survey && SurveyManager.Instance != null && SurveyManager.Instance.HasUnsavedSurveyChanges()) return true;
        if (PinManager.Instance != null && PinManager.Instance.HasUnsavedPinDraft) return true;
        if (ViewManager.Instance != null && ViewManager.Instance.HasUnsavedViewDraft) return true;
        if (FPSManager.Instance != null && FPSManager.Instance.HasUnsavedUIChanges) return true;
        return false;
    }

    #endregion

    // Proportions of the preview box in the project list (ImageContainer in ProjectListItem.prefab, 163.49 x 104.91),
    // the image fills it without being cropped
    const float PreviewAspect = 163.49f / 104.91f;
    const int PreviewWidth = 1280;
    static readonly int PreviewHeight = Mathf.RoundToInt(PreviewWidth / PreviewAspect);

    // Project list preview = render of the first view, or of the default (starting) view when there are none.
    // Rendered right away, the views are cleared when saving on exit. A preview uploaded by the user is kept.
    void UpdateProjectPreview() {
        RenderTexture rt;
        ViewPoint firstView = ViewManager.Instance != null ? ViewManager.Instance.GetViewPoints().FirstOrDefault() : null;
        if (firstView != null) {
            rt = ViewRenderer.Render(firstView, PreviewWidth, PreviewHeight);
        } else if (CameraManager.Instance != null &&
                   CameraManager.Instance.TryGetFramingPose(MapManager.Instance?.GetBaseMap()?.gameObject, out Vector3 defaultPosition, out Quaternion defaultRotation)) {
            // Same view the project opens with: the whole model in view
            var freeCam = CameraManager.Instance.GetFreeCamVcam()?.GetComponent<CinemachineVirtualCamera>();
            rt = ViewRenderer.Render(defaultPosition, defaultRotation, freeCam != null ? freeCam.m_Lens.FieldOfView : -1f, PreviewWidth, PreviewHeight);
        } else {
            return;
        }

        Texture2D render = ViewRenderer.ToTexture2D(rt);
        if (render == null) return;

        ImageManager.Instance.UpdateGeneratedPreview(ProjectManager.Instance.SelectedProject.ProjectName, render);
        Destroy(render);
    }

    public void ExitEditor(Action<bool> onComplete) {
        if (_hasUnsavedChanges) {
            PopUp.Instance.SaveBeforeExitPopUp((choice) => {
                if (choice == UnsavedChangesChoice.Cancel) return;
                onComplete.Invoke(true);
                StartCoroutine(ExitEditorCoroutine(choice == UnsavedChangesChoice.SaveAndExit));
            });
            onComplete.Invoke(false);
        } else {
            onComplete.Invoke(true);
            StartCoroutine(ExitEditorCoroutine(false));
        }
    }

    IEnumerator ExitEditorCoroutine(bool save) {
     //   UIManager.Instance.ShowUI(UIType.LoadingScreen);

        if(save)
            SaveProject();

        ClearManagers();
        SunManager.Instance.ToggleUI(false);

        // Change scenes
        var loadTask = SceneLoadingManager.Instance.LoadSceneAsync(SceneType.ProjectList);
        while (!loadTask.IsCompleted) {
            yield return null;
        }

    //    UIManager.Instance.HideUI(UIType.LoadingScreen);
        var unloadTask = SceneLoadingManager.Instance.UnLoadSceneAsync(SceneType.Editing);
    }

    void ClearManagers() {
        AssetManager.Instance.ClearManager();
        MapManager.Instance.ClearEverything();
        ViewManager.Instance.ClearEverything();
        if (PinManager.Instance != null) PinManager.Instance.ClearEverything();
        ImageManager.Instance.ClearManager();
    }
}

public enum AppState {
    Initialization,
    Freecam,
    GeoLocalization,
    MultiView,
    ViewActive,
    Survey,
    VariantAdjusting,
    FPS,
    PinPlacing
}
