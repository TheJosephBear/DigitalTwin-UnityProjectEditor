---
name: trilib-2-setup-and-overview
description: "Use this skill whenever the user mentions TriLib or wants to set up runtime 3D model loading in Unity — e.g. 'is TriLib installed?', 'install/extract TriLib', 'I imported TriLib from the Asset Store and nothing shows up', 'which TriLib folders do I need for URP', 'what formats can TriLib load', 'set up TriLib in a new project', 'TriLib project settings', 'reference TriLib from my assembly definition', 'where are the TriLib samples'. Covers what TriLib 2 is, the install check, extracting the package with the TriLib installer, the folder layout and which folders each pipeline and feature needs, Project Settings toggles and scripting defines, assembly references, samples, and an index of the other TriLib skills. Do NOT use for writing loading code (see trilib-2-load-models-at-runtime) or fixing materials (see trilib-2-materials-and-textures). When in doubt whether a Unity model-loading request could involve TriLib, use this skill first — Prerequisites shows how to confirm the asset is installed."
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

# Set Up TriLib 2

TriLib 2 is a runtime 3D model loader for Unity: it loads `fbx`, `gltf`, `glb`, `obj`, `stl`, `ply`, `3mf`, `dae` and `zip` archives from files, streams, URLs or user-picked files while the app runs, on desktop, mobile and WebGL, and adds Editor importers for `gltf`, `glb`, `ply`, `3mf` and `stl`. This skill lets an agent confirm TriLib is installed, extract it, pick the right folders for the project's render pipeline, configure its project settings, and route the task to the right TriLib skill.

## When to use this skill

- "do I have TriLib in this project?"
- "I bought TriLib, imported it, now what?"
- "extract TriLib" / "update TriLib to 2.6.8"
- "which folders do I need for URP / HDRP?"
- "disable FBX support in builds to save size"
- "my asmdef can't find AssetLoader"
- "show me the TriLib samples"

Not for:
- Writing load code → `trilib-2-load-models-at-runtime`, `trilib-2-load-from-url`, `trilib-2-file-picker`
- Settings of a specific load → `trilib-2-configure-loader-options`
- Pink materials, texture sources → `trilib-2-materials-and-textures`
- Characters and animation → `trilib-2-humanoid-avatars-and-animation`
- Files inside `Assets/` → `trilib-2-import-in-editor`

## Prerequisites

- Unity 2022.3.8 or newer; Built-in, URP or HDRP.
- Install check — run this first and branch on the result:

```csharp
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class TriLibInstallCheck
{
    [MenuItem("Tools/TriLib Install Check")]
    public static void Run()
    {
        var extracted = System.AppDomain.CurrentDomain.GetAssemblies()
            .Any(a => a.GetType("TriLibCore.AssetLoader") != null);
        var version = AssetDatabase.FindAssets("TriLibInstalledVersion t:TextAsset")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith("TriLibInstalledVersion.txt"))
            .Select(p => File.ReadAllText(p).Trim())
            .FirstOrDefault();
        var installerPackage = AssetDatabase.FindAssets("t:DefaultAsset")
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(p => p.EndsWith("trilibcontents.unitypackage"));
        Debug.Log($"TriLib extracted: {extracted}, version: {version ?? "none"}, installer package: {installerPackage ?? "none"}");
    }
}
```

- Interpret the result:
  - `extracted: True` — TriLib is ready; continue with the skill for the task.
  - `extracted: False` and an installer package path — TriLib was imported from the Asset Store but not extracted yet: follow **Workflow: Extract TriLib**.
  - Neither — TriLib is not in the project. Tell the user to get TriLib 2 from https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548 and import it with `Window > Package Manager > My Assets`.

## Quick start

Confirm TriLib works by opening a shipped sample.

1. Run the install check above; it must report `extracted: True`.
2. Open `Assets/TriLib/TriLibSamples/LoadModelFromFile/LoadModelFromFile.unity`.
3. Enter Play mode.

Expected result: the sample loads `Assets/TriLib/TriLibSamples/LoadModelFromFile/Models/TriLibSampleModel.obj` into the scene with its texture, and the Console has no errors.

## Workflows

### Workflow: Extract TriLib

**Goal:** Turn the Asset Store import into a working TriLib installation.

**Steps:**
1. The Asset Store package contains `Assets/TriLibInstaller` with `trilibcontents.unitypackage` and an Editor window. The **TriLib Installer** window opens automatically after import (unless **Do not show this dialog anymore** was ticked); it can be opened at any time with `TriLib > Extract TriLib Package`.
2. If an older TriLib exists, the user should back it up, close Unity, delete the old `TriLib` folder with the operating system's file explorer (not from inside Unity), and reopen Unity before extracting. The installer warns about this and shows a confirmation dialog when it detects another version.
3. Click **Extract Package**. Unity's **Import Unity Package** dialog opens; choose the folders (see the next workflow) and click **Import**.
4. An agent cannot click through dialogs. With the user's explicit consent, it can extract everything non-interactively:

```csharp
UnityEditor.AssetDatabase.ImportPackage("Assets/TriLibInstaller/trilibcontents.unitypackage", false);
```

   Use the path reported by the install check if the package was moved. This imports **all** folders, including every render-pipeline folder and the samples.
5. After the import and recompile, run the install check again.

**Expected result:** `Assets/TriLib/TriLibCore/Scripts/TriLibInstalledVersion.txt` contains `2.6.8`, and `TriLib > Extract TriLib Package` reports that TriLib 2.6.8 is already installed.

### Workflow: Choose folders for the project

**Goal:** Extract only what the project needs.

**Steps:**
1. Use this map (all under `Assets/TriLib/`):

| Folder | Needed when |
|---|---|
| `TriLibCore` | Always |
| `TriLibExtras/TriLibMaterialMappers` | Always recommended — glTF 2 and Autodesk Interactive material mappers, used by the default options |
| `TriLibUniversalRP` | URP projects — material mapper for formats the specialized mappers do not handle |
| `TriLibHDRP` | HDRP projects — same role for HDRP |
| `TriLibStandaloneFileBrowser` | Native file/folder pickers (`trilib-2-file-picker`) |
| `TriLibExtras/TriLibGltfDraco` | Draco-compressed glTF 2 files |
| `TriLibExtras/TriLibTiff` | TIFF textures |
| `TriLibExtras/TriLibBlendShapePlayer` | Faster blend shape playback |
| `TriLibExtras/TriLibLegacyHumanoid` | Playing runtime animations on Humanoid characters (experimental) |
| `TriLibSamples` | Learning and testing; requires `TriLibStandaloneFileBrowser`, `TriLibLegacyHumanoid` and the Input System package |

2. Built-in projects can skip `TriLibUniversalRP` and `TriLibHDRP`.

**Expected result:** The project compiles without missing-type errors and materials render (verify with `trilib-2-materials-and-textures`).

### Workflow: Configure project-wide TriLib settings

**Goal:** Enable optional features or remove unused readers.

**Steps:**
1. Open `Edit > Project Settings > TriLib`.
2. **Runtime Importing** — toggles such as **Disable runtime FBX importing** remove a reader from builds (defines `TRILIB_DISABLE_FBX_IMPORT`, `TRILIB_DISABLE_GLTF_IMPORT`, `TRILIB_DISABLE_OBJ_IMPORT`, `TRILIB_DISABLE_STL_IMPORT`, `TRILIB_DISABLE_PLY_IMPORT`, `TRILIB_DISABLE_3MF_IMPORT`, `TRILIB_DISABLE_DAE_IMPORT`).
3. **Editor Importing** — **Loading timeout** and the **Disable in editor ... importing** toggles (see `trilib-2-import-in-editor`).
4. **Misc Options** — **Enable UWP threaded loading (Experimental)** (`TRILIB_ENABLE_UWP_THREADS`), **Enable glTF2 Draco decompression (Experimental)** (`TRILIB_DRACO`), **Force synchronous loading** (`TRILIB_FORCE_SYNC`), **Change thread names (Debug purposes only)**, **Disable asset loader options validations**, **Show advanced memory usage (Windows only)**.
5. Toggles write scripting defines only for the **currently selected build target**. From code: `TriLibCore.Editor.TriLibDefineSymbolsHelper.UpdateSymbol("TRILIB_DRACO", true);` and `TriLibDefineSymbolsHelper.IsSymbolDefined("TRILIB_DRACO")`.
6. The page also has **Version Notes**, **API Reference**, **Wiki**, **Discord Server** and **Support** buttons.

**Expected result:** After the recompile, `Player Settings > Other Settings > Scripting Define Symbols` for the active target contains the chosen defines.

### Workflow: Reference TriLib from assembly definitions

**Goal:** Use TriLib from code that lives in a custom `.asmdef`.

**Steps:**
1. Scripts in the default `Assembly-CSharp` need nothing: TriLib's assemblies are auto-referenced.
2. In a custom `.asmdef`, add references to `TriLibCore` (contains `AssetLoader`, `AssetDownloader`, mappers) and `TriLibCore.Source` (contains `AssetLoaderOptions`, `AssetLoaderContext`, interfaces).
3. Add `TriLibCore.SFB` for the file picker, `TriLibCore.LegacyHumanoidPlayer`, `TriLibCore.BlendShapePlayer` or `TriLibCore.Tiff` when using those extras, and `TriLibCore.Editor` for Editor tooling.

**Expected result:** The assembly compiles with `using TriLibCore;`.

### Workflow: Explore the samples

