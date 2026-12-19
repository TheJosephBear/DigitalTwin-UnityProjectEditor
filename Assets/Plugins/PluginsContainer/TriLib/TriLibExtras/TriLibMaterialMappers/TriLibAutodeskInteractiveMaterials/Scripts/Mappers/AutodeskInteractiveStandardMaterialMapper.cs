using System;
using System.Collections;
using TriLibCore.General;
using TriLibCore.Interfaces;
using TriLibCore.Textures;
using TriLibCore.Utils;
using UnityEngine;

namespace TriLibCore.Mappers
{
    /// <summary>
    /// A specialized <see cref="StandardMaterialMapperBase"/> that converts TriLib virtual materials into 
    /// Autodesk Interactive materials. This mapper adjusts the material presets based on the currently 
    /// active render pipeline (HDRP, URP, or Standard), and it forces the use of a Shader Variant Collection.
    /// </summary>
    [Serializable]
    [CreateAssetMenu(menuName = "TriLib/Mappers/Material/Autodesk Interactive Standard Material Mapper", fileName = "AutodeskInteractiveStandardMaterialMapper")]
    public class AutodeskInteractiveStandardMaterialMapper : StandardMaterialMapperBase
    {
        public override Material CutoutMaterialPreset => MaterialPreset;
        public override Material CutoutMaterialPresetNoMetallicTexture => MaterialPreset;
        public override bool ExtractMetallicAndSmoothness => true;
        public override Material LoadingMaterial => MaterialPreset;
        public override Material MaterialPreset
        {
            get
            {
                if (GraphicsSettingsUtils.IsUsingHDRPPipeline)
                {
                    return Resources.Load<Material>("Materials/AutodeskInteractive/HDRP/AutodeskInteractive");
                }
                if (GraphicsSettingsUtils.IsUsingUniversalPipeline)
                {
                    return Resources.Load<Material>("Materials/AutodeskInteractive/UniversalRP/AutodeskInteractive");
                }
                return Resources.Load<Material>("Materials/AutodeskInteractive/Standard/AutodeskInteractive");
            }
        }

        public override Material MaterialPresetNoMetallicTexture => MaterialPreset;
        public override Material TransparentComposeMaterialPreset => MaterialPreset;
        public override Material TransparentComposeMaterialPresetNoMetallicTexture => MaterialPreset;
        public override Material TransparentMaterialPreset => MaterialPreset;
        public override Material TransparentMaterialPresetNoMetallicTexture => MaterialPreset;
        public override bool UseShaderVariantCollection => true;
        public override string GetGlossinessOrRoughnessName(MaterialMapperContext materialMapperContext, bool hasTexture)
        {
            return "_Glossiness";
        }

        public override bool IsCompatible(MaterialMapperContext materialMapperContext)
        {
            if (!HasUsableMaterialPreset)
            {
                Debug.LogWarning("The AutodeskInteractiveStandardMaterialMapper could not find a usable material preset for the active render pipeline");
                return false;
            }
            return (materialMapperContext == null || materialMapperContext.Material?.UsesRoughnessSetup == true);
        }

        public override IEnumerable MapCoroutine(MaterialMapperContext materialMapperContext)
        {
            foreach (var item in base.MapCoroutine(materialMapperContext))
            {
                yield return item;
            }
            if (materialMapperContext.UnityMaterial == null)
            {
                yield break;
            }
            if (GraphicsSettingsUtils.IsUsingHDRPPipeline || GraphicsSettingsUtils.IsUsingUniversalPipeline)
            {
                SetupShaderGraphMapToggles(materialMapperContext);
                materialMapperContext.UnityMaterial.SetVector("_UvTiling", materialMapperContext.VirtualMaterial.Tiling);
                materialMapperContext.UnityMaterial.SetVector("_UvOffset", materialMapperContext.VirtualMaterial.Offset);
            }
            if (GraphicsSettingsUtils.IsUsingHDRPPipeline)
            {
                var emissionColor = materialMapperContext.VirtualMaterial.ColorProperties.TryGetValue("_EmissionColor", out var color) ? color : Color.black;
                materialMapperContext.UnityMaterial.SetColor("_Emissive", emissionColor);
            }
            var options = materialMapperContext.Context.Options;
            if (options.AlphaMaterialMode == AlphaMaterialMode.None || !materialMapperContext.VirtualMaterial.HasAlpha || DisableAlpha)
            {
                yield break;
            }
            var transparent = options.AlphaMaterialMode == AlphaMaterialMode.Transparent;
            if (GraphicsSettingsUtils.IsUsingHDRPPipeline)
            {
                SetupShaderGraphBlendMode(materialMapperContext.UnityMaterial, "HDRP/Autodesk Interactive/", transparent);
            }
            else if (GraphicsSettingsUtils.IsUsingUniversalPipeline)
            {
                SetupShaderGraphBlendMode(materialMapperContext.UnityMaterial, "Universal Render Pipeline/Autodesk Interactive/", transparent);
            }
            else
            {
                SetupStandardBlendMode(materialMapperContext.UnityMaterial, transparent);
            }
        }

