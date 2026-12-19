---
name: trilib-2-import-in-editor
description: "Use this skill whenever the user wants to bring .gltf, .glb, .ply, .3mf or .stl files into the Unity project as assets with TriLib's Editor importers, or has trouble with those imports — e.g. 'drag a glb into Assets and use it in my scene', 'import this stl as a prefab', 'my ply file doesn't import', 'extract the materials from the imported glb so I can edit them', 'TriLib conflicts with another glTF importer', 'change the scale of an imported 3mf'. Covers the TriLib ScriptedImporters, editing their import settings in the Inspector or from Editor scripts, material and texture extraction, remapping, the Editor loading timeout, and disabling TriLib importers. Do NOT use for loading models while the game runs (see trilib-2-load-models-at-runtime) or for .fbx/.obj/.dae files in Assets, which Unity's own model importer handles. When in doubt whether an Editor model-import request could involve TriLib, use this skill — Prerequisites shows how to confirm the asset is installed."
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

# Import Models in the Editor with TriLib 2

This skill lets an agent import `.gltf`, `.glb`, `.ply`, `.3mf` and `.stl` files placed under `Assets/` as regular Unity assets through TriLib's ScriptedImporters, adjust their import settings, extract materials and textures into editable project assets, and resolve conflicts with other importers.

## When to use this skill

- "I dropped a .glb into Assets, how do I put it in the scene?"
- "import these STL parts and add them to the level"
- "make the imported model's materials editable"
- "extract the textures from the glb into a folder"
- "the imported 3mf is the wrong size"
- "another package also imports glTF, they fight"
- "importing a huge ply times out"

Not for:
- Loading files while the app runs → `trilib-2-load-models-at-runtime`
- `.fbx`, `.obj`, `.dae` inside `Assets/` — Unity's built-in model importer handles them; TriLib has no Editor importer for these extensions.

## Prerequisites

- TriLib 2.6.8 extracted (default folder `Assets/TriLib`), Unity 2022.3.8 or newer.
- Install check (Editor script): the type `TriLibCore.Editor.TriLibScriptedImporter` exists:

```csharp
var installed = System.AppDomain.CurrentDomain.GetAssemblies()
    .Any(a => a.GetType("TriLibCore.Editor.TriLibScriptedImporter") != null);
```

  (requires `using System.Linq;`). For an existing file, `AssetImporter.GetAtPath(path) is TriLibCore.Editor.TriLibScriptedImporter` confirms TriLib imported it.
- If the check fails but `Assets/TriLibInstaller` exists, extract TriLib first (`trilib-2-setup-and-overview`); otherwise tell the user TriLib 2 is required: https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548
- The matching **Disable in editor ... importing** toggle in `Edit > Project Settings > TriLib` must be off for the file type.

## Quick start

1. Copy the model file into the project, for example `Assets/Models/part.stl` (with an Editor script: `System.IO.File.Copy(source, "Assets/Models/part.stl")` followed by `AssetDatabase.ImportAsset("Assets/Models/part.stl")`).
2. Wait for the import to finish. In the Project window, the file shows as a model asset with sub-assets (meshes, materials, textures).
3. Drag the asset into the Hierarchy, or instantiate it from an Editor script:

```csharp
using UnityEditor;
using UnityEngine;

public static class PlaceImportedModel
{
    [MenuItem("Tools/Place Imported Part")]
    public static void Place()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/part.stl");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        Undo.RegisterCreatedObjectUndo(instance, "Place Imported Part");
        Selection.activeGameObject = instance;
    }
}
```

Expected result: the Hierarchy contains a GameObject named after the file, with mesh renderers whose meshes are sub-assets of `Assets/Models/part.stl`; the scene keeps the model after saving and reopening.

## Workflows

### Workflow: Change import settings

**Goal:** Adjust scale, materials, animation type and other options of an imported file.

**Steps:**
1. Select the file in the Project window. The Inspector shows TriLib's import settings with tabs **Model**, **Rig**, **Animations**, **Materials**, **Textures**, **Misc.** These are the same fields as `AssetLoaderOptions` (see `trilib-2-configure-loader-options` for their meaning).
2. Change values, then click **Apply**.
3. From an Editor script:

```csharp
using TriLibCore.Editor;
using UnityEditor;

var importer = (TriLibScriptedImporter)AssetImporter.GetAtPath("Assets/Models/part.stl");
var options = importer.AssetLoaderOptions;
options.ScaleFactor = 0.001f;
options.GenerateColliders = true;
importer.AssetLoaderOptions = options;
importer.SaveAndReimport();
```

4. The options are stored as JSON in the importer's `userData` (inside the `.meta` file). `UseCoroutines` and `AddAssetUnloader` are always forced to `false` for Editor imports.

**Expected result:** After reimport, the asset reflects the new settings (for example, meshes 1000 times smaller and `MeshCollider`s on the prefab).

### Workflow: Extract materials and textures

**Goal:** Turn embedded materials and textures into standalone, editable project assets.

