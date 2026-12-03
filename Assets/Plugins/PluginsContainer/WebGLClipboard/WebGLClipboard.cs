using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// Copies text to the clipboard. In a WebGL build it uses the browser clipboard,
/// because GUIUtility.systemCopyBuffer does not reach the system clipboard there.
/// </summary>
public static class WebGLClipboard {

#if UNITY_WEBGL && !UNITY_EDITOR
    [DllImport("__Internal")]
    private static extern void CopyToClipboard(string text);
#endif

    public static void Copy(string text) {
        if (text == null) return;
#if UNITY_WEBGL && !UNITY_EDITOR
        CopyToClipboard(text);
#else
        GUIUtility.systemCopyBuffer = text;
#endif
    }
}
