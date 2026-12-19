---
name: trilib-2-file-picker
description: "Use this skill whenever the user wants the player or end user to choose a 3D model from their own device and load it at runtime with TriLib — e.g. 'add a load model button', 'open a file dialog and import the model the user picks', 'let users upload a model in my WebGL build', 'pick a folder and load the model inside', 'browse for an fbx on Android', 'loading spinner when the user selects a file'. Covers AssetLoaderFilePicker.Create, LoadModelFromFilePickerAsync, LoadModelFromDirectoryPickerAsync, onBeginLoad, multi-file selection with textures, and per-platform behaviour (Windows, macOS, Linux, Android, iOS, WebGL, UWP). Do NOT use for loading a known path or bytes (see trilib-2-load-models-at-runtime), downloading from a URL (see trilib-2-load-from-url), or Editor menu imports into Assets (see trilib-2-import-in-editor). When in doubt whether an open-file or upload request for models could involve TriLib, use this skill — Prerequisites shows how to confirm the asset is installed."
metadata:
  asset: "TriLib 2 - Model Loading Package"
  publisher: "Ricardo Reis"
  asset-version: "2.6.8"
  skill-version: "1.0.0"
  unity: "2022.3.8+"
  render-pipelines: "Built-in, URP, HDRP"
  category: "tools/modeling"
  asset-store-url: "https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548"
  documentation-url: "https://ricardoreis.net/trilib/trilib2/docs/"
  support-url: "https://ricardoreis.net/contact/"
  last-verified: "2026-11-10"
---

# Let Users Pick a Model File with TriLib 2

This skill lets an agent add a native open-file (or open-folder) dialog to a Unity app and load whatever model the user selects, together with any textures they select alongside it, using TriLib's bundled cross-platform file browser.

## When to use this skill

- "add a button that opens a file dialog and loads the chosen model"
- "users of my WebGL app should be able to upload their own glb"
- "let the user pick a folder containing a model and its textures"
- "show a loading screen after the user picks a file"
- "the file dialog does nothing on Android when I pick a folder"

Not for:
- A path or bytes already known to the code → `trilib-2-load-models-at-runtime`
- HTTP downloads → `trilib-2-load-from-url`
- Import settings → `trilib-2-configure-loader-options`

## Prerequisites

- TriLib 2.6.8 extracted with the **TriLibStandaloneFileBrowser** folder included (default path `Assets/TriLib/TriLibStandaloneFileBrowser`). This folder is optional during extraction; without it the picker classes do not exist.
- Install check: the type `TriLibCore.AssetLoaderFilePicker` exists:

```csharp
var installed = System.AppDomain.CurrentDomain.GetAssemblies()
    .Any(a => a.GetType("TriLibCore.AssetLoaderFilePicker") != null);
```

  (requires `using System.Linq;`). If `TriLibCore.AssetLoader` exists but `AssetLoaderFilePicker` does not, re-extract TriLib with `TriLib > Extract TriLib Package` and include `TriLibStandaloneFileBrowser`. If TriLib is absent entirely, tell the user TriLib 2 is required: https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548
- The picker must be opened from a running scene (Play mode or a build). In the Editor it uses the Editor's own file dialog.

## Quick start

1. Create `Assets/Scripts/PickModelButton.cs` with the code below.
2. Create a UI button (`GameObject > UI > Button - TextMeshPro` or `GameObject > UI > Legacy > Button`).
3. Add `PickModelButton` to any GameObject, then in the button's **On Click ()** list add that GameObject and select `PickModelButton > Pick`.
4. Enter Play mode and click the button; select a model file.

```csharp
using TriLibCore;
using UnityEngine;

public class PickModelButton : MonoBehaviour
{
    private AssetLoaderOptions _options;
    private GameObject _current;

    public void Pick()
    {
        if (_options == null)
        {
            _options = AssetLoader.CreateDefaultLoaderOptions(false, true);
        }
        var picker = AssetLoaderFilePicker.Create();
        picker.LoadModelFromFilePickerAsync(
            "Select a model",
            onLoad: OnLoad,
            onMaterialsLoad: OnMaterialsLoad,
            onProgress: (ctx, p) => Debug.Log($"Loading {p:P0}"),
            onBeginLoad: selected => Debug.Log(selected ? "File selected" : "Nothing selected"),
            onError: err => Debug.LogError(err.GetInnerException()),
            wrapperGameObject: null,
            assetLoaderOptions: _options);
    }

    private void OnLoad(AssetLoaderContext context)
    {
        if (_current != null)
        {
            Destroy(_current);
        }
        _current = context.RootGameObject;
    }

    private void OnMaterialsLoad(AssetLoaderContext context)
    {
        Debug.Log($"Loaded {context.Filename}");
    }
}
```

Expected result: a native dialog opens, filtered to "Accepted Files"; after choosing a model the Console logs `File selected`, progress, and `Loaded ...`; the model appears at the scene root, replacing the previous one.

## Workflows

### Workflow: Load a model with its textures from several selected files

**Goal:** Support models whose textures are separate files, even on platforms where only selected files are readable (WebGL, mobile).

