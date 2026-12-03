using System;
using UnityEngine;

public class FPSManager: Singleton<FPSManager> {
    [Header("Prefabs & Spawn Settings")]
    [SerializeField] private GameObject uiPrefab;
    [SerializeField] private GameObject playerPrefab;
    [SerializeField] private Vector3 spawnPosition = Vector3.zero;

    [Tooltip("Player height for new projects (and projects that never changed the player settings)")]
    public float InitialPlayerHeight = 1.7f;

    [Header("Fall & Respawn Settings")]
    [Tooltip("Offset from the lowest point of the base map, the player is respawned when falling below it (-60 = 60 units below the map).")]
    [SerializeField] private float fallThresholdY = -10f;
    [Tooltip("Height offset added to the spawn position when respawning/placing.")]
    [SerializeField] private float respawnHeightOffset = 1.0f;

    private FPSUI uiInstance;
    private GameObject playerInstance;
    private Rigidbody playerRigidbody;
    private CharacterController playerController;
    private PlayerSetup playerSetup;
    private bool isInFPSMode = false;
    private float fallY;   // world Y the player respawns below, set when entering FPS mode
    private bool spawnPlaced;   // false until the user places the spawn point by hand
    private bool cursorLockAcquired;   // WebGL: the browser has locked the cursor since entering FPS mode

#if UNITY_WEBGL && !UNITY_EDITOR
    // From Assets/Plugins/PluginsContainer/WebGLPointerLock.jslib
    [System.Runtime.InteropServices.DllImport("__Internal")]
    private static extern bool IsPointerLocked();
#endif

    // Player settings
    // defaultSettings = what the player prefab had before we touched it (filled in Start)
    // currentSettings = what is currently applied / shown in the UI / saved
    // pendingSettings = settings that were loaded before the player existed
    private PlayerSettings defaultSettings = new PlayerSettings();
    private PlayerSettings currentSettings = new PlayerSettings();
    private PlayerSettings pendingSettings;

    public Vector3 SpawnPosition => spawnPosition;
    public PlayerSettings DefaultSettings => defaultSettings.Clone();
    public PlayerSettings CurrentSettings => currentSettings.Clone();

    private void Start() {
        // Instantiate the player up front and keep it inactive
        if (playerPrefab != null) {
            if (SceneLoadingManager.Instance != null) {
                SceneType sceneToLoadInto;
                if (MainManagerBase.Instance is EditorManager) sceneToLoadInto = SceneType.Editing; else sceneToLoadInto = SceneType.Viewing;
                playerInstance = SceneLoadingManager.Instance.InstantiateObjectInScene(playerPrefab, spawnPosition, Quaternion.identity, sceneToLoadInto);
            } else {
                playerInstance = Instantiate(playerPrefab, spawnPosition, Quaternion.identity);
            }

            // Cache references for resetting physics/movement on respawn
            playerRigidbody = playerInstance.GetComponent<Rigidbody>();
            playerController = playerInstance.GetComponent<CharacterController>();
            playerSetup = playerInstance.GetComponent<PlayerSetup>();

            InitializePlayerSettings();

            playerInstance.SetActive(false);
        }
    }

    private void InitializePlayerSettings() {
        if (playerSetup == null) {
            Debug.LogWarning("FPSManager: player prefab has no PlayerSetup component, player settings will not be applied.");
            return;
        }

        // Read the prefab's own values BEFORE anything gets applied
        defaultSettings = playerSetup.Defaults;
        defaultSettings.playerHeight = InitialPlayerHeight;

        // Use settings loaded before the player existed, otherwise the defaults
        PlayerSettings initial = pendingSettings ?? defaultSettings;
        pendingSettings = null;

        ApplySettings(initial);
    }

