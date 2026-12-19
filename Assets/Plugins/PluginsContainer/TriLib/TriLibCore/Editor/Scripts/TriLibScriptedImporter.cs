#pragma warning disable CS0105
#pragma warning disable CS0618
using UnityEngine;
using TriLibCore.Interfaces;
using UnityEditor;
using TriLibCore.Utils;
using UnityEditor.AssetImporters;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor.Experimental;
using Object = UnityEngine.Object;
namespace TriLibCore.Editor
{
    public class TriLibScriptedImporter : ScriptedImporter
    {
        private static readonly HashSet<string> ScheduledExtractions = new HashSet<string>();

        public AssetLoaderOptions AssetLoaderOptions
        {
            get
            {
                var assetLoaderOptions = AssetLoader.CreateDefaultLoaderOptions(true, true);
                if (userData != null && userData != "null")
                {
                    EditorJsonUtility.FromJsonOverwrite(userData, assetLoaderOptions);
                }
                assetLoaderOptions.UseCoroutines = false;
                assetLoaderOptions.AddAssetUnloader = false;
                return assetLoaderOptions;
            }
            set => userData = EditorJsonUtility.ToJson(value);
        }

        public override bool SupportsRemappedAssetType(System.Type type)
        {
            return type == typeof(Material) || typeof(Texture).IsAssignableFrom(type);
        }

        public override void OnImportAsset(AssetImportContext assetImportContext)
        {
            var usedIdentifiers = new HashSet<string>();
#if UNITY_6000_2_OR_NEWER
            var addedObjects = new HashSet<EntityId>();
#else
            var addedObjects = new HashSet<int>();
#endif
            var assetLoaderOptions = AssetLoaderOptions;
            assetLoaderOptions.Timeout = EditorPrefs.GetInt("TriLibTimeout", 180);
            assetLoaderOptions.ConvertTexturesAs2D = true;
            if (assetLoaderOptions.ExtractTextures)
            {
                assetLoaderOptions.MarkTexturesNoLongerReadable = false;
            }
            var assetLoaderContext = AssetLoader.LoadModelFromFileNoThread(assetImportContext.assetPath, OnError, null, assetLoaderOptions, CustomDataHelper.CreateCustomDataDictionaryWithData(assetImportContext));
            if (assetLoaderContext.RootGameObject == null)
            {
                return;
            }
#if UNITY_6000_2_OR_NEWER
            addedObjects.Add(assetLoaderContext.RootGameObject.GetEntityId());
#else
            addedObjects.Add(assetLoaderContext.RootGameObject.GetInstanceID());
#endif
            assetImportContext.AddObjectToAsset(GetUniqueIdentifier(usedIdentifiers, "Main"), assetLoaderContext.RootGameObject);
            assetImportContext.SetMainObject(assetLoaderContext.RootGameObject);
            var externalObjects = GetExternalObjectMap();
            var replacements = new Dictionary<Object, Object>();
            var importedMaterials = new List<Material>();
            var importedObjects = new List<Object>();
            for (var i = 0; i < assetLoaderContext.AllocatedObjects.Count; i++)
            {
                var allocatedObject = assetLoaderContext.AllocatedObjects[i];
                var allocation = allocatedObject.Source;
#if UNITY_6000_2_OR_NEWER
                if (allocation == null || !addedObjects.Add(allocation.GetEntityId()))
#else
                if (allocation == null || !addedObjects.Add(allocation.GetInstanceID()))
#endif
                {
                    continue;
                }
                if (string.IsNullOrWhiteSpace(allocation.name))
                {
                    allocation.name = allocation.GetType().Name;
                }
                if (IsExternalObjectEnabled(allocation, assetLoaderOptions) && externalObjects.TryGetValue(new SourceAssetIdentifier(allocation), out var externalObject) && externalObject != null)
                {
                    replacements[allocation] = externalObject;
                    continue;
                }
                if (allocation is Material material)
                {
                    importedMaterials.Add(material);
                }
                importedObjects.Add(allocation);
            }
            ApplyReplacements(assetLoaderContext.RootGameObject, importedMaterials, replacements);
            for (var i = 0; i < importedObjects.Count; i++)
            {
                var importedObject = importedObjects[i];
                assetImportContext.AddObjectToAsset(GetUniqueIdentifier(usedIdentifiers, $"{importedObject.GetType().Name}_{importedObject.name}"), importedObject);
            }
        }

        private static bool IsExternalObjectEnabled(Object allocation, AssetLoaderOptions assetLoaderOptions)
        {
            if (allocation is Material)
            {
                return assetLoaderOptions.ExtractMaterials;
            }
            if (allocation is Texture)
            {
                return assetLoaderOptions.ExtractTextures;
            }
            return true;
        }

