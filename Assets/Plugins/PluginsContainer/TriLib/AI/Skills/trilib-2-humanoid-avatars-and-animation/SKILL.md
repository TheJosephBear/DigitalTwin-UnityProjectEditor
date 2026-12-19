---
name: trilib-2-humanoid-avatars-and-animation
description: "Use this skill whenever the user wants to load a rigged character or animations at runtime with TriLib and drive it with Unity's animation systems — e.g. 'load a mixamo character at runtime and make it walk', 'import an avatar from a file and use my animator controller', 'load extra animation files onto my loaded model', 'play the animations that came with the model', 'my runtime character T-poses', 'Could not create an Avatar', 'retarget a runtime animation to my humanoid', 'lip sync on loaded characters'. Covers AnimationType, HumanoidAvatarMapper assets, AnimatorControllers, legacy clip playback and merging, the experimental TriLibLegacyHumanoid player, blend shapes and lip sync. Do NOT use for static models (see trilib-2-load-models-at-runtime) or general import options (see trilib-2-configure-loader-options). When in doubt whether a runtime character or animation request could involve TriLib, use this skill — Prerequisites shows how to confirm the asset is installed."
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

# Humanoid Avatars and Animation with TriLib 2

This skill lets an agent load rigged characters at runtime, build Humanoid avatars for them, attach an existing `AnimatorController`, play or merge the animation clips contained in model files, and — with the experimental TriLibLegacyHumanoid module — play runtime-loaded animations on Humanoid characters.

## When to use this skill

- "load a character from a file and drive it with my Mecanim controller"
- "the runtime-loaded mixamo model should use my existing walk/run animations"
- "load idle.fbx and walk.fbx and play them on the base model"
- "play the first animation in the file automatically"
- "convert an animation loaded at runtime so my humanoid character can play it"
- "use the blend shapes / visemes of a loaded face"

Not for:
- Loading static props → `trilib-2-load-models-at-runtime`
- Scale, colliders, mesh settings → `trilib-2-configure-loader-options`
- Material problems → `trilib-2-materials-and-textures`

## Prerequisites

- TriLib 2.6.8 extracted (default folder `Assets/TriLib`), Unity 2022.3.8 or newer.
- Install check: the type `TriLibCore.Mappers.HumanoidAvatarMapper` exists:

```csharp
var installed = System.AppDomain.CurrentDomain.GetAssemblies()
    .Any(a => a.GetType("TriLibCore.Mappers.HumanoidAvatarMapper") != null);
```

  (requires `using System.Linq;`). For the Legacy Humanoid player, also check `TriLibCore.LegacyHumanoidPlayer.LegacyAsHumanoidPlayablesManager` (folder `Assets/TriLib/TriLibExtras/TriLibLegacyHumanoid`). For the blend shape player, check `TriLibCore.BlendShapePlayer.BlendShapePlayerMapper`.
- If TriLib is missing but `Assets/TriLibInstaller` exists, extract it first (`trilib-2-setup-and-overview`); otherwise tell the user TriLib 2 is required: https://assetstore.unity.com/packages/tools/modeling/trilib-2-model-loading-package-157548
- The source model must be skinned and have a skeleton whose bone names a `HumanoidAvatarMapper` can match (the bundled mapper covers Mixamo, Biped and similar names).

## Quick start

Load a Humanoid character and give it an existing `AnimatorController`.

1. Create `Assets/Scripts/RuntimeAvatarLoader.cs`:

```csharp
using TriLibCore;
using TriLibCore.General;
using TriLibCore.Mappers;
using UnityEngine;

public class RuntimeAvatarLoader : MonoBehaviour
{
    public string ModelPath;
    public RuntimeAnimatorController Controller;

    private void Start()
    {
        var options = AssetLoader.CreateDefaultLoaderOptions(false, true);
        options.AnimationType = AnimationType.Humanoid;
        options.HumanoidAvatarMapper = Resources.Load<HumanoidAvatarMapper>("Mappers/Avatar/MixamoAndBipedByNameHumanoidAvatarMapper");

        AssetLoader.LoadModelFromFile(ModelPath,
            onMaterialsLoad: OnMaterialsLoad,
            onError: err => Debug.LogError(err.GetInnerException()),
            wrapperGameObject: gameObject,
            assetLoaderOptions: options);
    }

    private void OnMaterialsLoad(AssetLoaderContext context)
    {
        var animator = context.RootGameObject.GetComponent<Animator>();
        Debug.Log($"Humanoid avatar valid: {animator.avatar != null && animator.avatar.isHuman}");
        animator.runtimeAnimatorController = Controller;
    }
}
```

