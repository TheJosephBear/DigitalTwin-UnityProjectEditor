---
name: trilib-2-configure-loader-options
description: "Use this skill whenever the user wants to change how TriLib imports a model at runtime — e.g. 'the loaded model is huge/tiny, fix the scale', 'add colliders to the loaded model', 'make the loaded mesh readable', 'import cameras and lights too', 'center the pivot of the loaded model', 'load faster with lower quality', 'read custom properties from the model file', 'save my loading settings as an asset'. Covers creating AssetLoaderOptions in code or as an asset, the most important fields and their defaults, low-quality preview settings, user properties, and JSON serialization. Do NOT use for material/shader/texture mapper problems (see trilib-2-materials-and-textures), Humanoid/avatar/animation setup (see trilib-2-humanoid-avatars-and-animation), or Editor import settings of files in Assets (see trilib-2-import-in-editor). When in doubt whether a model import setting request could involve TriLib, use this skill — Prerequisites shows how to confirm the asset is installed."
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

# Configure AssetLoaderOptions in TriLib 2

This skill lets an agent control what TriLib creates when it loads a model at runtime — scale, meshes, colliders, materials, textures, cameras, lights, pivots and performance trade-offs — through the `AssetLoaderOptions` ScriptableObject, either in code or as a reusable asset edited in the Inspector.

## When to use this skill

- "the model comes in 100x too big"
- "I need MeshColliders on everything I load"
- "keep the meshes readable so I can modify vertices"
- "import the lights and cameras from the file"
- "skip textures, I only need geometry"
- "put the pivot at the bottom center"
- "make loading as fast as possible for previews"
- "read the custom user properties stored in the file"

Not for:
- Pink materials, shaders, custom texture sources → `trilib-2-materials-and-textures`
- Humanoid rigs, avatar mappers, animation clips → `trilib-2-humanoid-avatars-and-animation`
- Settings of files imported into `Assets/` → `trilib-2-import-in-editor`
- The loading calls themselves → `trilib-2-load-models-at-runtime`

## Prerequisites

- TriLib 2.6.8 extracted (default folder `Assets/TriLib`), Unity 2022.3.8 or newer.
- Install check: the type `TriLibCore.AssetLoaderOptions` exists:

```csharp
var installed = System.AppDomain.CurrentDomain.GetAssemblies()
    .Any(a => a.GetType("TriLibCore.AssetLoaderOptions") != null);
```

  (requires `using System.Linq;`). If it fails but `Assets/TriLibInstaller` exists, extract TriLib first (`trilib-2-setup-and-overview`); otherwise tell the user TriLib 2 is required: https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548

## Quick start

Load a model at a fixed scale with colliders and readable meshes.

1. In the loading script (see `trilib-2-load-models-at-runtime`), create and adjust the options before calling the loader:

```csharp
using TriLibCore;
using UnityEngine;

public class ConfiguredLoader : MonoBehaviour
{
    public string ModelPath;

    private void Start()
    {
        var options = AssetLoader.CreateDefaultLoaderOptions(false, true);
        options.UseFileScale = false;
        options.ScaleFactor = 0.01f;
        options.GenerateColliders = true;
        options.ConvexColliders = false;
        options.ReadEnabled = true;

        AssetLoader.LoadModelFromFile(ModelPath,
            onMaterialsLoad: ctx => Debug.Log("Loaded with custom options"),
            onError: err => Debug.LogError(err.GetInnerException()),
            assetLoaderOptions: options);
    }
}
```

2. Enter Play mode.

Expected result: the loaded geometry is 100 times smaller than at `ScaleFactor = 1` (TriLib scales vertex and node positions, not `Transform.localScale`), every mesh GameObject has a `MeshCollider`, and `mesh.isReadable` is `true`.

## Workflows

### Workflow: Create options correctly

**Goal:** Start from a configuration that has the required mappers.

**Steps:**
1. Always start from `AssetLoader.CreateDefaultLoaderOptions(bool generateAssets = false, bool supressWarning = false)`. It adds the root-bone mapper and the material mappers for the active render pipeline. Pass `supressWarning: true` when you cache the instance, which avoids the "You are creating a new AssetLoaderOptions instance" log.
2. Do **not** use `ScriptableObject.CreateInstance<AssetLoaderOptions>()` or the `Assets > Create > TriLib > Asset Loader Options > Empty Asset Loader Options` asset for normal loading: they have no material mappers, so materials are not processed and `onMaterialsLoad` never fires.
3. Create the options once and reuse them for every load.

**Expected result:** Loads produce materials and reach `onMaterialsLoad`.

### Workflow: Keep options as an asset edited in the Inspector

**Goal:** Let designers tweak loading settings without code.

**Steps:**
1. Create the asset from an Editor script with `generateAssets: true`, so the mapper references point at saved mapper assets:

