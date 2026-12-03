using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ProjectExportUI : MonoBehaviour {

    public TMP_InputField IframeTextFieldReff;
    public TMP_InputField URLTextFieldReff;

    [Header("Copy buttons")]
    public Image CopyIframeIcon;
    public Image CopyURLIcon;
    public Sprite CopySprite;
    public Sprite CopiedSprite;
    [SerializeField] float copiedFeedbackSeconds = 1.5f;
    [SerializeField] string copyTooltip = "Kopírovat do schránky";
    [SerializeField] string copiedTooltip = "Zkopírováno";

    Coroutine _iframeFeedback;
    Coroutine _urlFeedback;

    public void FillTextFields(string iframeString, string urlString) {
        IframeTextFieldReff.text = iframeString;
        URLTextFieldReff.text = urlString;
    }

    public void CopyIframe() {
        WebGLClipboard.Copy(IframeTextFieldReff.text);
        ShowCopied(CopyIframeIcon, ref _iframeFeedback);
    }

    public void CopyURL() {
        WebGLClipboard.Copy(URLTextFieldReff.text);
        ShowCopied(CopyURLIcon, ref _urlFeedback);
    }

    public void OpenURLInNewTab() {
        string url = URLTextFieldReff.text;
        if (string.IsNullOrWhiteSpace(url)) return;

        if (WebGLTabOpener.Instance != null) {
            WebGLTabOpener.Instance.OpenLinkInNewTab(url);
        } else {
            Application.OpenURL(url);
        }
    }

    public void CloseWindow() {
        Destroy(this.gameObject);
    }

    void ShowCopied(Image icon, ref Coroutine running) {
        if (icon == null) return;
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(CopiedFeedback(icon));
    }

    // Shows a check mark and "Zkopírováno" in the tooltip for a moment, then puts both back
    IEnumerator CopiedFeedback(Image icon) {
        TooltipTrigger tooltip = icon.GetComponentInParent<TooltipTrigger>();
        if (CopiedSprite != null) icon.sprite = CopiedSprite;
        if (tooltip != null) tooltip.Content = copiedTooltip;

        yield return new WaitForSecondsRealtime(copiedFeedbackSeconds);

        if (CopySprite != null) icon.sprite = CopySprite;
        if (tooltip != null) tooltip.Content = copyTooltip;
    }
}