**Steps:**
1. Use `LoadModelFromFilePickerAsync` as above — multi-select is requested on every platform. In the Editor, the Editor's own dialog selects a single file, so test multi-file selection in a build.
2. Tell users to select the model **and** its texture/companion files together.
3. TriLib picks the model as the first selected file whose extension is in `TriLibCore.Readers.Extensions` (or the only file if just one is selected) and resolves the other selected files as textures and external data automatically.

**Expected result:** The model loads textured even when the browser or OS gives TriLib no access to the surrounding folder.

### Workflow: Load from a picked folder

**Goal:** Let the user pick a directory that contains a model and its textures.

**Steps:**
1. Call `AssetLoaderFilePicker.Create().LoadModelFromDirectoryPickerAsync(title, onLoad, onMaterialsLoad, onProgress, onBeginLoad, onError, wrapperGameObject, assetLoaderOptions, haltTask)`.
2. Do not offer this on Android: the Android browser throws `NotSupportedException` for folder selection.

**Expected result:** The first recognized model in the folder loads.

### Workflow: Show and hide a loading UI

**Goal:** Disable the button and show a spinner only when the user actually chose something.

**Steps:**
1. `onBeginLoad(bool filesSelected)` runs after the dialog closes with a selection, before loading starts; `filesSelected` is `true` when there is a usable item.
2. If the user cancels the dialog, `onBeginLoad` is **not** called and nothing else happens — keep the button enabled by default.
3. Hide the spinner in `onMaterialsLoad` and in `onError`.
4. To keep a reference to the context for cancellation, pass `onGetContext: ctx => _context = ctx` (only on `LoadModelFromFilePickerAsync`).

**Expected result:** The UI reacts only to real selections and always recovers after success or failure.

### Workflow: Understand platform behaviour

**Goal:** Ship the picker on every target.

**Steps:**
1. Windows, macOS, Linux, iOS, UWP and the Editor: file and folder dialogs are available (the Editor uses `EditorUtility.OpenFilePanelWithFilters` and `EditorUtility.OpenFolderPanel`).
2. Android: file selection only (`OpenFolderPanelAsync` is unsupported).
3. WebGL: the browser's upload dialog is used through `StandaloneFileBrowser.jslib`; selected files are read into memory streams. Only asynchronous dialogs work, which is what `AssetLoaderFilePicker` uses.
4. Loading is synchronous on WebGL and UWP by default (see `trilib-2-load-models-at-runtime`), so the frame stalls while the model loads.

**Expected result:** The same `Pick()` code works on every platform, with folder picking hidden on Android.

## Verification

- After selection, `context.RootGameObject != null` in `onMaterialsLoad`.
- A GameObject named `AssetLoaderFilePicker` exists only while a pick is in progress; it destroys itself afterwards.
- The Console shows no exceptions from `onError`.
- For a textured test model, `context.RootGameObject.GetComponentInChildren<Renderer>().sharedMaterial.mainTexture != null` on pipelines whose shaders expose a main texture.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `TriLibCore.AssetLoaderFilePicker.Create()` | static method | Creates the picker GameObject (auto-destroys when done) |
| `AssetLoaderFilePicker.LoadModelFromFilePickerAsync(title, onLoad, onMaterialsLoad, onProgress, onBeginLoad, onError, wrapperGameObject, assetLoaderOptions, haltTask, onGetContext)` | method | Opens a multi-select file dialog and loads the chosen model |
| `AssetLoaderFilePicker.LoadModelFromDirectoryPickerAsync(title, onLoad, onMaterialsLoad, onProgress, onBeginLoad, onError, wrapperGameObject, assetLoaderOptions, haltTask)` | method | Opens a folder dialog and loads the model inside |
| `TriLibCore.SFB.StandaloneFileBrowser.OpenFilePanelAsync(title, directory, extensions, multiselect, callback)` | static method | Low-level dialog returning `IList<ItemWithStream>` |
| `TriLibCore.SFB.ExtensionFilter(string filterName, params string[] filterExtensions)` | struct | Dialog filter |
| `TriLibCore.SFB.ItemWithStream` | class | Selected item: `Name`, `HasData`, `OpenStream()` |

## Common issues

- **Symptom:** `AssetLoaderFilePicker` type not found → **Cause:** `TriLibStandaloneFileBrowser` was not extracted. → **Fix:** Re-run `TriLib > Extract TriLib Package` and include it.
- **Symptom:** Model loads untextured on WebGL or mobile → **Cause:** only the model file was selected; the browser exposes nothing else. → **Fix:** Select the textures too, or package everything in a `.zip` and pick the zip.
- **Symptom:** Exception when the dialog fails and no `onError` was passed → **Cause:** the picker reports dialog errors through `onError` without a null check. → **Fix:** Always pass `onError`.
- **Symptom:** `NotSupportedException` on Android → **Cause:** folder picking. → **Fix:** Use `LoadModelFromFilePickerAsync` on Android.
- **Symptom:** UI stuck in "loading" after the user cancels → **Cause:** UI disabled before the dialog opened. → **Fix:** Disable it only inside `onBeginLoad`.

## Boundaries

- The picker loads one model per selection; to load several models, call the loader yourself for each path.
- Save dialogs exist in the low-level `StandaloneFileBrowser` API, but TriLib cannot export models.
- Dialog appearance is native to each platform and cannot be restyled.
