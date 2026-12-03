using Cinemachine;
using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

public class ViewManager : Singleton<ViewManager> {

    public SceneType SceneToInstantiate = SceneType.Editing;
    public bool ShowAddViewButton = false;
    public GameObject ViewPointPrefab;
    public GameObject ViewPointUIPrefab;
    List<ViewPoint> _viewPoints = new List<ViewPoint>();
    //   List<EditorObjectBase> interestPoints = new List<EditorObjectBase>();
    public Vector3 viewPointSpawnPosition;
    public GameObject cameraViewUI;
    public Camera previewCam;
    [Tooltip("Shift of the preview in the viewer when there's no pin list between it and the view point list (the pin list sits 32.6 units right of the view list on its 1000 wide canvas = 26 units on the preview's 800 wide canvas)")]
    public float NoPinListPreviewOffsetX = -30f;

    RectTransform[] _previewRects;
    Vector2[] _previewRectPositions;

    ViewPointUI _viewPointUIInstance;
    ViewPoint _activeViewPoint;
    ViewMovingManager _viewMovingScript;
    public bool isActivelyShowingCam = false;
    public bool isViewMovingActive = false;

    /// <summary>The edited view point has changes not confirmed with its save button.</summary>
    public bool HasUnsavedViewDraft => _viewMovingScript != null && _viewMovingScript.HasUnsavedDraft;

    [System.Serializable]
    public class OnViewAdded : UnityEvent<ViewPoint> { }
    public OnViewAdded OnViewPointAddedEvent;

    protected override void Awake() {
        base.Awake();
        _viewMovingScript = GetComponent<ViewMovingManager>();
    }

    void OnEnable() {
        if (_viewPointUIInstance == null && SceneLoadingManager.Instance != null) InitializeUI();
        ToggleCameraPreview(false);
    }

    void InitializeUI() {
        _viewPointUIInstance = SceneLoadingManager.Instance.InstantiateObjectInScene(ViewPointUIPrefab, SceneToInstantiate).GetComponent<ViewPointUI>();
        _viewPointUIInstance.Initialize(this, ShowAddViewButton);
    }

    #region View moving

    public void StartViewMoving() {
        ActivateViewPoint();
        ToggleViewPointUI(true);
        _viewMovingScript.StartViewMoving(_activeViewPoint);
        isViewMovingActive = true;
    }

    /// <param name="onExited">Called once the view point is left (not when the user chose to stay because of unsaved changes)</param>
    public void ExitViewMoving(bool save, string message = "Neuložené změny, chcete odejít?", Action onExited = null) {
        _viewMovingScript.ExitViewMoving(save, message, (success) => {
            if (!success) return;

            StartCoroutine(WaitForCinemachineBlendCoroutine()); // TODO: please do this differently
            MoveMainCamToActiveViewPoint();
            DeactivateViewPoint();
            _viewPointUIInstance.OnExitMoving();
            (EditorManager.Instance as EditorManager).ToggleUnsavedChanges(true);
            MainManagerBase.Instance.ChangeState(AppState.Freecam);
            onExited?.Invoke();
        });
    }

    // The blending time glitches out certain functionalities
    IEnumerator WaitForCinemachineBlendCoroutine() {
        yield return new WaitForSeconds(0.01f);

        while (FindAnyObjectByType<CinemachineBrain>().IsBlending) {
            yield return null;
        }

        isViewMovingActive = false;
    }

    #endregion

    #region View point management

    public GameObject CreateNewViewPoint(bool updateUI = true, bool deserialization = false) {
        if (SceneLoadingManager.Instance == null) {
            Debug.LogError("DEBUG: SceneLoadingManager.Instance is NULL!");
            return null;
        }

        if (ViewPointPrefab == null) {
            return null;
        }

        if(!deserialization) (EditorManager.Instance as EditorManager).ToggleUnsavedChanges(true);

        Vector3 spawnPos = Vector3.zero;
        Quaternion spawnRot = Quaternion.identity;

        if (CameraManager.Instance != null) {
            var freecam = CameraManager.Instance.GetFreeCamTransform();
            if (freecam != null) {
                spawnPos = freecam.position;
                spawnRot = freecam.rotation;
            }
        }

        GameObject spawnedObj = SceneLoadingManager.Instance.InstantiateObjectInScene(ViewPointPrefab, spawnPos, SceneToInstantiate);
        if (spawnedObj == null) {
            return null;
        }

        ViewPoint newInterestPoint = spawnedObj.GetComponent<ViewPoint>();
        if (newInterestPoint == null) {
            return spawnedObj; // Return anyway so we don't crash, but error is logged
        }

        //    newInterestPoint.SetName("Default view point name " + newInterestPoint.ID);
        newInterestPoint.SetName("Pohled " + (_viewPoints.Count + 1).ToString());
        newInterestPoint.transform.rotation = spawnRot;
        newInterestPoint.Deactivate();

        _viewPoints.Add(newInterestPoint);
        if (updateUI) _viewPointUIInstance.UpdateViewButtonList();

        if (OnViewPointAddedEvent != null) {
            OnViewPointAddedEvent.Invoke(newInterestPoint);
        } else {
            Debug.LogWarning("OnViewPointAddedEvent is null");
        }

        return newInterestPoint.gameObject;
    }

    public void DeleteViewPoint(ViewPoint viewPoint) {
        PopUp.Instance.AreYouSurePopUp((sure) => {
            if (sure) {
                if(viewPoint == _activeViewPoint) {
                    _activeViewPoint = null;
                }
                // The preview cam may be parented to this view point, it would get destroyed with it
                ToggleCameraPreview(false);
                _viewPoints.Remove(viewPoint);
                Destroy(viewPoint.gameObject);
                _viewPointUIInstance.UpdateViewButtonList();
            }
        }, $"Chcete smazat pohled {viewPoint.Name}?");
    }

