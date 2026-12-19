using TriLibCore.Mappers;
using UnityEngine;

namespace TriLibCore.Samples
{
    /// <summary>
    /// Configures sample materials depending on the rendering pipeline.
    /// </summary>
    public class FixMaterials : MonoBehaviour
    {
        private void Start()
        {
            var materialMapper = AssetLoader.GetSelectedMaterialMapper(true);
            if (materialMapper == null)
            {
                return;
            }
            var meshRenderers = GetComponentsInChildren<MeshRenderer>();
            for (var j = 0; j < meshRenderers.Length; j++)
            {
                var meshRenderer = meshRenderers[j];
                var materials = meshRenderer.materials;
                for (var i = 0; i < materials.Length; i++)
                {
                    var existingMaterial = meshRenderer.sharedMaterials[i];
                    materials[i] = Instantiate(materialMapper.MaterialPreset);
                    materials[i].CopyPropertiesFromMaterial(existingMaterial);
                    materials[i].mainTexture = existingMaterial.mainTexture;
                    materials[i].color = existingMaterial.color;
                }

                meshRenderer.materials = materials;
            }

            var skinnedMeshRenderers = GetComponentsInChildren<SkinnedMeshRenderer>();
            for (var j = 0; j < skinnedMeshRenderers.Length; j++)
            {
                var skinnedMeshRenderer = skinnedMeshRenderers[j];
                var materials = skinnedMeshRenderer.materials;
                for (var i = 0; i < materials.Length; i++)
                {
                    var existingMaterial = skinnedMeshRenderer.sharedMaterials[i];
                    materials[i] = Instantiate(materialMapper.MaterialPreset);
                    materials[i].CopyPropertiesFromMaterial(existingMaterial);
                    materials[i].mainTexture = existingMaterial.mainTexture;
                    materials[i].color = existingMaterial.color;
                }

                skinnedMeshRenderer.materials = materials;
            }

            Destroy(materialMapper);
        }
    }
}
