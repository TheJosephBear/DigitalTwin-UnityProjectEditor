using System.Collections.Generic;
using System.IO;

namespace TriLibCore.ThreeMf
{
    /// <summary>
    /// Reads the model parts of a 3MF file.
    /// </summary>
    public class ThreeMfFile
    {
        private const string ModelRelationshipType = "http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel";

        /// <summary>
        /// The models found in the file.
        /// </summary>
        public IList<ThreeMfDocument> Models { get; } = new List<ThreeMfDocument>();

        /// <summary>
        /// Reads the models of the 3MF file in the given stream.
        /// </summary>
        /// <param name="stream">The stream holding the 3MF file.</param>
        /// <param name="vertexScale">The value every vertex position is multiplied by while the models are read.</param>
        /// <returns>The models found in the file.</returns>
        public static ThreeMfFile Load(Stream stream, double vertexScale = 1.0)
        {
            using (var package = ThreeMfPackage.Open(stream))
            {
                return Load(package, vertexScale);
            }
        }

        /// <summary>
        /// Reads the models of the given 3MF package.
        /// </summary>
        /// <param name="package">The package to read the models from.</param>
        /// <param name="vertexScale">The value every vertex position is multiplied by while the models are read.</param>
        /// <returns>The models found in the package.</returns>
        public static ThreeMfFile Load(ThreeMfPackage package, double vertexScale = 1.0)
        {
            var file = new ThreeMfFile();
            var context = new ThreeMfDocument.LoadContext(package, vertexScale);
            foreach (var modelRelationship in package.GetRelationshipsByType(ModelRelationshipType))
            {
                var modelPart = package.GetPart(modelRelationship.TargetUri);
                using (var modelStream = modelPart.GetStream())
                {
                    if (modelStream == null)
                    {
                        throw new ThreeMfParseException($"Unable to find the model part '{modelRelationship.TargetUri}'.");
                    }

                    var model = ThreeMfDocument.Load(modelStream, context);
                    context.MergeExternalResources(model);
                    file.Models.Add(model);
                }
            }

            return file;
        }
    }
}