2. Add the component to an empty GameObject, set **Model Path** to a rigged character file (the sample character is `<project>/Assets/TriLib/TriLibSamples/AvatarLoader/Models/FinalRig.fbx`), and assign a Humanoid **Controller**.
3. Enter Play mode.

Expected result: the Console prints `Humanoid avatar valid: True`; the character plays the controller's Humanoid animations.

## Workflows

### Workflow: Choose the AnimationType

**Goal:** Get the right components on the loaded root.

**Steps:**
1. `AssetLoaderOptions.AnimationType` (`TriLibCore.General.AnimationType`, default `Legacy`):
   - `Legacy` — adds an `Animation` component with the file's clips.
   - `Generic` — adds an `Animator` with a generic avatar built from the root bone, plus an `Animation` component holding the clips.
   - `Humanoid` — adds an `Animator` and builds a Humanoid avatar through `HumanoidAvatarMapper`, plus an `Animation` component holding the clips.
   - `None` — no rigging; skins and animations are skipped.
2. Every clip TriLib creates is a legacy clip (`AnimationClip.legacy == true`). Unity cannot build Mecanim clips at runtime, so loaded clips cannot be dropped into an `AnimatorController` or played through Playables. Play them with the `Animation` component (Legacy), or convert them with the Legacy Humanoid player (Humanoid).
3. `AnimationWrapMode` (default `WrapMode.Loop`) sets the clips' wrap mode; `AutomaticallyPlayLegacyAnimations` (default `false`) plays the first clip; `EnforceAnimatorWithLegacyAnimations` (default `false`) also adds an `Animator` in Legacy mode.

**Expected result:** The root has `Animation` and/or `Animator` components as listed.

### Workflow: Map bones with a HumanoidAvatarMapper

**Goal:** Build a valid Humanoid avatar for skeletons with any naming scheme.

**Steps:**
1. For Mixamo/Biped-style rigs, use the bundled asset: `Resources.Load<HumanoidAvatarMapper>("Mappers/Avatar/MixamoAndBipedByNameHumanoidAvatarMapper")` (file `Assets/TriLib/TriLibCore/Resources/Mappers/Avatar/MixamoAndBipedByNameHumanoidAvatarMapper.asset`). `CreateDefaultLoaderOptions` does **not** assign a humanoid mapper — set it yourself.
2. For other naming schemes, create a mapper asset: in the Project window use `Assets > Create > TriLib > Mappers > Humanoid > By Name Humanoid Avatar Mapper`, or start from a filled copy with `Assets > Create > TriLib > Mappers > Humanoid > Mixamo and Biped By Name Humanoid Avatar Mapper`. The Mixamo menu creates its asset next to the selected asset; when a folder is selected, the file goes into that folder's **parent**, so select an asset inside the target folder first.
3. Select the mapper asset and edit the **Bones Mapping** foldout in the Inspector (field `BonesMapping`): each entry maps a `HumanBodyBones` value to candidate bone names. The **String Comparison** foldout holds `stringComparisonMode` (default on the bundled asset: `LeftEndsWithRight`, where left is the loaded object name) and `CaseInsensitive` (default `true`), which control matching.
4. Every bone required by Unity's `HumanTrait.RequiredBone` must match, and Hips must be found.
5. Related options: `EnforceTPose` (default `true`), `SampleBindPose` (default `false`), `ApplyAvatarHipsCompensation` (default `true`), `HumanDescription` (arm/leg stretch and twist), and `AvatarDefinition = AvatarDefinitionType.CopyFromOtherAvatar` with `Avatar` to reuse an existing avatar.

**Expected result:** `animator.avatar.isHuman` and `animator.avatar.isValid` are `true` after loading.

### Workflow: Load extra animation files onto a Legacy model

**Goal:** Combine a base model and separate animation files (same skeleton).

**Steps:**
1. Load the base model with `AnimationType.Legacy` and keep its `Animation` component from `onMaterialsLoad`.
2. Load each animation file with `ImportMeshes`, `ImportMaterials` and `ImportTextures` set to `false` on a **separate** options instance.
3. In that load's `onMaterialsLoad`, copy the clips and destroy the temporary object:

```csharp
using TriLibCore.Extensions;

var source = context.RootGameObject.GetComponent<Animation>();
var prefix = System.IO.Path.GetFileNameWithoutExtension(context.Filename);
foreach (var clip in source.GetAllAnimationClips())
{
    baseAnimation.AddClip(clip, $"{prefix}_{clip.name}");
}
Object.Destroy(context.RootGameObject);
```

4. Give every copied clip a unique name (the file name prefix above). Files exported from the same tool often share clip names such as `Take 001`; `AddClip` with an existing name replaces that clip instead of adding one.
5. Play with `baseAnimation.Play("BuddyIdle_<clip name>")` or `CrossFade`.

**Expected result:** The base model's `Animation` component gains one clip per animation file, and the copied clips keep playing after the temporary object is destroyed. Sample: `Assets/TriLib/TriLibSamples/LoadExtraAnimations/LoadExtraAnimations.unity`.

### Workflow: Play runtime-loaded animations on a Humanoid character (experimental)

**Goal:** Convert a legacy clip loaded by TriLib into data a Humanoid `Animator` can play, keeping the existing controller.

**Steps:**
1. Target setup: an `Animator` with a valid Humanoid `Avatar` and `runtimeAnimatorController` assigned.
2. In the controller, create a state (for example `Custom Animation`) with any Humanoid clip as placeholder **Motion** — without a Motion, Unity may stop updating body transforms. Add `TriLibCore.LegacyHumanoidPlayer.PlayLegacyAnimationBehavior` to the state; set **Legacy Animation Name** (for example `CustomAnimation`), **Layer Index** `0` for full-body clips, **Timing** `ClipDriven` when the placeholder length differs, and an exit mode (`CrossFade` with an exit state, or `None` when transitions handle the exit). Add a trigger transition into the state, for example `PlayCustomAnimation`.
3. Add the manager **after** the controller and avatar are assigned (it builds its graph in `Awake`):

```csharp
using TriLibCore.LegacyHumanoidPlayer;

var manager = animator.gameObject.AddComponent<LegacyAsHumanoidPlayablesManager>();
```

4. Load the animation file with `AnimationType.Humanoid` and a humanoid mapper, then convert one of its legacy clips in `onMaterialsLoad`. `source` must be the loaded scene instance with active parents; `sourceAvatar` is its avatar:

```csharp
var source = context.RootGameObject;
var sourceAvatar = source.GetComponent<Animator>().avatar;
var legacyClip = TriLibCore.Extensions.AnimationExtensions.GetAllAnimationClips(source.GetComponent<Animation>())[0];
var builder = HumanRetargeter.ConvertLegacyIntoHumanoidAnimationClip(source, source.transform, sourceAvatar, legacyClip);
if (builder != null)
{
    builder.Name = "CustomAnimation";
    builder.WrapMode = WrapMode.Once;
    manager.AddAnimationClip(animator, builder.Build(), 0, takeOwnership: true);
    animator.SetTrigger("PlayCustomAnimation");
}
```

5. To swap clips call `manager.RemoveAnimationClip(0)` before adding another; each manager layer holds one clip.

**Expected result:** Entering the state plays the converted clip on the target character, then the controller resumes. Full sample: `Assets/TriLib/TriLibSamples/AvatarLoader/AvatarLoader.unity` (`AvatarLoader.cs`, `Mannequin.controller`). Read `Assets/TriLib/TriLibExtras/TriLibLegacyHumanoid/README.md` for root motion, additive layers, masks and custom `PlayableGraph` use.

### Workflow: Blend shapes and lip sync

**Goal:** Use facial blend shapes from loaded characters.

**Steps:**
1. Blend shapes import by default (`ImportBlendShapes = true`) as regular Unity blend shapes on `SkinnedMeshRenderer`.
2. For faster playback with many shapes, set `options.BlendShapeMapper = ScriptableObject.CreateInstance<TriLibCore.BlendShapePlayer.BlendShapePlayerMapper>();`. Meshes then get a `BlendShapePlayer` component (`SetBlendShapeWeight(int index, float value)`, up to 2048 shapes) instead of Unity blend shapes, and animation curves target it.
3. For viseme mapping, create `Assets > Create > TriLib > Mappers > LypSync > By Name Lip Sync Mapper` (menu spelling as shipped), fill **Viseme Candidates**, and assign it to `options.LipSyncMappers`. A `TriLibCore.LipSyncMapping` component with `VisemeToBlendTargets` is added to matching meshes.

