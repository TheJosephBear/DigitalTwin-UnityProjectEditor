---
name: trilib-2-materials-and-textures
description: "Use this skill whenever a TriLib-loaded model has material, shader or texture problems, or textures must come from a custom source — e.g. 'my loaded model is pink in URP', 'textures missing on the runtime model', 'transparency is wrong on the imported model', 'load textures from my database instead of disk', 'support tiff textures', 'colors look washed out'. Covers how TriLib picks material mappers per render pipeline, which package folders each pipeline needs, alpha modes, color options, custom TextureMapper and ExternalDataMapper classes, TIFF textures, and Draco files. Do NOT use for general loading calls (see trilib-2-load-models-at-runtime), scale/collider/mesh options (see trilib-2-configure-loader-options), or Editor-time extraction of materials from imported files (see trilib-2-import-in-editor). When in doubt whether a runtime model's material or texture issue could involve TriLib, use this skill — Prerequisites shows how to confirm the asset is installed."
metadata:
  asset: "TriLib 2 - Model Loading Package"
  publisher: "Ricardo Reis"
  asset-version: "2.6.8"
  skill-version: "1.0.2"
  unity: "2022.3.8+"
  render-pipelines: "Built-in, URP, HDRP"
  category: "tools/modeling"
  asset-store-url: "https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548"
  documentation-url: "https://ricardoreis.net/trilib/trilib2/docs/"
  support-url: "https://ricardoreis.net/contact/"
  last-verified: "2026-11-13"
---

# Materials, Textures and Mappers in TriLib 2

This skill lets an agent diagnose and fix how TriLib turns a model's materials and textures into Unity materials at runtime: choosing the right material mappers for the active render pipeline, making sure the required package folders are present, and feeding textures or companion files from custom sources through mappers.

## When to use this skill

- "everything I load is pink / magenta"
- "the model loads but has no textures"
- "glass and leaves are opaque" / "everything is transparent"
- "my textures are stored in a database / asset bundle / encrypted archive"
- "load models that use .tif textures"
- "Draco compressed models fail to load"
- "colors look too bright/dark compared to the modelling tool"

Not for:
- Loading calls and callbacks → `trilib-2-load-models-at-runtime`
- Scale, colliders, mesh flags → `trilib-2-configure-loader-options`
- Extracting materials and textures as assets from Editor imports → `trilib-2-import-in-editor`

## Prerequisites

- TriLib 2.6.8 extracted (default folder `Assets/TriLib`), Unity 2022.3.8 or newer.
- Install check: the type `TriLibCore.Mappers.MaterialMapper` exists:

```csharp
var installed = System.AppDomain.CurrentDomain.GetAssemblies()
    .Any(a => a.GetType("TriLibCore.Mappers.MaterialMapper") != null);
```

  (requires `using System.Linq;`). If it fails but `Assets/TriLibInstaller` exists, extract TriLib first (`trilib-2-setup-and-overview`); otherwise tell the user TriLib 2 is required: https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548
- Know the active pipeline: `UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline` is `null` on Built-in; otherwise its type name contains `Universal` or `HDRenderPipeline`.

## Quick start

Check that the loader has usable material mappers for the current pipeline.

1. Create `Assets/Editor/TriLibMapperCheck.cs`:

```csharp
using TriLibCore;
using UnityEditor;
using UnityEngine;

public static class TriLibMapperCheck
{
    [MenuItem("Tools/TriLib Mapper Check")]
    public static void Run()
    {
        var options = AssetLoader.CreateDefaultLoaderOptions(false, true);
        Debug.Log($"Pipeline mapper: {AssetLoader.GetCompatibleMaterialMapperName()}");
        if (options.MaterialMappers == null || options.MaterialMappers.Length == 0)
        {
            Debug.LogError("No usable TriLib material mappers.");
            return;
        }
        foreach (var mapper in options.MaterialMappers)
        {
            Debug.Log($"Mapper: {mapper.GetType().Name}, CheckingOrder {mapper.CheckingOrder}");
        }
    }
}
```

2. Run `Tools > TriLib Mapper Check`.

Expected result: the Console lists up to three mappers — `glTF2StandardMaterialMapper` (order 2), `AutodeskInteractiveStandardMaterialMapper` (order 1) and the pipeline mapper (order 0). The pipeline mapper's type is `CustomizableMaterialMapper` on Built-in and URP (loaded from `StandardMaterialMapper.asset` / `UniversalRPMaterialMapper.asset` in `Assets/TriLib/TriLibCore/Resources/Mappers/Material/`) and `HDRPMaterialMapper` on HDRP; `Pipeline mapper:` prints the asset name TriLib looked for. A missing entry tells you which package folder is missing (see the next workflow).

## Workflows

### Workflow: Fix pink or missing materials by pipeline