        private static void SetupShaderGraphMapToggles(MaterialMapperContext materialMapperContext)
        {
            SetupShaderGraphMapToggle(materialMapperContext, "_UseColorMap", "_MainTex");
            SetupShaderGraphMapToggle(materialMapperContext, "_UseNormalMap", "_BumpMap");
            SetupShaderGraphMapToggle(materialMapperContext, "_UseMetallicMap", "_MetallicGlossMap");
            SetupShaderGraphMapToggle(materialMapperContext, "_UseRoughnessMap", "_SpecGlossMap");
            SetupShaderGraphMapToggle(materialMapperContext, "_UseEmissiveMap", "_EmissionMap");
            SetupShaderGraphMapToggle(materialMapperContext, "_UseAoMap", "_OcclusionMap");
        }

        private static void SetupShaderGraphMapToggle(MaterialMapperContext materialMapperContext, string toggleName, string textureName)
        {
            var hasTexture = materialMapperContext.VirtualMaterial.TextureProperties.TryGetValue(textureName, out var texture) &&
                             texture != null &&
                             texture != DefaultTextures.White;
            materialMapperContext.UnityMaterial.SetFloat(toggleName, hasTexture ? 1f : 0f);
        }

        private static void SetupShaderGraphBlendMode(Material material, string shaderPath, bool transparent)
        {
            var shader = Shader.Find(shaderPath + (transparent ? "AutodeskInteractiveTransparent" : "AutodeskInteractiveMasked"));
            if (shader == null)
            {
                return;
            }
            var color = material.GetColor("_Color");
            material.shader = shader;
            if (transparent)
            {
                material.SetFloat("_UseOpacityMap", color.a < 1f ? 0f : 1f);
                material.SetFloat("_Opacity", color.a);
            }
            else
            {
                material.SetFloat("_OpacityThreshold", 0.5f);
            }
#if TRILIB_HDRP
            if (GraphicsSettingsUtils.IsUsingHDRPPipeline)
            {
                UnityEngine.Rendering.HighDefinition.HDMaterial.SetSurfaceType(material, transparent);
                UnityEngine.Rendering.HighDefinition.HDMaterial.SetAlphaClipping(material, !transparent);
                UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(material);
            }
#endif
        }

        private static void SetupStandardBlendMode(Material material, bool transparent)
        {
            material.DisableKeyword("_ALPHABLEND_ON");
            if (transparent)
            {
                material.SetFloat("_Mode", 3f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                material.SetFloat("_Mode", 1f);
                material.SetOverrideTag("RenderType", "TransparentCutout");
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                material.SetFloat("_ZWrite", 1f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
        }

        protected override IEnumerable CheckGlossinessValue(MaterialMapperContext materialMapperContext)
        {
            var value = 1f - materialMapperContext.Material.GetGenericFloatValueMultiplied(GenericMaterialProperty.GlossinessOrRoughness, materialMapperContext);
            materialMapperContext.VirtualMaterial.SetProperty("_Glossiness", value);
            yield break;
        }

        protected override IEnumerable ApplyGlossinessMapTexture(TextureLoadingContext textureLoadingContext)
        {
            if (textureLoadingContext.UnityTexture != null &&
                textureLoadingContext.Context.Options.ConvertMaterialTextures &&
                !UsesRoughnessTexture(textureLoadingContext.MaterialMapperContext.Material))
            {
                TextureUtils.InvertChannelData(0, textureLoadingContext, "roughness");
            }
            if (textureLoadingContext.UnityTexture != null)
            {
                textureLoadingContext.Context.AddUsedTexture(textureLoadingContext.UnityTexture);
            }
            textureLoadingContext.MaterialMapperContext.VirtualMaterial.SetProperty("_SpecGlossMap", textureLoadingContext.UnityTexture, GenericMaterialProperty.MetallicMap);
            if (textureLoadingContext.UnityTexture != null)
            {
                textureLoadingContext.MaterialMapperContext.VirtualMaterial.EnableKeyword("_SPECGLOSSMAP");
            }
            else
            {
                textureLoadingContext.MaterialMapperContext.VirtualMaterial.DisableKeyword("_SPECGLOSSMAP");
            }
            yield break;
        }

        private static bool UsesRoughnessTexture(IMaterial material)
        {
            return material.UsesRoughnessSetup ||
                   material.MaterialShadingSetup == MaterialShadingSetup.MetallicRoughness ||
                   material.MaterialShadingSetup == MaterialShadingSetup.SpecRoughness;
        }
    }
}