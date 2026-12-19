---
name: trilib-2-load-from-url
description: "Use this skill whenever the user wants to download a 3D model from the internet or a server and show it in Unity at runtime with TriLib — e.g. 'load a model from a url', 'download this glb and spawn it', 'get the fbx from my CDN at runtime', 'load a zipped model from my backend', 'I need auth headers when downloading the model', 'web model download shows no progress', 'UnityWebRequest error when loading model'. Covers AssetDownloader.CreateWebRequest, AssetDownloader.LoadModelFromUri, zip detection, passing the file extension, progress, custom requests, and HTTP errors. Do NOT use for files already on disk or in memory (see trilib-2-load-models-at-runtime), for user-selected files (see trilib-2-file-picker), or for tuning import settings (see trilib-2-configure-loader-options). When in doubt whether a request to download and display a model could involve TriLib, use this skill — Prerequisites shows how to confirm the asset is installed."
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

# Download and Load Models from a URL with TriLib 2

This skill lets an agent download a model (or a `.zip` containing a model and its textures) over HTTP(S) with `UnityWebRequest` and load it into the running scene with TriLib's `AssetDownloader`, including progress reporting and error handling.

## When to use this skill

- "load the model at https://example.com/car.glb when I press a button"
- "my models are zipped on the server, download and display them"
- "download a model with a bearer token"
- "show a download + loading progress bar"
- "LoadModelFromUri fails with UnityWebRequest error"

Not for:
- Loading from a local path, `Stream` or bytes → `trilib-2-load-models-at-runtime`
- Native open-file dialogs → `trilib-2-file-picker`
- Import settings such as scale or animation type → `trilib-2-configure-loader-options`

## Prerequisites

- TriLib 2.6.8 extracted into the project (default folder `Assets/TriLib`), Unity 2022.3.8 or newer.
- Install check: the type `TriLibCore.AssetDownloader` exists:

```csharp
var installed = System.AppDomain.CurrentDomain.GetAssemblies()
    .Any(a => a.GetType("TriLibCore.AssetDownloader") != null);
```

  (requires `using System.Linq;`). If it fails but `Assets/TriLibInstaller` exists, extract TriLib first (`trilib-2-setup-and-overview`). If neither exists, tell the user TriLib 2 is required: https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548
- The download runs as a coroutine, so start it from a running scene (Play mode or a build).
- The target server must allow the request (CORS headers are required for WebGL builds; this is a browser rule, not a TriLib one).

## Quick start

1. Create `Assets/Scripts/UrlModelLoader.cs` with the code below.
2. Create an empty GameObject (`GameObject > Create Empty`), name it `UrlModelLoader`, and add the component.
3. Set **Model Url** in the Inspector. TriLib's own sample uses `https://ricardoreis.net/trilib/demos/sample/TriLibSampleModel.zip`.
4. Enter Play mode.

```csharp
using TriLibCore;
using UnityEngine;

public class UrlModelLoader : MonoBehaviour
{
    public string ModelUrl = "https://ricardoreis.net/trilib/demos/sample/TriLibSampleModel.zip";
    public string FileExtension;

    private AssetLoaderOptions _options;

    private void Start()
    {
        _options = AssetLoader.CreateDefaultLoaderOptions(false, true);
        var request = AssetDownloader.CreateWebRequest(ModelUrl);
        AssetDownloader.LoadModelFromUri(
            request,
            onLoad: null,
            onMaterialsLoad: OnMaterialsLoad,
            onProgress: (ctx, p) => Debug.Log($"Progress: {p:P0}"),
            onError: err => Debug.LogError($"TriLib error: {err.GetInnerException()}"),
            wrapperGameObject: gameObject,
            assetLoaderOptions: _options,
            customContextData: null,
            fileExtension: string.IsNullOrEmpty(FileExtension) ? null : FileExtension);
    }

    private void OnMaterialsLoad(AssetLoaderContext context)
    {
        Debug.Log($"Downloaded and loaded: {context.RootGameObject.name}");
    }
}
```

Expected result: the Console shows progress rising to 100% and `Downloaded and loaded: ...`; the model appears as a child of `UrlModelLoader`.

## Workflows

### Workflow: Choose the right extension and zip handling

**Goal:** Make sure TriLib knows what kind of file it downloaded.

**Steps:**
1. If `isZipFile` is left `null`, TriLib treats the response as a zip when the `Content-Type` header contains `application/zip`, `application/x-zip-compressed` or `multipart/x-zip`.
2. For non-zip downloads, pass `fileExtension` without a dot (for example `"glb"`, `"fbx"`). If it is empty, TriLib tries the extension at the end of the request URL — this fails for URLs such as `https://host/download?id=42`.
3. When the server sends zips with a generic content type, pass `isZipFile: true` explicitly.

