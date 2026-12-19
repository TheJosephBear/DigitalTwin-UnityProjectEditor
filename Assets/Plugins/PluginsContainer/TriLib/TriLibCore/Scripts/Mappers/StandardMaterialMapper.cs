using System;
using System.Collections;
using TriLibCore.General;
using UnityEngine;

namespace TriLibCore.Mappers
{
    /// <summary>
    /// Converts TriLib virtual materials into Unity Standard materials. This mapper is designed 
    /// to work with the Unity Standard shader and processes texture maps and various material properties 
    /// (e.g., diffuse, glossiness, metallic, emission, normal, occlusion, and displacement) using an asynchronous 
    /// coroutine pipeline.
    /// </summary>
    [Serializable]
    [Obsolete("Please use the new CustomizableMaterialMapper as your base class.")]
    public class StandardMaterialMapper : StandardMaterialMapperBase
    {
        public bool ForceShaderVariantCollection;
        public override Material CutoutMaterialPreset => Resources.Load<Material>("Materials/Standard/Standard/TriLibStandardAlphaCutout");
        public override Material CutoutMaterialPresetNoMetallicTexture => Resources.Load<Material>("Materials/Standard/Standard/TriLibStandardAlphaCutoutNoMetallicTexture");
        public override bool ExtractMetallicAndSmoothness => false;
        public override Material LoadingMaterial => Resources.Load<Material>("Materials/Standard/TriLibStandardLoading");
        public override Material MaterialPreset => Resources.Load<Material>("Materials/Standard/Standard/TriLibStandard");
        public override Material MaterialPresetNoMetallicTexture => Resources.Load<Material>("Materials/Standard/Standard/TriLibStandardNoMetallicTexture");
        public override Material TransparentComposeMaterialPreset => Resources.Load<Material>("Materials/Standard/Standard/TriLibStandardAlphaCompose");
        public override Material TransparentComposeMaterialPresetNoMetallicTexture => TransparentComposeMaterialPreset;
        public override Material TransparentMaterialPreset => Resources.Load<Material>("Materials/Standard/Standard/TriLibStandardAlpha");
        public override Material TransparentMaterialPresetNoMetallicTexture => Resources.Load<Material>("Materials/Standard/Standard/TriLibStandardAlphaNoMetallicTexture");
        public override bool UseShaderVariantCollection => ForceShaderVariantCollection;

        public override bool IsCompatible(MaterialMapperContext materialMapperContext)
        {
            return AssetLoader.GetCompatibleMaterialMapperName() == "StandardMaterialMapper";
        }
    }
}