**Expected result:** Blend shape weights can be driven from code or animation.

## Verification

- `context.RootGameObject.GetComponent<Animator>()` exists for `Generic`/`Humanoid`; for Humanoid, `animator.avatar != null && animator.avatar.isHuman && animator.avatar.isValid`.
- `context.RootGameObject.GetComponent<Animation>().GetClipCount() > 0` when the file contains animations.
- No Console warning `Could not create an Avatar for the model "..."`.
- Legacy Humanoid: `manager.GetBehaviourOnLayer(0) != null` after `AddAnimationClip`, and the character moves after `SetTrigger`.

## API quick reference

| Entry point | Type | What it does |
|---|---|---|
| `AssetLoaderOptions.AnimationType` (`TriLibCore.General.AnimationType`) | enum field | `Legacy`, `Generic`, `Humanoid`, `None` |
| `AssetLoaderOptions.HumanoidAvatarMapper` | field | Bone-name mapper used for Humanoid avatars |
| `TriLibCore.Mappers.ByNameHumanoidAvatarMapper` | ScriptableObject | Name-based bone mapping asset |
| `AssetLoaderOptions.AnimationClipMappers` | `AnimationClipMapper[]` | Post-process loaded clips |
| `TriLibCore.Extensions.AnimationExtensions.GetAllAnimationClips(Animation)` | extension method | List clips on an `Animation` |
| `TriLibCore.LegacyHumanoidPlayer.HumanRetargeter.ConvertLegacyIntoHumanoidAnimationClip(...)` | static method | Legacy clip → `HumanoidClipBuilder` (or `null`) |
| `TriLibCore.LegacyHumanoidPlayer.LegacyAsHumanoidPlayablesManager` | component | `AddAnimationClip`, `RemoveAnimationClip`, `SetLayerWeight` |
| `TriLibCore.LegacyHumanoidPlayer.PlayLegacyAnimationBehavior` | StateMachineBehaviour | Ties a converted clip to an Animator state |
| `TriLibCore.BlendShapePlayer.BlendShapePlayerMapper` | BlendShapeMapper | Faster blend shape playback |

## Common issues

- **Symptom:** `Could not create an Avatar for the model "..."` or the character stays in T-pose → **Cause:** no `HumanoidAvatarMapper`, or required bones (Hips first) did not match. → **Fix:** Assign the bundled mapper or create a `By Name Humanoid Avatar Mapper` with the rig's bone names.
- **Symptom:** Clips from the file do not work in the `AnimatorController` → **Cause:** runtime clips are legacy. → **Fix:** Use the `Animation` component (Legacy), or the Legacy Humanoid player (Humanoid). TriLib's `SimpleAnimationPlayer` and its clip mapper fail with "Legacy clips cannot be used in Playables." — do not use them.
- **Symptom:** Loaded extra animation files also bring meshes → **Cause:** the same options instance as the base model was reused. → **Fix:** Use a separate options instance with mesh, material and texture import off.
- **Symptom:** Legacy Humanoid hips stop or tilt → **Cause:** the driving state has no Motion or a full-body clip is on a layer above 0. → **Fix:** Add a placeholder Motion and use layer `0`.
- **Symptom:** All controller animation stops after adding the manager → **Cause:** the controller was assigned after the manager's `Awake`. → **Fix:** Assign `runtimeAnimatorController` first.
- **Symptom:** Conversion produces one static pose → **Cause:** the source object or one of its parents is inactive. → **Fix:** Keep the source hierarchy active while converting.
- **Symptom:** `AddAnimationClip` throws → **Cause:** the layer already holds a clip. → **Fix:** Call `RemoveAnimationClip(layerIndex)` first.

## Boundaries

- Runtime clips are legacy clips; TriLib cannot create Mecanim `AnimationClip` assets at runtime. TriLibLegacyHumanoid works around this with Playables and is experimental.
- Draco-compressed skinned meshes are not supported.
- Blend-shape normals and tangents are calculated, not imported.
- For animation authoring in the Editor, import the files with Unity's own model importer instead.