**Goal:** Find a working reference for a task.

**Steps:**
1. Scenes under `Assets/TriLib/TriLibSamples/`:
   - `LoadModelFromFile/LoadModelFromFile.unity` — load from a path
   - `LoadModelFromStream/LoadModelFromStream.unity` — load from a `Stream` with custom mappers
   - `LoadModelFromURL/LoadModelFromURL.unity` — download from a URL
   - `LoadModelFromFilePicker/LoadModelFromFilePicker.unity` — native file picker
   - `CancelLoading/CancelLoading.unity` — cancellation
   - `ListModelResources/ListModelResources.unity` — list the files a model used
   - `UserPropertiesLoading/UserPropertiesLoadingSample.unity` — custom properties
   - `SimpleCustomAssetLoader/SimpleCustomAssetLoaderSample.unity` — load everything from memory
   - `LoadExtraAnimations/LoadExtraAnimations.unity` — merge animation files
   - `AvatarLoader/AvatarLoader.unity` — Humanoid character loading and Legacy Humanoid playback
   - `AssetViewer/AssetViewer.unity` — full model viewer
2. The samples use the Input System UI module. If a scene still has a `StandaloneInputModule` while the new Input System is active, TriLib shows an **Update EventSystem** dialog asking you to replace it with `InputSystemUIInputModule`.

**Expected result:** The chosen sample runs in Play mode.

## Verification

- The install check prints `TriLib extracted: True, version: 2.6.8`.
- `Edit > Project Settings > TriLib` opens without the error "Could not find TriLibReaders.cs file. Please re-import TriLib package."
- `TriLibCore.Readers.Extensions` (runtime) lists the expected extensions for the enabled readers.
- The Console has no compile errors after extraction.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `TriLib > Extract TriLib Package` | menu | Opens the TriLib Installer |
| `UnityEditor.AssetDatabase.ImportPackage(path, false)` | Unity API | Non-interactive extraction of all folders |
| `Edit > Project Settings > TriLib` | settings page | Reader toggles, Draco, sync loading, Editor timeout |
| `TriLibCore.Editor.TriLibDefineSymbolsHelper.UpdateSymbol(string, bool)` / `IsSymbolDefined(string)` | static methods | Manage TriLib defines for the selected build target |
| `TriLibCore.Readers.Extensions` | static property | Runtime-supported extensions |
| `Assets/TriLib/TriLibCore/KnownIssues.txt` | file | Known format limitations |

### Skill index

- `trilib-2-load-models-at-runtime` — load from paths, streams, bytes and zips; callbacks, cancel, unload.
- `trilib-2-load-from-url` — download and load over HTTP(S).
- `trilib-2-file-picker` — let users pick files or folders on every platform.
- `trilib-2-configure-loader-options` — scale, colliders, meshes, cameras, lights, previews, user properties.
- `trilib-2-materials-and-textures` — pipeline material mappers, transparency, custom texture sources, TIFF, Draco.
- `trilib-2-humanoid-avatars-and-animation` — Humanoid avatars, controllers, clip playback, Legacy Humanoid player, blend shapes.
- `trilib-2-import-in-editor` — Editor importers for gltf/glb/ply/3mf/stl, extraction, conflicts.

## Common issues

- **Symptom:** After the Asset Store import, `using TriLibCore;` does not compile → **Cause:** only the installer was imported. → **Fix:** Extract TriLib (`TriLib > Extract TriLib Package`).
- **Symptom:** Compile errors or duplicate types after updating → **Cause:** files of the previous version remained. → **Fix:** Back up, close Unity, delete the `TriLib` folder from the OS file explorer, reopen and extract again.
- **Symptom:** Installer window opens on every reload → **Cause:** extraction never completed (no `TriLibInstalledVersion.txt` with `2.6.8`). → **Fix:** Extract, or tick **Do not show this dialog anymore**.
- **Symptom:** Error "Could not find TriLibReaders.cs file. Please re-import TriLib package." → **Cause:** `TriLibCore` is incomplete. → **Fix:** Re-extract.
- **Symptom:** A define affects only one platform → **Cause:** defines are written for the selected build target. → **Fix:** Switch target and toggle again.
- **Symptom:** Old install warning "An outdated TriLib installation was detected (TriLibCore.dll found)." → **Cause:** a pre-source-code TriLib version is present. → **Fix:** Remove it as above before extracting.

## Boundaries

- TriLib is a loader, not an exporter (the publisher sells TriLib Exporter separately).
- Format limitations are listed in `Assets/TriLib/TriLibCore/KnownIssues.txt` (for example multiple FBX texture layers, `EXT_meshopt_compression`, Draco skinned meshes, 3MF Beam Lattice).
- Support channels: documentation https://ricardoreis.net/trilib/trilib2/docs/, support https://ricardoreis.net/contact/.
