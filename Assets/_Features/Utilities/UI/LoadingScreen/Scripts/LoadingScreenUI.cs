using System;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// The loading screen (UI Toolkit, UI/LoadingScreen.uxml): a card with a title, a subtitle, a progress bar with its
/// percentage, one line saying what is happening, and a cancel link when the caller gives one.
/// Without a progress the bar runs back and forth. Hide puts everything back to the plain "Načítám…".
/// The Canvas stays because UIBehaviour (UIManager) needs it; it draws nothing.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class LoadingScreenUI : UIBehaviour {

    const string DefaultTitle = "Načítám…";
    const float IndeterminateWidth = 0.3f;    // part of the bar the running segment takes
    const float IndeterminateSeconds = 1.4f;  // one pass of the running segment

    static LoadingScreenUI _instance;

    VisualElement _overlay, _fill, _footer;
    Label _title, _subtitle, _percent, _status;
    Button _cancel;
    Action _onCancel;
    float _progress = -1f; // -1: no progress known, the bar runs
    bool _visible;
    IVisualElementScheduledItem _animation;

    protected override void Awake() {
        base.Awake();
        _instance = this;
    }

    // UIDocument builds its elements when it's enabled (before this, it runs earlier)
    void OnEnable() {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        _overlay = root.Q("overlay");
        _fill = root.Q("fill");
        _title = root.Q<Label>("title");
        _subtitle = root.Q<Label>("subtitle");
        _percent = root.Q<Label>("percent");
        _status = root.Q<Label>("status");
        _cancel = root.Q<Button>("cancel");
        _footer = root.Q("footer");
        _cancel.clicked += () => _onCancel?.Invoke();

        _animation = root.schedule.Execute(AnimateIndeterminate).Every(16);
        ResetContent();
        SetOverlayVisible(_visible);
    }

    public override void Show() {
        base.Show();
        SetOverlayVisible(true);
    }

    public override void Hide() {
        base.Hide();
        SetOverlayVisible(false);
        if (_overlay != null) ResetContent();
    }

    public static bool IsVisible => _instance != null && _instance._visible;

    static bool Ready => _instance != null && _instance._overlay != null;

    /// <summary>
    /// What is being loaded, the line under the bar. With <paramref name="progress01"/> 0-1 the bar shows it too.
    /// WebGL is single threaded: the text only reaches the screen once the caller lets a frame pass.
    /// </summary>
    public static void SetStatus(string text, float progress01 = -1f) {
        if (!Ready) return;
        _instance._status.text = text ?? "";
        if (progress01 >= 0f) SetProgress(progress01);
    }

    /// <summary>The big line on top and the smaller one under it (null or empty hides it).</summary>
    public static void SetTitle(string title, string subtitle = null) {
        if (!Ready) return;
        _instance._title.text = string.IsNullOrEmpty(title) ? DefaultTitle : title;
        _instance._subtitle.text = subtitle ?? "";
        _instance._subtitle.EnableInClassList("dt-hidden", string.IsNullOrEmpty(subtitle));
    }

    /// <summary>Progress 0-1 on the bar and as a percentage; a negative value makes the bar run (unknown progress).</summary>
    public static void SetProgress(float progress01) {
        if (!Ready) return;
        _instance._progress = progress01 < 0f ? -1f : Mathf.Clamp01(progress01);
        _instance.UpdateBar();
    }

    /// <summary>Shows the cancel link calling <paramref name="onCancel"/>; null hides it.</summary>
    public static void SetCancel(Action onCancel, string label = "Zrušit") {
        if (!Ready) return;
        _instance._onCancel = onCancel;
        _instance._cancel.text = label;
        _instance._footer.EnableInClassList("dt-hidden", onCancel == null);
    }

    void ResetContent() {
        SetTitle(DefaultTitle);
        SetStatus("");
        SetProgress(-1f);
        SetCancel(null);
    }

    void SetOverlayVisible(bool visible) {
        _visible = visible;
        if (_overlay == null) return; // set up in OnEnable
        _overlay.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (visible) _animation.Resume(); else _animation.Pause();
    }

    void UpdateBar() {
        bool known = _progress >= 0f;
        _percent.text = known ? $"{Mathf.FloorToInt(_progress * 100f)} %" : "";
        _percent.EnableInClassList("dt-hidden", !known);
        if (known) {
            _fill.style.left = Length.Percent(0);
            _fill.style.width = Length.Percent(_progress * 100f);
        } else {
            _fill.style.width = Length.Percent(IndeterminateWidth * 100f);
        }
    }

    void AnimateIndeterminate() {
        if (_progress >= 0f) return;
        // Slides from just left of the track to just right of it, then starts again
        float t = Time.unscaledTime / IndeterminateSeconds % 1f;
        _fill.style.left = Length.Percent((t * (1f + IndeterminateWidth) - IndeterminateWidth) * 100f);
    }
}