```csharp
using TriLibCore;
using UnityEditor;

public static class CreateTriLibOptionsAsset
{
    [MenuItem("Tools/Create TriLib Options Asset")]
    public static void Create()
    {
        var options = AssetLoader.CreateDefaultLoaderOptions(true, true);
        AssetDatabase.CreateAsset(options, "Assets/Settings/TriLibLoaderOptions.asset");
        AssetDatabase.SaveAssets();
    }
}
```

   The target folder must exist. With `generateAssets: true`, TriLib references the mapper assets that ship in its `Resources` folders and creates any that are missing there.
2. Do not rely on `Assets > Create > TriLib > Asset Loader Options > Pre-built Asset Loader Options` as-is: in 2.6.8 it saves the material mappers and root-bone mapper as empty references, so the asset loads without materials until they are assigned by hand. It also creates `AssetLoaderOptions.asset` next to the selected asset — when a folder is selected, the file goes into that folder's **parent**.
3. Select the asset. The Inspector shows tabs **Model**, **Rig**, **Animations**, **Materials**, **Textures**, **Misc.** Open **Materials** and confirm the material mapper list has no `None` entries; if it does, assign the mapper assets from `Assets/TriLib/TriLibCore/Resources/Mappers/Material/` and `Assets/TriLib/TriLibExtras/TriLibMaterialMappers/` (see `trilib-2-materials-and-textures`).
4. Expose a field and assign the asset:

```csharp
public TriLibCore.AssetLoaderOptions Options;
```

**Expected result:** The loader uses the Inspector-configured values.

### Workflow: Change the most-used settings

**Goal:** Pick the right field for common requests. Defaults below are the field initializers used by `CreateDefaultLoaderOptions`.

| Field | Default | Change when |
|---|---|---|
| `UseFileScale` | `true` | Set `false` to ignore the file's unit scale |
| `ScaleFactor` | `1` | Multiply the model size |
| `PivotPosition` (`TriLibCore.General.PivotPosition`: `Default`, `Center`, `Bottom`) | `Default` | Re-center the root (see Common issues for the 2.6.8 Console assertion) |
| `ImportMeshes` / `ImportMaterials` / `ImportTextures` | `true` | Turn off parts you do not need |
| `ImportCameras` / `ImportLights` | `false` | Import cameras and lights |
| `GenerateColliders` / `ConvexColliders` | `false` / `false` | Add `MeshCollider`s; convex for rigidbodies |
| `ReadEnabled` | `false` | Keep mesh data on the CPU for scripts |
| `IndexFormat` | `UInt16` | `UInt32` forces 32-bit indices; TriLib already switches to 32-bit automatically for meshes with 65 535 or more vertices |
| `Static` | `false` | Mark imported GameObjects static |
| `MarkMeshesAsDynamic` | `false` | Meshes you modify every frame |
| `GenerateNormals` / `GenerateTangents` | `true` | Disable to save time when the file already has them |
| `SmoothingAngle` | `60` | Normal smoothing when normals are calculated |
| `MaxTexturesResolution` | `0` (no limit) | Cap texture size on low-memory devices |
| `TextureCompressionQuality` | `Normal` | `NoCompression` for speed, `Best` for quality |
| `GenerateMipmaps` | `true` | Disable for UI previews |
| `AddAssetUnloader` | `true` | Keep on; frees memory when the root is destroyed |
| `DestroyOnError` | `true` | Keep partial objects after failures |
| `Timeout` | `180` seconds | Larger files; `0` disables |
| `LoadPointClouds` | `false` | Keep isolated vertices as point clouds (PLY and OBJ only). No `MeshRenderer` is added; add `TriLibCore.Extras.PointRenderer` yourself and call `Initialize(meshFilter.sharedMesh)` |
| `DisableObjectsRenaming` | `false` | Keep original names; may break animation compatibility |

**Expected result:** Each change is visible on the loaded hierarchy (scale, components, mesh flags).

### Workflow: Fast low-quality previews

**Goal:** Load thumbnails or previews quickly.

**Steps:**
1. After creating the options, call `AssetLoader.LoadLowQualityPreviewSettings(ref options);`.
2. This switches to Unity's native normal calculator and texture loader, disables mesh optimization, mipmaps and alpha-pixel scanning, sets `TextureCompressionQuality` to `NoCompression`, and enables the blend-shape player mapper.

**Expected result:** Noticeably faster loads with lower visual fidelity.

### Workflow: Read custom user properties from the file

**Goal:** Access per-object custom data authored in the modelling tool.

