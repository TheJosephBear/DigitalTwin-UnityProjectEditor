using UnityEngine;
using UnityEngine.EventSystems;

public class TooltipTrigger: MonoBehaviour, IPointerEnterHandler, IPointerExitHandler {
    [TextArea(2, 5)]
    [SerializeField] private string tooltipContent;

    bool _isHovered;

    /// <summary>The tooltip text. Changing it while hovered updates the shown tooltip.</summary>
    public string Content {
        get => tooltipContent;
        set {
            if (tooltipContent == value) return;
            tooltipContent = value;
            if (_isHovered && TooltipManager.Instance != null)
                TooltipManager.Instance.ShowTooltip(tooltipContent);
        }
    }

    public void OnPointerEnter(PointerEventData eventData) {
        _isHovered = true;
        if (TooltipManager.Instance != null)
            TooltipManager.Instance.ShowTooltip(tooltipContent);
    }

    public void OnPointerExit(PointerEventData eventData) {
        _isHovered = false;
        if (TooltipManager.Instance != null)
            TooltipManager.Instance.HideTooltip();
    }

    private void OnDisable() {
        _isHovered = false;
        // Safety check if the object gets hidden while hovered
        if (TooltipManager.Instance != null)
            TooltipManager.Instance.HideTooltip();
    }
}