        private static void ApplyReplacements(GameObject rootGameObject, List<Material> importedMaterials, Dictionary<Object, Object> replacements)
        {
            if (replacements.Count == 0)
            {
                return;
            }
            for (var i = 0; i < importedMaterials.Count; i++)
            {
                var material = importedMaterials[i];
                var texturePropertyNames = material.GetTexturePropertyNames();
                for (var j = 0; j < texturePropertyNames.Length; j++)
                {
                    var texturePropertyName = texturePropertyNames[j];
                    var texture = material.GetTexture(texturePropertyName);
                    if (texture != null && replacements.TryGetValue(texture, out var replacement))
                    {
                        material.SetTexture(texturePropertyName, (Texture)replacement);
                    }
                }
            }
            var renderers = rootGameObject.GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                var renderer = renderers[i];
                var sharedMaterials = renderer.sharedMaterials;
                var replaced = false;
                for (var j = 0; j < sharedMaterials.Length; j++)
                {
                    var sharedMaterial = sharedMaterials[j];
                    if (sharedMaterial != null && replacements.TryGetValue(sharedMaterial, out var replacement))
                    {
                        sharedMaterials[j] = (Material)replacement;
                        replaced = true;
                    }
                }
                if (replaced)
                {
                    renderer.sharedMaterials = sharedMaterials;
                }
            }
            foreach (var replacement in replacements)
            {
                if (replacement.Key != null)
                {
                    DestroyImmediate(replacement.Key);
                }
            }
        }

        internal static void ScheduleExtractions(string[] importedAssetPaths)
        {
            for (var i = 0; i < importedAssetPaths.Length; i++)
            {
                var assetPath = importedAssetPaths[i];
                if (!(AssetImporter.GetAtPath(assetPath) is TriLibScriptedImporter assetImporter))
                {
                    continue;
                }
                var assetLoaderOptions = assetImporter.AssetLoaderOptions;
                if (!assetLoaderOptions.ExtractTextures && !assetLoaderOptions.ExtractMaterials)
                {
                    continue;
                }
                if (!ScheduledExtractions.Add(assetPath))
                {
                    continue;
                }
                EditorApplication.delayCall += () =>
                {
                    ScheduledExtractions.Remove(assetPath);
                    ExtractAssets(assetPath);
                };
            }
        }

        private static void ExtractAssets(string assetPath)
        {
            if (!(AssetImporter.GetAtPath(assetPath) is TriLibScriptedImporter assetImporter))
            {
                return;
            }
            var assetLoaderOptions = assetImporter.AssetLoaderOptions;
            var subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            var extracted = false;
            if (assetLoaderOptions.ExtractTextures && IsValidExtractionPath(assetPath, assetLoaderOptions.TexturesExtractionPath, "textures"))
            {
                var linkedMaterialTextures = GetLinkedMaterialTextures(assetImporter, assetPath);
                extracted = ExtractObjects<Texture>(assetImporter, subAssets, assetLoaderOptions.TexturesExtractionPath);
                if (extracted)
                {
                    RelinkMaterialTextures(assetImporter, linkedMaterialTextures);
                }
            }
            if (!extracted && assetLoaderOptions.ExtractMaterials && IsValidExtractionPath(assetPath, assetLoaderOptions.MaterialsExtractionPath, "materials"))
            {
                extracted = ExtractObjects<Material>(assetImporter, subAssets, assetLoaderOptions.MaterialsExtractionPath);
            }
            if (extracted)
            {
                AssetDatabase.WriteImportSettingsIfDirty(assetPath);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            }
        }

        private static List<(Material material, string propertyName, SourceAssetIdentifier textureIdentifier)> GetLinkedMaterialTextures(AssetImporter assetImporter, string assetPath)
        {
            var linkedMaterialTextures = new List<(Material material, string propertyName, SourceAssetIdentifier textureIdentifier)>();
            foreach (var externalObject in assetImporter.GetExternalObjectMap())
            {
                if (!(externalObject.Value is Material material))
                {
                    continue;
                }
                var texturePropertyNames = material.GetTexturePropertyNames();
                for (var i = 0; i < texturePropertyNames.Length; i++)
                {
                    var texturePropertyName = texturePropertyNames[i];
                    var texture = material.GetTexture(texturePropertyName);
                    if (texture != null && AssetDatabase.GetAssetPath(texture) == assetPath)
                    {
                        linkedMaterialTextures.Add((material, texturePropertyName, new SourceAssetIdentifier(texture)));
                    }
                }
            }
            return linkedMaterialTextures;
        }