**Steps:**
1. Subclass `TriLibCore.Mappers.UserPropertiesMapper` and override `OnProcessUserData(AssetLoaderContext assetLoaderContext, GameObject gameObject, string propertyName, object propertyValue)`.
2. Assign an instance: `options.UserPropertiesMapper = ScriptableObject.CreateInstance<MyUserPropertiesMapper>();`.
3. `propertyValue` may be `float`, `int`, `Vector2`, `Vector3`, `Vector4`, `Color`, `bool` or `string`.

```csharp
using TriLibCore;
using TriLibCore.Mappers;
using UnityEngine;

public class MyUserPropertiesMapper : UserPropertiesMapper
{
    public override void OnProcessUserData(AssetLoaderContext assetLoaderContext, GameObject gameObject, string propertyName, object propertyValue)
    {
        Debug.Log($"{gameObject.name}.{propertyName} = {propertyValue}");
    }
}
```

**Expected result:** One log line per user property. See the sample `Assets/TriLib/TriLibSamples/UserPropertiesLoading/UserPropertiesLoadingSample.unity`.

### Workflow: Save and restore options as JSON

**Goal:** Persist user-chosen loading settings.

**Steps:**
1. `string json = options.Serialize();`
2. `options.Deserialize(json);` overwrites the fields of an existing instance (`JsonUtility.FromJsonOverwrite`).
3. Mapper references are Unity objects; re-assign them after deserializing if they were created at runtime.

**Expected result:** Restored options produce the same loading behaviour.

## Verification

- Scale: the combined `Renderer.bounds` size of the loaded hierarchy matches expectations (scale is baked into positions, so `Transform.localScale` stays unchanged).
- Colliders: `context.RootGameObject.GetComponentsInChildren<MeshCollider>().Length > 0` when `GenerateColliders` is `true`.
- Readable meshes: every `MeshFilter.sharedMesh.isReadable == true` when `ReadEnabled` is `true`.
- Cameras/lights: `GetComponentsInChildren<Camera>()` / `<Light>()` non-empty when the file contains them and the flags are on.
- `options.MaterialMappers != null && options.MaterialMappers.Length > 0`.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `TriLibCore.AssetLoaderOptions` | ScriptableObject | All loading settings |
| `TriLibCore.AssetLoader.CreateDefaultLoaderOptions(generateAssets, supressWarning)` | static method | Defaults with root-bone and material mappers |
| `TriLibCore.AssetLoader.LoadLowQualityPreviewSettings(ref AssetLoaderOptions)` | static method | Fast, lower-quality preset |
| `AssetLoaderOptions.Serialize()` / `Deserialize(string json)` | methods | JSON round-trip |
| `TriLibCore.Mappers.UserPropertiesMapper.OnProcessUserData(...)` | virtual method | Receive custom properties |
| `AssetDatabase.CreateAsset(AssetLoader.CreateDefaultLoaderOptions(true, true), path)` | Editor code | Options asset with persisted mapper references |

## Common issues

- **Symptom:** `onMaterialsLoad` never fires; warning about "no MaterialMappers" → **Cause:** options built without `CreateDefaultLoaderOptions`, or an options asset whose mapper references are empty (for example one made with the *Pre-built Asset Loader Options* menu). → **Fix:** Create them with `CreateDefaultLoaderOptions(false, true)` in code, or create the asset with `generateAssets: true` as shown above.
- **Symptom:** The model is still the wrong size after setting `ScaleFactor` → **Cause:** `UseFileScale` (default `true`) also applies the file's unit scale before `ScaleFactor`. → **Fix:** Set `UseFileScale = false` when you want an exact factor.
- **Symptom:** `transform.localScale` does not reflect `ScaleFactor` → **Cause:** scale is baked into vertex and node positions. → **Fix:** Measure renderer bounds instead.
- **Symptom:** Meshes look split or vertex counts change → **Cause:** `MergeVertices` (default `true`) merges duplicates. → **Fix:** Set `MergeVertices = false` if you need original vertex order.
- **Symptom:** `ShowLoadingWarnings` has no effect → **Cause:** it only works in builds with the `DEBUG` define; otherwise it is always `false`. → **Fix:** Use a development build or the Editor.
- **Symptom:** Console shows `Assertion failed on expression: 'ValidTRS()'` while loading → **Cause:** in 2.6.8, `PivotPosition` `Center` or `Bottom` logs this Unity assertion during loading; the model still loads. → **Fix:** Keep `PivotPosition.Default` when a clean Console matters, and position the loaded root yourself from its renderer bounds.
- **Symptom:** Animations break after enabling `DisableObjectsRenaming` → **Cause:** duplicate names prevent curve binding. → **Fix:** Leave it `false` for animated models.

## Boundaries

- `AssetLoaderOptions` affects runtime loading only; Editor imports use the importer's own settings (`trilib-2-import-in-editor`).
- `DoubleSidedMaterials` is obsolete and has no effect.
- Options cannot change format limitations listed in `Assets/TriLib/TriLibCore/KnownIssues.txt`.