    public void SetActiveViewPoint(ViewPoint vp) {
        DeactivateViewPoint();
        _activeViewPoint = vp;
        //    ToggleCameraPreview(true);
    }

    public ViewPoint GetActiveViewPoint() {
        return _activeViewPoint;
    }

    public List<ViewPoint> GetViewPoints() {
        return _viewPoints;
    }

    public ViewPoint GetViewPointByID(string id) {
        return _viewPoints.Find(vp => vp.ID == id);
    }

    #endregion

    #region UI management

    /// <param name="viewPoint">View point to preview, the active one when null. Previewing doesn't change the active view point.</param>
    public void ToggleCameraPreview(bool toggleOn, ViewPoint viewPoint = null) {
        print($"Toggle preview function, toggleOn {toggleOn}");
        print($"Toggle preview function, cameraViewUI {cameraViewUI}");
        print($"Toggle preview function, previewCam {previewCam}");
        print($"Toggle preview function, _activeViewPoint {_activeViewPoint}");

        if (cameraViewUI == null || previewCam == null) return;

        if (toggleOn) {
            ViewPoint target = viewPoint != null ? viewPoint : _activeViewPoint;
            if (target == null) return;
            // Move the camera to the current vcam - must be continous so child
            previewCam.transform.SetParent(target.gameObject.transform);
            previewCam.transform.localPosition = new Vector3(0, 0, 0);
            previewCam.transform.rotation = target.transform.rotation;

            TextMeshProUGUI nameText = cameraViewUI.GetComponentInChildren<TextMeshProUGUI>(true);
            if (nameText != null) nameText.text = target.Name;

            // Viewer without pins has no pin list, so the preview goes right next to the view point list
            bool pinListShown = !(MainManagerBase.Instance is ViewingManager)
                || (PinManager.Instance != null && PinManager.Instance.HasPinUI && PinManager.Instance.GetPins().Count > 0);
            SetPreviewOffsetX(pinListShown ? 0f : NoPinListPreviewOffsetX);
        } else {
            previewCam.transform.SetParent(gameObject.transform);
        }
        // Toggle UI and cam
        cameraViewUI.SetActive(toggleOn);
        previewCam.gameObject.SetActive(toggleOn);
    }

    void SetPreviewOffsetX(float offsetX) {
        if (_previewRects == null) {
            // The preview's parts (image, name) are direct children of the preview canvas
            _previewRects = new RectTransform[cameraViewUI.transform.childCount];
            _previewRectPositions = new Vector2[_previewRects.Length];
            for (int i = 0; i < _previewRects.Length; i++) {
                _previewRects[i] = (RectTransform)cameraViewUI.transform.GetChild(i);
                _previewRectPositions[i] = _previewRects[i].anchoredPosition;
            }
        }

        for (int i = 0; i < _previewRects.Length; i++) {
            _previewRects[i].anchoredPosition = _previewRectPositions[i] + new Vector2(offsetX, 0f);
        }
    }

    public void ToggleViewPointUI(bool show) {
        _viewPointUIInstance.gameObject.SetActive(show);
    }

    public void ResetHUDHighlight() {
        _viewPointUIInstance.ResetButtonsVisual();
    }

    #endregion

    public void MoveMainCamToActiveViewPoint() {
        GameObject freeCam = CameraManager.Instance.GetFreeCamVcam();
        freeCam.transform.position = _activeViewPoint.transform.position;
        freeCam.transform.rotation = _activeViewPoint.transform.rotation;
    }

    public void ActivateViewPoint() {
        if (_activeViewPoint == null) return;
        isActivelyShowingCam = true;
        _activeViewPoint?.Activate();
    }

    public void DeactivateViewPoint() {
        if (_activeViewPoint == null) return;
        MoveMainCamToActiveViewPoint();
        isActivelyShowingCam = false;
        _activeViewPoint?.Deactivate();
    }

    public void ClearEverything() {
        ExitViewMoving(false);
        SetActiveViewPoint(null);
        ToggleCameraPreview(false); // move the preview cam out of the view points before they're destroyed
        Utilities.DestroyAllGameObjects(_viewPoints);
        _viewPointUIInstance.ClearViewButtonList();
    }

    #region Serialization

    public List<SerializableViewPoint> GetSerializedViewPointsList() {
        List<SerializableViewPoint> list = new List<SerializableViewPoint>();

        foreach (ViewPoint vp in _viewPoints) {
            list.Add(vp.Serialize());
        }

        return list;
    }

    public SerializableViewPointManager Serialize() {
        List<SerializableViewPoint> serializablePoints = new List<SerializableViewPoint>();
        foreach (var interestPoint in _viewPoints) {
            SerializableViewPoint instantiated = interestPoint.Serialize();
            serializablePoints.Add(instantiated);
        }

        SerializableViewPointManager serializedManager = new SerializableViewPointManager {
            ViewPoints = serializablePoints
        };
        return serializedManager;
    }

    public void Deserialize(SerializableViewPointManager serializedManager) {
        if (serializedManager == null || serializedManager.ViewPoints == null) {
            Debug.Log("Interest point _manager deserialization failed: Source data is null");
            return;
        }

        foreach (var serializedInterestPoint in serializedManager.ViewPoints) {

            GameObject vpObject = CreateNewViewPoint(deserialization: true);

            if (vpObject == null) {
                continue;
            }

            ViewPoint iPoint = vpObject.GetComponent<ViewPoint>();
            if (iPoint == null) {
                continue;
            }

            iPoint.Deserialize(serializedInterestPoint);
        }
    }

    #endregion

}