    private void Update() {
        // ESC key completely exits, resets state, and hides the UI.
        // Only when FPS mode or its UI is open: closing switches to the free cam, which would break other states (e.g. geolocalization)
        bool uiOpen = uiInstance != null && uiInstance.gameObject.activeInHierarchy;
        if (Input.GetKeyDown(KeyCode.Escape) && (isInFPSMode || uiOpen)) {
            RequestCloseUI();
            return;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        // The browser uses the first ESC to release the pointer lock and Unity never gets the key, so losing the lock counts as ESC.
        // Only once the lock was actually acquired: the browser grants it a moment after EnterFPSMode asks for it
        if (isInFPSMode) {
            if (IsPointerLocked()) {
                cursorLockAcquired = true;
            } else if (cursorLockAcquired) {
                RequestCloseUI();
                return;
            }
        }
#endif

        // Check if player falls below the Y threshold while in FPS mode
        if (isInFPSMode && playerInstance != null && playerInstance.activeSelf) {
            if (playerInstance.transform.position.y < fallY) {
                RespawnPlayerAtSpawnPoint();
            }
        }
    }

    #region Player Settings

    /// <summary>
    /// Applies the settings to the player, stores them as the current settings
    /// and refreshes the UI with the (sanitized) values.
    /// </summary>
    public void ApplySettings(PlayerSettings settings) {
        if (settings == null) return;

        PlayerSettings requested = settings.Clone();
        requested.Sanitize();

        if (playerSetup != null) {
            playerSetup.Apply(requested);
            currentSettings = playerSetup.Current;   // sanitized against the real capsule radius etc.
        } else {
            // Player doesn't exist yet (e.g. loading happens before Start): remember for later
            currentSettings = requested;
            pendingSettings = requested.Clone();
        }

        if (uiInstance != null) {
            uiInstance.DisplaySettings(currentSettings);
        }
    }

    public void ResetSettingsToDefault() {
        ApplySettings(defaultSettings);
    }

    /// <summary>Clamps settings the same way ApplySettings would, without applying anything.</summary>
    public PlayerSettings SanitizeSettings(PlayerSettings settings) {
        if (playerSetup != null) return playerSetup.Sanitize(settings);

        PlayerSettings s = settings.Clone();
        s.Sanitize();
        return s;
    }

    private bool confirmationOpen = false;

    /// <summary>The open FPS settings panel has changes not confirmed with its save button.</summary>
    public bool HasUnsavedUIChanges => uiInstance != null && uiInstance.gameObject.activeSelf && uiInstance.HasUnsavedChanges;

    /// <summary>
    /// Closes the FPS UI. Asks for confirmation first if the settings have unsaved changes.
    /// </summary>
    public void RequestCloseUI(Action<bool> result = null) {
        if (confirmationOpen) return;

        if (uiInstance != null && uiInstance.HasUnsavedChanges) {
            confirmationOpen = true;
            PopUp.Instance.AreYouSurePopUp((sure) => {
                confirmationOpen = false;
                if (sure) {
                    uiInstance.DiscardChanges();
                    ResetAndCloseAll();
                }
                result?.Invoke(sure);
            }, "You have unsaved changes. Discard them and close?");
        } else {
            ResetAndCloseAll();
            result?.Invoke(true);
        }
    }

    /// <summary>
    /// Enters FPS mode. Asks for confirmation first if the settings have unsaved changes
    /// (the player always uses the saved settings, unsaved ones are discarded).
    /// </summary>
    public void RequestEnterFPSMode(Action<bool> result = null) {
        if (confirmationOpen) return;

        if (uiInstance != null && uiInstance.HasUnsavedChanges) {
            confirmationOpen = true;
            PopUp.Instance.AreYouSurePopUp((sure) => {
                confirmationOpen = false;
                if (sure) {
                    uiInstance.DiscardChanges();
                    EnterFPSMode();
                }
                result?.Invoke(sure);
            }, "You have unsaved changes. Enter FPS mode with the saved settings instead?");
        } else {
            EnterFPSMode();
            result?.Invoke(true);
        }
    }

    #endregion

    /// <summary>
    /// Resets player position slightly above the spawn point and clears physics momentum.
    /// </summary>
    private void RespawnPlayerAtSpawnPoint() {
        Vector3 targetPosition = spawnPosition + Vector3.up * respawnHeightOffset;

        // Disable CharacterController temporarily to allow position override
        if (playerController != null) {
            playerController.enabled = false;
            playerInstance.transform.position = targetPosition;
            playerController.enabled = true;
        } else {
            playerInstance.transform.position = targetPosition;
        }

        // Reset Rigidbody velocity if using physics movement
        if (playerRigidbody != null) {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
        }
    }

    /// <summary>
    /// Shows or hides the FPS UI canvas. Instantiates on first use.
    /// </summary>
    public void ToggleUI(bool toggleOn) {
        if (uiInstance == null && uiPrefab != null) {
            GameObject instantiatedUI = Instantiate(uiPrefab);
            uiInstance = instantiatedUI.GetComponent<FPSUI>();

            if (uiInstance != null) {
                uiInstance.Initialize(this);   // also shows the current settings
            }
        }

        if (uiInstance != null) {
            uiInstance.gameObject.SetActive(toggleOn);

            if (toggleOn) {
                uiInstance.ShowSpawnVisualAt(spawnPosition);
            } else {
                ResetAndCloseAll();
            }
        }
    }

    /// <summary>
    /// Updates the player's spawn location.
    /// </summary>
    public void SetSpawnPosition(Vector3 position) {
        spawnPosition = position;
        spawnPlaced = true;

        if (playerInstance != null && !isInFPSMode) {
            playerInstance.transform.position = spawnPosition;
        }

        if (uiInstance != null) {
            uiInstance.DisplaySpawnPosition(spawnPosition);
        }
    }

    public bool SpawnPlaced => spawnPlaced;

    /// <summary>
    /// Moves an already placed spawn point along with the map (geolocalization), without showing the FPS UI or the spawn visual.
    /// </summary>
    public void MoveSpawnWithMap(Vector3 position) {
        if (!spawnPlaced) return; // the default spawn isn't tied to the map
        spawnPosition = position;
        if (playerInstance != null && !isInFPSMode) playerInstance.transform.position = spawnPosition;
    }

    /// <summary>
    /// Spawns/Activates the FPS Player and updates UI state.
    /// </summary>
    public void EnterFPSMode() {
        if (playerInstance == null) return;

        // Editor: no spawn point placed yet -> let the user place it first, FPS mode starts right after the click
        if (!spawnPlaced && MainManagerBase.Instance is EditorManager) {
            ToggleUI(true);
            if (uiInstance != null) {
                uiInstance.EnterPlacingModeThenFPS();
                return;
            }
        }

        isInFPSMode = true;

        // The map doesn't move during FPS mode, so its lowest point is measured once here (no base map -> world 0)
        GameObject baseMap = MapManager.Instance != null ? MapManager.Instance.GetBaseMap()?.gameObject : null;
        float lowestMapY = baseMap != null && FileLoadingManager.TryCalculateBounds(baseMap, out Bounds mapBounds) ? mapBounds.min.y : 0f;
        fallY = lowestMapY + fallThresholdY;

        // Hide the spawn visual when entering FPS mode
        ToggleUI(true);
        if (uiInstance != null) {
            uiInstance.HideSpawnVisual();
            uiInstance.ShowFPSModeView();
        }

        // Re-apply so the player always starts standing with the current settings
        if (playerSetup != null) playerSetup.Apply(currentSettings);

        RespawnPlayerAtSpawnPoint();
        playerInstance.SetActive(true);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        MainManagerBase.Instance?.ChangeState(AppState.FPS);
    }

    /// <summary>
    /// Deactivates player, exits placing mode, hides UI, and resets mouse cursor.
    /// </summary>
    public void ResetAndCloseAll() {
        isInFPSMode = false;
        cursorLockAcquired = false;

        if (playerInstance != null) {
            playerInstance.SetActive(false);
        }

        if (uiInstance != null) {
            uiInstance.ExitPlacingMode();
            uiInstance.HideSpawnVisual();
            uiInstance.gameObject.SetActive(false);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        MainManagerBase.Instance?.ChangeState(AppState.Freecam);
    }

    #region Serialization

    public SerializableFPSManager Serialize() {
        SerializableFPSManager serialized = new SerializableFPSManager();
        serialized.SpawnPosition = this.spawnPosition;
        serialized.SpawnPlaced = spawnPlaced;

        // Only store the settings if they differ from the prefab defaults,
        // so untouched players keep following the prefab.
        serialized.Settings = currentSettings.ApproximatelyEquals(defaultSettings)
            ? null
            : currentSettings.Clone();

        return serialized;
    }

    public void Deserialize(SerializableFPSManager serializedManager) {
        if (serializedManager == null) return;

        SetSpawnPosition(serializedManager.SpawnPosition);
        // Older saves have no flag, a spawn point away from the origin was placed by hand
        spawnPlaced = serializedManager.SpawnPlaced || serializedManager.SpawnPosition != Vector3.zero;

        // No stored settings (untouched or old save) -> prefab defaults
        PlayerSettings loaded = serializedManager.Settings;

        if (loaded == null && playerSetup == null) {
            // Player not created yet: Start() will fall back to the defaults on its own
            pendingSettings = null;
            return;
        }

        ApplySettings(loaded ?? defaultSettings);
    }

    #endregion
}
