---
name: trilib-2-load-models-at-runtime
description: "Use this skill whenever the user wants to load a 3D model into a running Unity app or game from a file path, a Stream, a byte array, or a .zip archive with TriLib — e.g. 'load an fbx at runtime', 'load this obj from persistentDataPath', 'open a glb from a byte array', 'load every model inside this zip', 'show a progress bar while the model loads', 'cancel the model loading', 'free the memory of a loaded model'. Covers AssetLoader and AssetLoaderZip calls, callback order, progress, errors, timeout, cancellation, synchronous loading, and unloading. Do NOT use for downloading from a URL (see trilib-2-load-from-url), letting the end user pick a file (see trilib-2-file-picker), tuning AssetLoaderOptions (see trilib-2-configure-loader-options), or importing model files into the Assets folder in the Editor (see trilib-2-import-in-editor). When in doubt whether a runtime model-loading request could involve TriLib, use this skill — Prerequisites shows how to confirm the asset is installed."
metadata:
  asset: "TriLib 2 - Model Loading Package"
  publisher: "Ricardo Reis"
  asset-version: "2.6.8"
  skill-version: "1.0.1"
  unity: "2022.3.8+"
  render-pipelines: "Built-in, URP, HDRP"
  category: "tools/modeling"
  asset-store-url: "https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548"
  documentation-url: "https://ricardoreis.net/trilib/trilib2/docs/"
  support-url: "https://ricardoreis.net/contact/"
  last-verified: "2026-11-11"
---

# Load Models at Runtime with TriLib 2

This skill lets an agent write scripts that load 3D models into a running Unity player (or Play mode) from a local path, a `Stream`, raw bytes, or a `.zip` archive, react to progress and errors, cancel a load, and release the memory of a loaded model afterwards.

## When to use this skill

- "load a model from a file path when the game starts"
- "i have the model as a byte[] / MemoryStream, load it"
- "load the model that's inside this zip" / "load all models in the zip"
- "show a loading percentage while the model loads"
- "add a cancel button for model loading"
- "load the model synchronously, I need it on the same frame"
- "the loaded model leaks memory when I destroy it"

Not for:
- Downloading from HTTP(S) → `trilib-2-load-from-url`
- Native open-file dialogs → `trilib-2-file-picker`
- Scale, colliders, animation type, and other import settings → `trilib-2-configure-loader-options`
- Rigged characters and Humanoid avatars → `trilib-2-humanoid-avatars-and-animation`
- Importing files dropped into `Assets/` → `trilib-2-import-in-editor`

## Prerequisites

- TriLib 2.6.8 extracted into the project (default folder `Assets/TriLib`), Unity 2022.3.8 or newer, any render pipeline.
- Install check (run before writing loading code). TriLib is installed when the type `TriLibCore.AssetLoader` exists:

```csharp
var installed = System.AppDomain.CurrentDomain.GetAssemblies()
    .Any(a => a.GetType("TriLibCore.AssetLoader") != null);
```

  (requires `using System.Linq;`). Alternatively, confirm the file `Assets/TriLib/TriLibCore/Scripts/TriLibInstalledVersion.txt` exists.
- If the check fails but `Assets/TriLibInstaller` exists, TriLib was imported but not extracted yet: follow `trilib-2-setup-and-overview`. If neither exists, tell the user TriLib 2 is required: https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548
- Loading runs at runtime (Play mode or a build). The loader uses a `MonoBehaviour` dispatcher and coroutines, so the asynchronous calls are meant to be started from a running scene.

## Quick start

Load a model from a path and show it once everything, including textures, is ready.

1. Create `Assets/Scripts/RuntimeModelLoader.cs` with the code below.
2. Create an empty GameObject in the scene (`GameObject > Create Empty`), name it `ModelLoader`, and add the `RuntimeModelLoader` component.
3. Set **Model Path** in the Inspector to an absolute path of a model file. To try it immediately, use the sample model shipped with TriLib: `<project>/Assets/TriLib/TriLibSamples/LoadModelFromFile/Models/TriLibSampleModel.obj`.
4. Enter Play mode.