**Goal:** Make sure the mapper and shader assets for the active pipeline are in the project.

**Steps:**
1. Understand the selection: mappers are tried from the highest `CheckingOrder` down, and the first whose `IsCompatible` returns `true` creates the material.
   - `glTF2StandardMaterialMapper` (2) handles only materials coming from the glTF 2 reader.
   - `AutodeskInteractiveStandardMaterialMapper` (1) handles materials that use a roughness setup.
   - The pipeline mapper (0) handles everything else (for example OBJ, STL, PLY, 3MF, DAE and non-roughness FBX materials).
2. Confirm these folders exist (re-run `TriLib > Extract TriLib Package` to add any that are missing):
   - All pipelines: `Assets/TriLib/TriLibExtras/TriLibMaterialMappers` (contains `TriLibGltfMaterials` and `TriLibAutodeskInteractiveMaterials`).
   - URP: `Assets/TriLib/TriLibUniversalRP` — provides the URP preset materials the URP mapper asset points to.
   - HDRP: `Assets/TriLib/TriLibHDRP` — provides the `HDRPMaterialMapper` class and its preset materials.
   - Built-in: the pipeline mapper and its materials ship in `TriLibCore`.
3. A mapper is only added when its preset shader compiles; if the shader resolves to an error shader it is skipped silently. After switching pipelines, re-import the TriLib folders so their materials and shaders are rebuilt for the new pipeline.
4. Re-run the Quick start check.

**Expected result:** All three mappers are listed and loaded models render with lit materials.

### Workflow: Control transparency

**Goal:** Get correct opaque, cutout and transparent materials.

**Steps:**
1. `AssetLoaderOptions.AlphaMaterialMode` (`TriLibCore.General.AlphaMaterialMode`: `None`, `Cutout`, `Transparent`, `CutoutAndTransparent`; default `CutoutAndTransparent`).
2. `ScanForAlphaPixels` (default `true`) inspects texture pixels to decide whether a material needs alpha; set `false` to trust material data only and load faster.
3. `AlphaMaterialMode` is ignored by mappers that use a shader variant collection (the glTF2 and Autodesk Interactive mappers).

**Expected result:** Foliage uses cutout, glass uses transparency, solid parts stay opaque.

### Workflow: Fix color and texture appearance

**Goal:** Match colors and normal maps to the source.

**Steps:**
1. `LoadTexturesAsSRGB` (default `true`) — set `false` to load color textures (diffuse, emission, specular, transparency) as linear. Normal, metallic, glossiness/roughness, occlusion and displacement maps are always loaded as linear, whatever this option says. Only matters in Linear color space projects.
2. `ApplyGammaCurveToMaterialColors` (default `false`) — TriLib already applies gamma correction to formats that store linear colors; enable this to apply it to every format.
3. `FixNormalMaps` (default `false`) — swaps the normal-map channel order (ABBR instead of RGBA) for normal maps that look wrong.
4. `ApplyTexturesOffsetAndScaling` (default `true`) — disable to ignore texture tiling and offset from the file.

**Expected result:** Colors and bump detail match the authoring tool.

### Workflow: Supply textures from a custom source

**Goal:** Load textures that are not next to the model on disk.

**Steps:**
1. Subclass `TriLibCore.Mappers.TextureMapper` and override `Map(TextureLoadingContext textureLoadingContext)`. Set `textureLoadingContext.Stream` when you can provide the texture; leave it unset to let the next mapper or TriLib's default lookup try.

