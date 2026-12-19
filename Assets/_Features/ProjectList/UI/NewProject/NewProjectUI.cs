using System;
using UnityEngine;
using UnityEngine.UIElements;

public enum NewProjectSource {
    Upload,
    GenerateColored,
    GenerateAerial,
}

/// <summary>
/// After the name of a new project: upload an own model, or generate one (then its look). UI Toolkit, NewProject.uxml.
/// "← Zpět" goes a page back, from the first page it cancels (the callback gets null). Escape does the same.
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class NewProjectUI : MonoBehaviour {

    VisualElement _overlay, _pageSource, _pageStyle;
    Label _sourceTitle;
    Action<NewProjectSource?> _onChosen;

    void OnEnable() {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        _overlay = root.Q("overlay");
        _pageSource = root.Q("page-source");
        _pageStyle = root.Q("page-style");
        _sourceTitle = root.Q<Label>("source-title");

        root.Q("choice-upload").RegisterCallback<ClickEvent>(_ => Choose(NewProjectSource.Upload));
        root.Q("choice-generate").RegisterCallback<ClickEvent>(_ => ShowPage(style: true));
        root.Q("choice-aerial").RegisterCallback<ClickEvent>(_ => Choose(NewProjectSource.GenerateAerial));
        root.Q("choice-colored").RegisterCallback<ClickEvent>(_ => Choose(NewProjectSource.GenerateColored));
        root.Q<Button>("back").clicked += Back;
        root.RegisterCallback<KeyDownEvent>(e => { if (e.keyCode == KeyCode.Escape) Back(); }, TrickleDown.TrickleDown);

        _overlay.style.display = _onChosen != null ? DisplayStyle.Flex : DisplayStyle.None;
    }

    public void Ask(string projectName, Action<NewProjectSource?> onChosen) {
        _onChosen = onChosen;
        _sourceTitle.text = $"Nový projekt: {projectName}";
        ShowPage(style: false);
        _overlay.style.display = DisplayStyle.Flex;
        _overlay.focusable = true;
        _overlay.Focus(); // for Escape
    }

    void ShowPage(bool style) {
        _pageSource.style.display = style ? DisplayStyle.None : DisplayStyle.Flex;
        _pageStyle.style.display = style ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void Back() {
        if (_onChosen == null) return;
        if (_pageStyle.style.display == DisplayStyle.Flex) ShowPage(style: false);
        else Close(null);
    }

    void Choose(NewProjectSource source) {
        if (_onChosen != null) Close(source);
    }

    void Close(NewProjectSource? result) {
        Action<NewProjectSource?> callback = _onChosen;
        _onChosen = null;
        _overlay.style.display = DisplayStyle.None;
        callback?.Invoke(result);
    }
}
