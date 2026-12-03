using System.Runtime.InteropServices;

/// <summary>
/// Turns the browser's "Leave site?" confirmation on or off (tab close, reload, Back button).
/// Only does something in a WebGL build.
/// </summary>
public static class BrowserLeaveGuard {

    static bool _enabled;

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void SetLeaveWarning(bool enabled);
#endif

    public static bool IsEnabled => _enabled;

    public static void Set(bool enabled) {
        if (_enabled == enabled) return;
        _enabled = enabled;
#if UNITY_WEBGL && !UNITY_EDITOR
        SetLeaveWarning(enabled);
#endif
    }
}
