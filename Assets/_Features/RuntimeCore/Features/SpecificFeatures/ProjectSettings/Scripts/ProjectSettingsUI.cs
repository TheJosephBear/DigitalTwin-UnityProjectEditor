using UISwitcher;
using UnityEngine;

public class ProjectSettingsUI: MonoBehaviour {

    ProjectSettingsManager _manager;
    public UISwitcher.UISwitcher CollToggleRef;
    public UISwitcher.UISwitcher FPSToggleRef;
    public UISwitcher.UISwitcher MultiviewToggleRef;
    public UISwitcher.UISwitcher SurveyToggleRef;

    public void Initialize(ProjectSettingsManager manager) {
        _manager = manager;
        CollToggleRef.SetWithoutNotify(manager.ViewerCameraCollision);
        FPSToggleRef.SetWithoutNotify(manager.FirstPersonAllowed);
        MultiviewToggleRef.SetWithoutNotify(manager.MultiviewAllowed);
        SurveyToggleRef.SetWithoutNotify(manager.SurveyAllowed);
    }

    // The setters are also used while loading, so only these user actions mark the project unsaved
    public void OnCamCollision(bool val) {
        _manager.ViewerCameraCollision = val;
        EditorManager.MarkProjectUnsaved();
    }

    public void OnFPS(bool val) {
        _manager.FirstPersonAllowed = val;
        EditorManager.MarkProjectUnsaved();
    }

    public void OnMultiview(bool val) {
        _manager.MultiviewAllowed = val;
        EditorManager.MarkProjectUnsaved();
    }

    public void OnSurvey(bool val) {
        _manager.SurveyAllowed = val;
        EditorManager.MarkProjectUnsaved();
    }

    public void OnX() {
        _manager.ToggleUI(false);
    }
}
