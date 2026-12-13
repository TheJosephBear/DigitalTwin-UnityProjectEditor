using System;
using System.Collections;
using UnityEngine;

public class SunManager: Singleton<SunManager> {
    // How often the sun follows the real clock while "Aktuální datum a čas" is on
    private const float LiveTimeRefreshSeconds = 15f;

    [Header("References")]
    [SerializeField] private GameObject _uiPrefab;
    [SerializeField] private SunIRL _sunIRL;
    [SerializeField] private Transform _canvasParent;

    private GameObject _uiInstance;
    private SunIRLUI _uiScript;

    // Sun time shown while the project is placed on the geo map, so the model is lit and the map readable
    private const int GeoMapHour = 13;
    private const int GeoMapMinute = 0;

    private bool _useCurrentTime;
    private Coroutine _liveTimeRoutine;

    // While on the geo map the sun shows GeoMapHour; the project's own time is kept here and restored afterwards
    private bool _geoMapTimeActive;
    private DateTime _timeBeforeGeoMap;

    protected override void Awake() {
        base.Awake();
        if (_sunIRL == null)
            _sunIRL = FindFirstObjectByType<SunIRL>();
    }

    private void OnDisable() {
        StopLiveTime();
    }

    public void ToggleUI(bool toggleOn) {
        if (_uiInstance == null) {
            InstantiateUI();
        } else {
            _uiInstance.SetActive(toggleOn);
        }
    }

    private void InstantiateUI(bool applyDefaults = true) {
        if (_uiPrefab == null) {
            Debug.LogError("SunManager: UIPrefab reference is missing!");
            return;
        }

        if (_uiInstance == null) {
            _uiInstance = Instantiate(_uiPrefab, _canvasParent != null ? _canvasParent : transform);
            _uiScript = _uiInstance.GetComponent<SunIRLUI>();
        }

        if (_uiScript != null) {
            _uiScript.Initialize(this, applyDefaults);
        } else {
            Debug.LogError("SunManager: UIPrefab does not contain a SunIRLUI component!");
        }
    }

    #region Relay Methods to SunIRL

    // Latitude, longitude the sun is calculated for
    public Vector2 Coordinates => _sunIRL != null ? new Vector2(_sunIRL.Latitude, _sunIRL.Longitude) : Vector2.zero;

    public void UpdateCoordinates(float latitude, float longitude) {
        if (_sunIRL != null)
            _sunIRL.SetCoordinates(latitude, longitude);
    }

    /// <summary>
    /// The project was placed on the map: the sun and the coordinate fields move to the new location.
    /// </summary>
    public void SetGeoCoordinates(float latitude, float longitude) {
        UpdateCoordinates(latitude, longitude);
        _uiScript?.SetCoordinateValues(latitude, longitude);
    }

    public void UpdateDate(uint year, uint month, uint day) {
        if (_sunIRL != null) {
            _sunIRL.SetYear(year);
            _sunIRL.SetMonth(month);
            _sunIRL.SetDay(day);
        }
    }

    /// <summary>Dawn, sunrise, sunset and dusk on a local date, at the sun's location.</summary>
    public SunTimes GetSunTimes(DateTime date) {
        return _sunIRL != null ? _sunIRL.GetSunTimes(date) : default;
    }

    /// <summary>Sun elevation in degrees at a local wall-clock time, at the sun's location.</summary>
    public float GetSunElevation(DateTime localTime) {
        return _sunIRL != null ? _sunIRL.GetElevation(localTime) : 0f;
    }

    public void UpdateTime(uint hour, uint minute) {
        if (_sunIRL != null) {
            _sunIRL.SetHour(hour);
            _sunIRL.SetMinute(minute);
        }
    }

    #endregion

    #region Current Time

    public bool UseCurrentTime => _useCurrentTime;

    /// <summary>
    /// Turns the "Aktuální datum a čas" mode on/off. While on, the sun follows the real clock;
    /// turning it off keeps the last applied time as a fixed value.
    /// </summary>
    public void SetUseCurrentTime(bool useCurrentTime) {
        _useCurrentTime = useCurrentTime;

        // On the geo map the sun stays at GeoMapHour; the live clock takes over once the map is left
        if (useCurrentTime && !_geoMapTimeActive) {
            ApplyCurrentTime();
            if (_liveTimeRoutine == null && isActiveAndEnabled)
                _liveTimeRoutine = StartCoroutine(LiveTimeCoroutine());
        } else {
            StopLiveTime();
        }
    }

