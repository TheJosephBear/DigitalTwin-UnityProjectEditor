using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Makes the <link="url"> tags of a TextMeshPro text clickable: a click opens the URL in a new browser tab.
// It's a Selectable that counts as interactable only while the pointer is over a link, so CursorManager
// shows the hand over the link and the normal arrow over the rest of the text.
[RequireComponent(typeof(TMP_Text))]
public class TextLinks: Selectable, IPointerClickHandler {
    private TMP_Text _text;
    private TMP_Text Text => _text != null ? _text : (_text = GetComponent<TMP_Text>());

    public override bool IsInteractable() {
        return base.IsInteractable() && Application.isPlaying && LinkAt(Input.mousePosition) != null;
    }

    public void OnPointerClick(PointerEventData eventData) {
        if (eventData.button != PointerEventData.InputButton.Left) return;

        string url = LinkAt(eventData.position);
        if (string.IsNullOrEmpty(url)) return;

        if (WebGLTabOpener.Instance != null) {
            WebGLTabOpener.Instance.OpenLinkInNewTab(url);
        } else {
            Application.OpenURL(url);
        }
    }

    /// <summary>The ID (the URL) of the link at a screen position, or null.</summary>
    private string LinkAt(Vector2 screenPosition) {
        Canvas canvas = Text.canvas;
        if (canvas == null) return null;

        Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        int index = TMP_TextUtilities.FindIntersectingLink(Text, screenPosition, eventCamera);
        return index >= 0 ? Text.textInfo.linkInfo[index].GetLinkID() : null;
    }
}