```csharp
using TriLibCore;
using UnityEngine;

public class RuntimeModelLoader : MonoBehaviour
{
    public string ModelPath;

    private AssetLoaderOptions _options;

    private void Start()
    {
        _options = AssetLoader.CreateDefaultLoaderOptions(false, true);
        AssetLoader.LoadModelFromFile(
            ModelPath,
            onLoad: OnLoad,
            onMaterialsLoad: OnMaterialsLoad,
            onProgress: OnProgress,
            onError: OnError,
            wrapperGameObject: gameObject,
            assetLoaderOptions: _options);
    }

    private void OnLoad(AssetLoaderContext context)
    {
        context.RootGameObject.SetActive(false);
    }

    private void OnMaterialsLoad(AssetLoaderContext context)
    {
        context.RootGameObject.SetActive(true);
        Debug.Log($"Loaded {context.Filename}");
    }

    private void OnProgress(AssetLoaderContext context, float progress)
    {
        Debug.Log($"Loading: {progress:P0}");
    }

    private void OnError(IContextualizedError error)
    {
        Debug.LogError($"TriLib error: {error.GetInnerException()}");
    }
}
```

Expected result: the Console prints increasing percentages and then `Loaded ...`; the Hierarchy shows the model's root GameObject as a child of `ModelLoader`, with an `AssetUnloader` component on it.

## Workflows

### Workflow: Understand the callbacks before writing code

**Goal:** Put logic in the right callback.

**Steps:**
1. `onLoad(AssetLoaderContext)` — main thread. `context.RootGameObject` exists, meshes, hierarchy, bones and rig are set up; materials and textures are **not** applied yet. Hide the object here if it must not appear half-textured.
2. `onMaterialsLoad(AssetLoaderContext)` — main thread, the **last** callback of a successful load. Materials and textures are applied and the `AssetUnloader` component has been added. Do final placement, Animator assignment and UI updates here.
3. `onProgress(AssetLoaderContext, float)` — main thread, normalized `0..1`.
4. `onError(IContextualizedError)` — main thread. `error.GetInnerException()` holds the real exception, `error.GetContext()` the context object. With the default `AssetLoaderOptions.DestroyOnError = true`, the partially created `RootGameObject` is destroyed **before** this callback, and `onMaterialsLoad` is **not** called after an error. Do not touch `RootGameObject` in error handling.
5. `onPreLoad(AssetLoaderContext)` (optional parameter) runs on the background loading thread after the file is read — never call Unity APIs from it.

**Expected result:** UI and gameplay code reads the finished model only from `onMaterialsLoad`.

### Workflow: Load from a Stream or a byte array

**Goal:** Load a model whose bytes come from memory, a database, a custom archive, or a network library.

**Steps:**
1. Wrap byte arrays in a `MemoryStream`. TriLib has no byte-array overload on `AssetLoader`.
2. Call `AssetLoader.LoadModelFromStream`. Pass `fileExtension` without the dot (for example `"glb"`); if `fileExtension` is null, TriLib derives it from `filename`.
3. Pass `filename` when the model references external files (textures, `.mtl`, `.bin`): TriLib uses it to resolve them relative to that path. When the external files are not on disk, supply them through mappers (see `trilib-2-materials-and-textures`).

```csharp
using System.IO;
using TriLibCore;
using UnityEngine;

public class StreamModelLoader : MonoBehaviour
{
    public void Load(byte[] data, string extension)
    {
        var options = AssetLoader.CreateDefaultLoaderOptions(false, true);
        AssetLoader.LoadModelFromStream(
            new MemoryStream(data),
            filename: null,
            fileExtension: extension,
            onLoad: null,
            onMaterialsLoad: ctx => Debug.Log($"Loaded {ctx.RootGameObject.name}"),
            onProgress: null,
            onError: err => Debug.LogError(err.GetInnerException()),
            wrapperGameObject: gameObject,
            assetLoaderOptions: options);
    }
}
```

**Expected result:** The model appears under the GameObject that ran the script. The stream is closed automatically after loading (`AssetLoaderOptions.CloseStreamAutomatically`, default `true`).

### Workflow: Load from a .zip archive

**Goal:** Load a model that ships together with its textures inside a `.zip`.

**Steps:**
1. For a `.zip` path, `AssetLoader.LoadModelFromFile` redirects to the zip loader automatically when the extension is `zip`. Use `AssetLoaderZip` directly for streams or to force a model extension:

```csharp
using TriLibCore;

AssetLoaderZip.LoadModelFromZipFile(
    zipPath,
    onLoad: null,
    onMaterialsLoad: ctx => UnityEngine.Debug.Log("Zip model ready"),
    onProgress: null,
    onError: err => UnityEngine.Debug.LogError(err.GetInnerException()),
    assetLoaderOptions: AssetLoader.CreateDefaultLoaderOptions(false, true));
```

2. `onLoad`, `onMaterialsLoad` and `onProgress` have no defaults on the `AssetLoaderZip` methods — pass `null` explicitly when unused.
3. For a zip in memory use `AssetLoaderZip.LoadModelFromZipStream(stream, onLoad, onMaterialsLoad, onProgress, ...)`.
4. To load **every** model in the archive, use `MultipleAssetLoaderZip.LoadAllModelsFromZipFile` or `MultipleAssetLoaderZip.LoadAllModelsFromZipStream` (both `void`; callbacks fire once per model).
5. The first file whose extension TriLib recognizes is loaded. If none is found, `onError` receives "Unable to find a suitable model within the .zip file. Please specify a valid model file extension." — pass `fileExtension` to select the model type.

**Expected result:** The model loads with textures resolved from inside the archive (TriLib injects zip-aware texture and external-data mappers automatically).

### Workflow: Cancel a load or change the timeout

**Goal:** Let the user abort a long load, or allow very large files to finish.

**Steps:**
1. Keep the `AssetLoaderContext` returned by the load call (or the one received in the first `onProgress`).
2. Cancel with:

```csharp
if (context != null && !context.CancellationTokenSource.IsCancellationRequested)
{
    context.CancellationTokenSource.Cancel();
}
```

3. A cancelled load ends in `onError` with an `OperationCanceledException` inner exception.
4. The timeout is `AssetLoaderOptions.Timeout`, in seconds, default `180`; `0` disables it. Raise it for very large files.

**Expected result:** After `Cancel()`, `onError` fires and no model remains in the scene. See the sample `Assets/TriLib/TriLibSamples/CancelLoading/CancelLoading.unity`.

### Workflow: Load synchronously

**Goal:** Get the model in the same frame (tools, tests, platforms without threads).

**Steps:**
1. Use `AssetLoader.LoadModelFromFileNoThread(path, onError, wrapperGameObject, assetLoaderOptions)` or `AssetLoader.LoadModelFromStreamNoThread(stream, filename, fileExtension, onError, wrapperGameObject, assetLoaderOptions)`.
2. These methods have no `onLoad`/`onMaterialsLoad`/`onProgress` parameters; read the result from the returned context:

```csharp
var context = AssetLoader.LoadModelFromFileNoThread(path, err => Debug.LogError(err.GetInnerException()), null, AssetLoader.CreateDefaultLoaderOptions(false, true));
var root = context?.RootGameObject;
```

3. On WebGL (without TriLib WebGL threads) and UWP (unless **Enable UWP threaded loading** is on), and whenever the **Force synchronous loading** option is enabled in `Edit > Project Settings > TriLib`, the regular `LoadModelFrom*` calls also run synchronously: callbacks still fire, but inline, before the call returns.

**Expected result:** `context.RootGameObject` is populated immediately after the call; the frame stalls while loading.

### Workflow: Release a loaded model

**Goal:** Free meshes, materials and textures created by TriLib.

**Steps:**
1. Keep `AssetLoaderOptions.AddAssetUnloader` at its default `true`.
2. Call `Object.Destroy(context.RootGameObject)` (or destroy the GameObject later from your own reference).
3. Copies created with `Instantiate` share the same unloader id; resources are released only when the last copy is destroyed.

**Expected result:** After destroying the last copy, the meshes, materials and textures that TriLib allocated are destroyed too.

## Verification