**Steps:**
1. Select the file. In the **Materials** tab, enable **Extract Materials** and set **Extraction Path** to a project folder. In the **Textures** tab, enable **Extract Textures** and set its **Extraction Path**.
2. Click **Apply**. Extraction runs automatically after the reimport (there is no separate Extract button).
3. From an Editor script, set `options.ExtractMaterials = true; options.MaterialsExtractionPath = "Assets/Models/Materials";` (and `ExtractTextures` / `TexturesExtractionPath`), assign `importer.AssetLoaderOptions = options;`, and call `importer.SaveAndReimport()`. The folder must already exist (`AssetDatabase.IsValidFolder` must return `true`); create it first with `AssetDatabase.CreateFolder("Assets/Models", "Materials")`.
4. Extracted materials are saved as `.mat`, textures as `.asset` files named after the sub-asset (invalid filename characters become `_`). The imported model is remapped to use them.
5. If a file with the same name already exists in the extraction folder, TriLib reuses (remaps to) it instead of overwriting it. To re-extract, delete the existing files first.

**Expected result:** The extraction folders contain the materials and textures, and editing an extracted material changes the model in every scene.

### Workflow: Resolve conflicts with other importers

**Goal:** Let another package import an extension TriLib also handles.

**Steps:**
1. Open `Edit > Project Settings > TriLib`, section **Editor Importing**.
2. Enable the relevant toggle: **Disable in editor glTF2 importing**, **Disable in editor PLY importing**, **Disable in editor 3MF importing**, or **Disable in editor STL importing**. Each adds a scripting define (`TRILIB_DISABLE_EDITOR_GLTF_IMPORT`, `TRILIB_DISABLE_EDITOR_PLY_IMPORT`, `TRILIB_DISABLE_EDITOR_3MF_IMPORT`, `TRILIB_DISABLE_EDITOR_STL_IMPORT`) to the currently selected build target and recompiles scripts.
3. Reimport the affected files (right-click > **Reimport**).

**Expected result:** The files are imported by the other importer. Runtime loading of those formats is unaffected (runtime toggles are separate).

### Workflow: Import very large files

**Goal:** Avoid timeouts on big imports.

**Steps:**
1. Open `Edit > Project Settings > TriLib` and raise **Loading timeout** (seconds, default `180`) under **Editor Importing**. It is stored in `EditorPrefs` key `TriLibTimeout`, so it applies per machine, not per project.
2. Reimport the file.

**Expected result:** The import completes without a timeout error.

## Verification

- `AssetImporter.GetAtPath(path) is TriLibCore.Editor.TriLibScriptedImporter` is `true` for the file.
- `AssetDatabase.LoadAssetAtPath<GameObject>(path) != null`.
- `AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().Any()` is `true` for files with geometry.
- When extraction is enabled, the extraction folders contain `.mat` / `.asset` files.
- No import errors for the file in the Console.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `TriLibCore.Editor.TriLibScriptedImporter` | ScriptedImporter base | Base of TriLib's Editor importers |
| `TriLibGLTFScriptedImporter` / `TriLibPLYScriptedImporter` / `TriLib3MFScriptedImporter` / `TriLibSTLScriptedImporter` | ScriptedImporter | `gltf`+`glb`, `ply`, `3mf`, `stl` |
| `TriLibScriptedImporter.AssetLoaderOptions` | property | Read/write import settings (stored in `userData`) |
| `AssetLoaderOptions.ExtractMaterials` / `MaterialsExtractionPath` | Editor-only fields | Material extraction |
| `AssetLoaderOptions.ExtractTextures` / `TexturesExtractionPath` | Editor-only fields | Texture extraction |
| `Edit > Project Settings > TriLib` | settings page | Timeout and importer toggles |

## Common issues

- **Symptom:** A `.gltf`/`.glb` file is imported by a different package → **Cause:** two importers claim the extension. → **Fix:** Disable one side (TriLib toggle above, or the other package's setting) and reimport.
- **Symptom:** "TriLib could not extract the materials from "...", as "..." is not a valid project folder..." → **Cause:** extraction enabled without a folder inside `Assets/`. → **Fix:** Set **Extraction Path** to a project folder and Apply.
- **Symptom:** Re-extraction does not update files → **Cause:** existing files with the same names are reused. → **Fix:** Delete them, then reimport.
- **Symptom:** Import error mentioning a timeout → **Cause:** **Loading timeout** too low for the file. → **Fix:** Raise it.
- **Symptom:** `.fbx` settings show Unity's Model importer, not TriLib's → **Cause:** expected; TriLib has no Editor importer for `.fbx`, `.obj` or `.dae`. → **Fix:** Use Unity's importer, or load those files at runtime with TriLib.
- **Symptom:** Toggling an importer has no effect on another platform → **Cause:** defines are written only for the selected build target. → **Fix:** Switch the build target and toggle again, or set the define for each target with `PlayerSettings.SetScriptingDefineSymbols`.

## Boundaries

- Editor importers exist only for `gltf`, `glb`, `ply`, `3mf` and `stl`.
- Imported files load synchronously during import; very large files block the Editor while importing.
- Animated imports produce legacy clips (see `trilib-2-humanoid-avatars-and-animation`).