        private static void RelinkMaterialTextures(AssetImporter assetImporter, List<(Material material, string propertyName, SourceAssetIdentifier textureIdentifier)> linkedMaterialTextures)
        {
            var externalObjects = assetImporter.GetExternalObjectMap();
            for (var i = 0; i < linkedMaterialTextures.Count; i++)
            {
                var linkedMaterialTexture = linkedMaterialTextures[i];
                if (externalObjects.TryGetValue(linkedMaterialTexture.textureIdentifier, out var externalObject) && externalObject is Texture texture)
                {
                    linkedMaterialTexture.material.SetTexture(linkedMaterialTexture.propertyName, texture);
                    EditorUtility.SetDirty(linkedMaterialTexture.material);
                    AssetDatabase.SaveAssetIfDirty(linkedMaterialTexture.material);
                }
            }
        }

        private static bool ExtractObjects<T>(AssetImporter assetImporter, Object[] subAssets, string extractionPath) where T : Object
        {
            var extracted = false;
            var externalObjects = assetImporter.GetExternalObjectMap();
            var processedIdentifiers = new HashSet<string>();
            for (var i = 0; i < subAssets.Length; i++)
            {
                if (!(subAssets[i] is T subAsset) || AssetDatabase.IsMainAsset(subAsset))
                {
                    continue;
                }
                var sourceAssetIdentifier = new SourceAssetIdentifier(subAsset);
                if ((externalObjects.TryGetValue(sourceAssetIdentifier, out var linkedObject) && linkedObject != null) || !processedIdentifiers.Add($"{sourceAssetIdentifier.type}:{sourceAssetIdentifier.name}"))
                {
                    continue;
                }
                var extractedAssetPath = $"{extractionPath}/{GetValidFileName(subAsset.name)}{(subAsset is Material ? ".mat" : ".asset")}";
                var existingAsset = AssetDatabase.LoadAssetAtPath<T>(extractedAssetPath);
                if (existingAsset != null)
                {
                    assetImporter.AddRemap(sourceAssetIdentifier, existingAsset);
                    extracted = true;
                    continue;
                }
                var error = AssetDatabase.ExtractAsset(subAsset, extractedAssetPath);
                if (string.IsNullOrEmpty(error))
                {
                    extracted = true;
                }
                else
                {
                    Debug.LogWarning($"TriLib could not extract \"{subAsset.name}\" to \"{extractedAssetPath}\". {error}");
                }
            }
            return extracted;
        }

        private static bool IsValidExtractionPath(string assetPath, string extractionPath, string extractionType)
        {
            if (!string.IsNullOrWhiteSpace(extractionPath) && AssetDatabase.IsValidFolder(extractionPath))
            {
                return true;
            }
            Debug.LogWarning($"TriLib could not extract the {extractionType} from \"{assetPath}\", as \"{extractionPath}\" is not a valid project folder. Please select an extraction path on the model import settings.");
            return false;
        }

        private static string GetValidFileName(string name)
        {
            var invalidCharacters = Path.GetInvalidFileNameChars();
            var stringBuilder = new StringBuilder(name.Length);
            for (var i = 0; i < name.Length; i++)
            {
                var character = name[i];
                stringBuilder.Append(System.Array.IndexOf(invalidCharacters, character) >= 0 ? '_' : character);
            }
            var validFileName = stringBuilder.ToString().Trim();
            return string.IsNullOrEmpty(validFileName) ? "Asset" : validFileName;
        }

        private static string GetUniqueIdentifier(HashSet<string> usedIdentifiers, string identifier)
        {
            var uniqueIdentifier = identifier;
            var index = 1;
            while (!usedIdentifiers.Add(uniqueIdentifier))
            {
                uniqueIdentifier = $"{identifier}_{index++}";
            }
            return uniqueIdentifier;
        }

        private static void OnError(IContextualizedError contextualizedError)
        {
            var exception = contextualizedError.GetInnerException();
            if (contextualizedError.GetContext() is IAssetLoaderContext assetLoaderContext)
            {
                var assetImportContext = CustomDataHelper.GetCustomData<AssetImportContext>(assetLoaderContext.Context.CustomData);
                if (assetImportContext != null)
                {
                    assetImportContext.LogImportError(exception.ToString());
                    return;
                }
            }
            Debug.LogError(exception.ToString());
        }
    }

    public class TriLibScriptedImporterPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            TriLibScriptedImporter.ScheduleExtractions(importedAssets);
        }
    }
}