```csharp
AssetDownloader.LoadModelFromUri(request, null, OnMaterialsLoad, null, OnError,
    null, options, null, fileExtension: null, isZipFile: true);
```

**Expected result:** The model loads regardless of the URL shape or server headers.

### Workflow: Customize the request (method, headers, timeout)

**Goal:** Download from authenticated or non-GET endpoints.

**Steps:**
1. Build the request with `AssetDownloader.CreateWebRequest(string uri, AssetDownloader.HttpRequestMethod httpRequestMethod = HttpRequestMethod.Get, string data = null, int timeout = 2000)`. Methods: `Get`, `Post`, `Put`, `Delete`, `Head`. For `Get`, `Delete` and `Head`, `data` is appended to the URL as a query string. `timeout` is in seconds.
2. TriLib has no header API. Set headers on the returned `UnityWebRequest` before passing it in:

```csharp
var request = AssetDownloader.CreateWebRequest(url);
request.SetRequestHeader("Authorization", "Bearer " + token);
AssetDownloader.LoadModelFromUri(request, null, OnMaterialsLoad, OnProgress, OnError, null, options);
```

3. Any `UnityEngine.Networking.UnityWebRequest` you build yourself can also be passed.

**Expected result:** The server receives the custom method and headers; the model loads as in the Quick start.

### Workflow: Report download and loading progress

**Goal:** Drive one progress bar for both phases.

**Steps:**
1. `onProgress` receives `0..0.5` while downloading and `0.5..1` while TriLib loads the model.
2. During the download phase the `AssetLoaderContext` argument is `null` — do not dereference it there.

**Expected result:** A single bar fills smoothly from 0 to 1.

### Workflow: Handle download failures

**Goal:** Show useful errors to the user.

**Steps:**
1. Responses with status code `>= 400` end in `onError` with the message `UnityWebRequest error: {error}, code: {responseCode}` in the inner exception.
2. Loader failures (corrupt file, unsupported extension) also end in `onError`; with the default `DestroyOnError = true`, any partially created model has been destroyed already.

**Expected result:** The error callback fires once, and no stray objects remain in the scene. A temporary GameObject named `Asset Downloader` exists only during the download and destroys itself afterwards.

## Verification

- `onMaterialsLoad` ran and `context.RootGameObject != null`.
- `context.RootGameObject.GetComponentsInChildren<Renderer>().Length > 0`.
- No GameObject named `Asset Downloader` remains in the Hierarchy after completion.
- The Console has no `UnityWebRequest error` messages and no exceptions.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `TriLibCore.AssetDownloader.CreateWebRequest(uri, httpRequestMethod, data, timeout)` | static method | Builds a `UnityWebRequest` (timeout in seconds, default 2000) |
| `TriLibCore.AssetDownloader.LoadModelFromUri(unityWebRequest, onLoad, onMaterialsLoad, onProgress, onError, wrapperGameObject, assetLoaderOptions, customContextData, fileExtension, isZipFile, haltTask)` | static method | Downloads and loads; returns the `Coroutine` |
| `TriLibCore.AssetDownloader.HttpRequestMethod` | enum | `Get`, `Post`, `Put`, `Delete`, `Head` |
| `TriLibCore.AssetLoader.CreateDefaultLoaderOptions(false, true)` | static method | Default options without the creation warning |

Callback semantics (`onLoad`, `onMaterialsLoad`, `onError`) are the same as for local loading — see `trilib-2-load-models-at-runtime`.

## Common issues

- **Symptom:** The download completes but loading fails in `onError` → **Cause:** URL has no file extension and `fileExtension` is empty. → **Fix:** Pass `fileExtension`.
- **Symptom:** A zip is parsed as a model and fails → **Cause:** server sends a generic `Content-Type`. → **Fix:** Pass `isZipFile: true`.
- **Symptom:** `UnityWebRequest error: ..., code: 401/403` → **Cause:** missing credentials. → **Fix:** Add headers with `SetRequestHeader` before calling `LoadModelFromUri`.
- **Symptom:** Works in the Editor, fails in WebGL → **Cause:** the browser blocks cross-origin requests. → **Fix:** Enable CORS on the server.
- **Symptom:** `NullReferenceException` in `onProgress` → **Cause:** context is `null` during download. → **Fix:** Null-check it.
- **Symptom:** Download succeeds but textures are missing → **Cause:** the model references external textures that are not inside the download. → **Fix:** Ship the model and its textures together in a `.zip`.

## Boundaries

- `LoadModelFromUri` downloads the whole file into memory before loading; there is no streaming or resumable download.
- Only one model is loaded per call; to load every model inside a downloaded zip, download the bytes yourself and call `MultipleAssetLoaderZip.LoadAllModelsFromZipStream` (`trilib-2-load-models-at-runtime`).
- Caching downloaded files is not handled by TriLib; save the bytes yourself if needed.
