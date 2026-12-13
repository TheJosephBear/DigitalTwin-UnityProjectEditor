using TMPro;
using UnityEngine;
using UnityEngine.UI;

// The strip the RUR project requires, styled like a map attribution: in the bottom-right corner over the scene,
// the project text and a link to the project's website, on a translucent white background.
// (The RUR logo sits next to the UJEP logo in the top-left badge of the HUDs.)
// It has its own canvas in the Utilities scene, so it stays on every screen (project list, editor, viewer, map)
// above the HUDs and below modals, tooltips and the loading screen.
//
// When the whole text would take too much of the screen width (narrow windows, the 800×600 embed iframe),
// the strip folds to a short text and an (i) button, which unfolds the whole text, wrapped.
// Folding happens only in Play mode: in the editor the strip always shows the whole text, so laying out
// other UI around it doesn't depend on the Game view size, and the scene gets no overrides from it.
[ExecuteAlways]
public class ProjectAttributionBar: MonoBehaviour {
    [SerializeField] private TMP_Text label;
    [SerializeField] private LayoutElement labelLayout;
    [SerializeField] private Button infoButton;
    [SerializeField] private TooltipTrigger infoTooltip;

    [Header("Text")]
    [TextArea(3, 6)]
    [SerializeField] private string fullText = "Platforma Digital Twin UJEP je vytvářena v rámci projektu RUR – Region univerzitě, univerzita regionu (reg. č. CZ.10.02.01/00/22_002/0000210). Oficiální stránky projektu –";
    [Tooltip("Shown instead of the full text when the strip is folded. The link follows it.")]
    [SerializeField] private string shortText = "Projekt RUR ·";
    [SerializeField] private string url = "https://www.rur.ujep.cz";
    [SerializeField] private string linkText = "www.rur.ujep.cz";
    [SerializeField] private Color linkColor = new Color32(0x6A, 0x58, 0xA7, 0xFF);

    [Header("Folding")]
    [Tooltip("The strip folds when the full text would be wider than this share of the screen. " +
             "The full text takes 54 % of a 16:9 screen and 72 % of a 4:3 one (the 800×600 embed iframe).")]
    [SerializeField, Range(0.3f, 1f)] private float maxWidthShare = 0.6f;
    [Tooltip("Width of the unfolded, wrapped text in canvas units; at most 70 % of the screen")]
    [SerializeField, Min(50f)] private float unfoldedTextWidth = 300f;

    private enum State { None, Full, Folded, Unfolded }

    private State _state = State.None;
    private bool _unfoldedByUser;
    private float _fullTextWidth = -1f;
    private float _lastCanvasWidth = -1f;

    public string Url => url;

    private void OnEnable() {
        if (infoButton != null) infoButton.onClick.AddListener(ToggleUnfolded);
        _state = State.None;
        _fullTextWidth = -1f;
        Refresh();
    }

    private void OnDisable() {
        if (infoButton != null) infoButton.onClick.RemoveListener(ToggleUnfolded);
    }

    private void OnValidate() {
        _state = State.None;
        _fullTextWidth = -1f;
    }

    private void Update() {
        Refresh();
    }

    /// <summary>Unfolds or folds the whole text; does nothing while the whole text fits on one line.</summary>
    public void ToggleUnfolded() {
        _unfoldedByUser = !_unfoldedByUser;
        _state = State.None;
        Refresh();
    }

    public void Refresh() {
        if (label == null) return;

        float canvasWidth = CanvasWidth();
        if (_fullTextWidth < 0f) {
            _fullTextWidth = label.GetPreferredValues(FullTextWithLink(), float.PositiveInfinity, float.PositiveInfinity).x;
        }

        bool fits = !Application.isPlaying || _fullTextWidth <= canvasWidth * maxWidthShare;
        State target = fits ? State.Full : (_unfoldedByUser ? State.Unfolded : State.Folded);
        if (target == _state && Mathf.Approximately(canvasWidth, _lastCanvasWidth)) return;

        _state = target;
        _lastCanvasWidth = canvasWidth;
        Apply(target, canvasWidth);
    }

    private void Apply(State state, float canvasWidth) {
        bool unfolded = state == State.Unfolded;

        label.text = state == State.Folded ? shortText + " " + Link() : FullTextWithLink();
        label.textWrappingMode = unfolded ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        if (labelLayout != null) {
            labelLayout.preferredWidth = unfolded ? Mathf.Min(unfoldedTextWidth, canvasWidth * 0.7f) : -1f;
        }

        if (infoButton != null) infoButton.gameObject.SetActive(state != State.Full);
        if (infoTooltip != null && Application.isPlaying) infoTooltip.Content = unfolded ? "Sbalit" : "Zobrazit celý text";
    }

    private string FullTextWithLink() {
        return fullText + " " + Link();
    }

    private string Link() {
        return $"<link=\"{url}\"><color=#{ColorUtility.ToHtmlStringRGB(linkColor)}>{linkText}</color></link>";
    }

    private float CanvasWidth() {
        Canvas canvas = label.canvas != null ? label.canvas.rootCanvas : null;
        return canvas != null ? ((RectTransform)canvas.transform).rect.width : Screen.width;
    }
}