- `context.RootGameObject != null` in `onMaterialsLoad`.
- `context.RootGameObject.GetComponentsInChildren<Renderer>().Length > 0` for models with geometry.
- The root has a `TriLibCore.AssetUnloader` component (when `AddAssetUnloader` is `true`).
- The Console has no errors from `onError` and no exceptions.
- When a `wrapperGameObject` was passed, `context.RootGameObject.transform.parent == wrapperGameObject.transform`.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `TriLibCore.AssetLoader.LoadModelFromFile(path, onLoad, onMaterialsLoad, onProgress, onError, wrapperGameObject, assetLoaderOptions, customContextData, haltTask, onPreLoad, isZipFile)` | static method | Asynchronous load from a path; returns `AssetLoaderContext` |
| `TriLibCore.AssetLoader.LoadModelFromStream(stream, filename, fileExtension, onLoad, onMaterialsLoad, onProgress, onError, wrapperGameObject, assetLoaderOptions, ...)` | static method | Asynchronous load from a `Stream` |
| `TriLibCore.AssetLoader.LoadModelFromFileNoThread` / `LoadModelFromStreamNoThread` | static method | Synchronous load on the calling thread |
| `TriLibCore.AssetLoaderZip.LoadModelFromZipFile` / `LoadModelFromZipStream` | static method | Load the first model inside a `.zip` |
| `TriLibCore.MultipleAssetLoaderZip.LoadAllModelsFromZipFile` / `LoadAllModelsFromZipStream` | static method | Load every model inside a `.zip` |
| `TriLibCore.AssetLoader.CreateDefaultLoaderOptions(bool generateAssets = false, bool supressWarning = false)` | static method | Create default options; pass `supressWarning: true` when caching |
| `TriLibCore.AssetLoaderContext` | class | `RootGameObject`, `Filename`, `Options`, `CancellationTokenSource`, `CustomData`, `WrapperGameObject` |
| `TriLibCore.IContextualizedError` | interface | `GetInnerException()`, `GetContext()` |
| `TriLibCore.Readers.Extensions` | static property | Extensions (without dot) the runtime can load in this build |
| `TriLibCore.AssetUnloader` | component | Destroys allocated resources when the root is destroyed |

## Common issues

- **Symptom:** Console warning "TriLib: You are creating a new AssetLoaderOptions instance..." → **Cause:** `CreateDefaultLoaderOptions()` called without `supressWarning`, or `null` options passed to a load call (TriLib then creates defaults itself). → **Fix:** Create options once with `CreateDefaultLoaderOptions(false, true)` and reuse them.
- **Symptom:** `onMaterialsLoad` never fires; warning "Your AssetLoaderOptions instance has no MaterialMappers..." → **Cause:** options created with `ScriptableObject.CreateInstance<AssetLoaderOptions>()` or an *Empty Asset Loader Options* asset, which have no material mappers. → **Fix:** Start from `AssetLoader.CreateDefaultLoaderOptions(false, true)`, or use an options asset created as described in `trilib-2-configure-loader-options`.
- **Symptom:** `NullReferenceException` on `RootGameObject` inside error handling → **Cause:** `DestroyOnError` (default `true`) destroyed it before `onError`. → **Fix:** Do not use `RootGameObject` in `onError`.
- **Symptom:** Model loads untextured from a Stream → **Cause:** no `filename`, so relative texture paths cannot be resolved. → **Fix:** Pass the original file path as `filename`, use a `.zip`, or supply textures with a `TextureMapper` (`trilib-2-materials-and-textures`).
- **Symptom:** "Unable to find a suitable model within the .zip file..." → **Cause:** no recognized model inside the archive. → **Fix:** Pass `fileExtension` and check `Readers.Extensions`.
- **Symptom:** A format is not recognized at runtime → **Cause:** it was disabled in `Edit > Project Settings > TriLib` (for example **Disable runtime FBX importing**). → **Fix:** Turn the toggle off.
- **Symptom:** Load fails after ~3 minutes on huge files → **Cause:** `Timeout` default `180` seconds. → **Fix:** Increase `AssetLoaderOptions.Timeout` or set `0`.
- **Symptom:** Materials are pink in URP/HDRP → **Cause:** a material-mapper or pipeline-folder problem. → **Fix:** See `trilib-2-materials-and-textures`.

## Boundaries

- TriLib loads models; it does not export them (the publisher's separate TriLib Exporter does).
- Runtime-loaded meshes, materials and textures are not project assets: they are not saved with the scene. To create persistent assets, import the file into `Assets/` instead (`trilib-2-import-in-editor`), or use Unity's native importer for formats it supports.
- No `CancellationToken` parameter exists on the load methods; cancel through `AssetLoaderContext.CancellationTokenSource`.
- Known format limitations are listed in `Assets/TriLib/TriLibCore/KnownIssues.txt` (for example, Draco-compressed skinned meshes and `EXT_meshopt_compression` are not supported).