```csharp
using System.IO;
using TriLibCore;
using TriLibCore.Mappers;
using TriLibCore.Utils;

public class MyTextureMapper : TextureMapper
{
    public override void Map(TextureLoadingContext textureLoadingContext)
    {
        var shortName = FileUtils.GetShortFilename(textureLoadingContext.Texture.Filename);
        var bytes = MyStorage.TryGetBytes(shortName);
        if (bytes != null)
        {
            textureLoadingContext.Stream = new MemoryStream(bytes);
        }
    }
}
```

   (`MyStorage` stands for the project's own storage code.)
2. For companion files such as `.mtl` or `.bin`, subclass `TriLibCore.Mappers.ExternalDataMapper` and implement `public override Stream Map(AssetLoaderContext assetLoaderContext, string originalFilename, out string finalPath)`.
3. Assign them, keeping any texture mappers already present:

```csharp
var mapper = UnityEngine.ScriptableObject.CreateInstance<MyTextureMapper>();
var existing = options.TextureMappers ?? new TextureMapper[0];
var list = new System.Collections.Generic.List<TextureMapper>(existing) { mapper };
options.TextureMappers = list.ToArray();
options.ExternalDataMapper = UnityEngine.ScriptableObject.CreateInstance<MyExternalDataMapper>();
```

4. Texture mappers run from the highest `CheckingOrder` down until one provides data.

**Expected result:** Models load fully textured from the custom source. A complete in-memory example is `Assets/TriLib/TriLibSamples/SimpleCustomAssetLoader/SimpleCustomAssetLoaderSample.unity`; the zip loaders and the file picker add their own mappers automatically.

### Workflow: Load TIFF textures

**Goal:** Decode `.tif`/`.tiff` textures.

**Steps:**
1. Make sure `Assets/TriLib/TriLibExtras/TriLibTiff` was extracted.
2. Add a `TriLibCore.Tiff.TiffTextureMapper` to `TextureMappers` (append as shown above):

```csharp
var tiff = UnityEngine.ScriptableObject.CreateInstance<TriLibCore.Tiff.TiffTextureMapper>();
```

**Expected result:** TIFF-textured models show their textures.

### Workflow: Load Draco-compressed files

**Goal:** Decode Draco mesh compression in glTF 2 files.

**Steps:**
1. Open `Edit > Project Settings > TriLib` and enable **Enable glTF2 Draco decompression (Experimental)**. This adds the `TRILIB_DRACO` scripting define and triggers a recompile.
2. Native decoders ship in `Assets/TriLib/TriLibExtras/TriLibGltfDraco/Plugins` for Windows x64, macOS, Linux x86_64, Android and iOS.

**Expected result:** Draco-compressed files load. Not available on WebGL; skinned Draco meshes are not supported.

## Verification

- The Quick start check lists the expected mappers for the active pipeline.
- In `onMaterialsLoad`, every `Renderer.sharedMaterials` entry is non-null and its `shader.name` is not `Hidden/InternalErrorShader`.
- For a textured test model, at least one material has a texture assigned (`material.GetTexturePropertyNames()` with a non-null `GetTexture`).
- No Console warning "TriLib could not find any suitable MaterialMapper in the project."

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `TriLibCore.AssetLoader.GetCompatibleMaterialMapperName()` | static method | Name of the pipeline mapper TriLib will use |
| `AssetLoaderOptions.MaterialMappers` | `MaterialMapper[]` | Mappers tried by descending `CheckingOrder` |
| `TriLibCore.Mappers.glTF2StandardMaterialMapper` / `AutodeskInteractiveStandardMaterialMapper` | ScriptableObject | Fast specialized mappers (added by default) |
| `TriLibCore.Utils.GltfMaterialsHelper.SetupStatic(ref options)` / `AutodeskInteractiveMaterialsHelper.SetupStatic(ref options)` | static method | Add a specialized mapper to options built by hand |
| `TriLibCore.Mappers.TextureMapper.Map(TextureLoadingContext)` | virtual method | Provide texture streams |
| `TriLibCore.Mappers.ExternalDataMapper.Map(AssetLoaderContext, string, out string)` | abstract method | Provide companion-file streams |
| `TriLibCore.Tiff.TiffTextureMapper` | TextureMapper | TIFF decoding |
| `AssetLoaderOptions.AlphaMaterialMode` | enum field | Opaque/cutout/transparent policy |

## Common issues

- **Symptom:** Pink materials in URP/HDRP → **Cause:** the pipeline folder (`TriLibUniversalRP` / `TriLibHDRP`) or `TriLibMaterialMappers` was not extracted, or their shaders were not rebuilt after a pipeline switch. → **Fix:** Re-extract and re-import those folders.
- **Symptom:** "TriLib could not find any suitable MaterialMapper in the project." → **Cause:** none of the mapper presets has a usable shader. → **Fix:** Same as above; confirm the pipeline package itself is installed.
- **Symptom:** Custom texture mapper stops zip or file-picker textures from working → **Cause:** `TextureMappers` was replaced instead of appended. → **Fix:** Append to the existing array.
- **Symptom:** OBJ/STL materials wrong while glTF ones are fine → **Cause:** only the specialized mappers are present; the pipeline mapper (order 0) is missing. → **Fix:** Extract the folder for your pipeline.
- **Symptom:** The `TriLibCore.URP.Mappers.UniversalRPMaterialMapper`, `TriLibCore.HDRP.Mappers.HDRPMaterialMapper` or `TriLibCore.Mappers.StandardMaterialMapper` classes show obsolete warnings in custom code → **Cause:** deprecated in 2.6.8. → **Fix:** Do not reference them directly; derive custom mappers from `TriLibCore.Mappers.StandardMaterialMapperBase` or use `Assets > Create > TriLib > Mappers > Material > Customizable Material Mapper`.

## Boundaries

- TriLib converts material data to Unity's standard lit shaders for each pipeline; exotic shading networks are approximated, not reproduced.
- `DoubleSidedMaterials` is obsolete and has no effect.
- Known material limitations (multiple FBX texture layers, 3MF PBR specular) are listed in `Assets/TriLib/TriLibCore/KnownIssues.txt`.