    private IEnumerator LiveTimeCoroutine() {
        var wait = new WaitForSecondsRealtime(LiveTimeRefreshSeconds);
        while (_useCurrentTime) {
            yield return wait;
            ApplyCurrentTime();
        }
        _liveTimeRoutine = null;
    }

    private void StopLiveTime() {
        if (_liveTimeRoutine != null) {
            StopCoroutine(_liveTimeRoutine);
            _liveTimeRoutine = null;
        }
    }

    private void ApplyCurrentTime() {
        if (_sunIRL == null || _geoMapTimeActive) return;

        DateTime now = _sunIRL.GetCurrentLocalTime();
        _sunIRL.SetDate(now);
        _uiScript?.SetDateTimeValues(now.Year, now.Month, now.Day, now.Hour, now.Minute);
    }

    #endregion

    #region Geo Map Time

    /// <summary>
    /// Entering the geo map: the sun moves to GeoMapHour on the project's date, so the model is lit
    /// and the map can be seen. The project's own time (and the sun UI) stay untouched.
    /// </summary>
    public void BeginGeoMapTime() {
        if (_sunIRL == null || _geoMapTimeActive) return;

        _timeBeforeGeoMap = _sunIRL.GetDateTime();
        _geoMapTimeActive = true;
        StopLiveTime();
        _sunIRL.SetDate(_timeBeforeGeoMap.Date.AddHours(GeoMapHour).AddMinutes(GeoMapMinute));
    }

    /// <summary>Leaving the geo map: the project's own time comes back (or the live clock, if it was on).</summary>
    public void EndGeoMapTime() {
        if (!_geoMapTimeActive) return;
        _geoMapTimeActive = false;
        if (_sunIRL == null) return;

        if (_useCurrentTime) {
            SetUseCurrentTime(true);
        } else {
            _sunIRL.SetDate(_timeBeforeGeoMap);
        }
    }

    #endregion

    public SerializableSun Serialize() {
        SerializableSun serializedSun = _sunIRL.Serialize();
        serializedSun.useCurrentTime = _useCurrentTime;

        // Saved while on the geo map (e.g. save and exit from there): keep the project's own time, not GeoMapHour
        if (_geoMapTimeActive) {
            serializedSun.year = _timeBeforeGeoMap.Year;
            serializedSun.month = _timeBeforeGeoMap.Month;
            serializedSun.day = _timeBeforeGeoMap.Day;
            serializedSun.hour = _timeBeforeGeoMap.Hour;
            serializedSun.minute = _timeBeforeGeoMap.Minute;
        }
        return serializedSun;
    }

    public void Deserialize(SerializableSun serializedSun, Vector2 geoCoordinates) {
        // A newly opened project brings its own time; nothing from a previous geo map visit is restored over it
        _geoMapTimeActive = false;

        // A project that never saved its sun (freshly created, or saved before the sun existed) comes back
        // as null or zeroed by JsonUtility; start it at the moment it was opened, i.e. its creation time.
        bool isFreshProject = serializedSun == null || serializedSun.year == 0;

        if (isFreshProject) {
            _sunIRL.SetDate(_sunIRL.GetCurrentLocalTime());
            // Also 0, 0 for a project not placed on the map, so it doesn't keep the previous project's location
            _sunIRL.SetCoordinates(geoCoordinates.x, geoCoordinates.y);
        } else {
            _sunIRL.Deserialize(serializedSun, geoCoordinates);
        }

        InstantiateUI(applyDefaults: false);
        ToggleUI(false);

        // Mirror the sun's actual (validated) state rather than the raw saved values
        DateTime sunTime = _sunIRL.GetDateTime();
        _uiScript?.SetUIValues(
            geoCoordinates.x,
            geoCoordinates.y,
            sunTime.Year,
            sunTime.Month,
            sunTime.Day,
            sunTime.Hour,
            sunTime.Minute
        );

        bool useCurrentTime = !isFreshProject && serializedSun.useCurrentTime;
        _uiScript?.SetCurrentTimeToggle(useCurrentTime);
        SetUseCurrentTime(useCurrentTime);
    }
}
