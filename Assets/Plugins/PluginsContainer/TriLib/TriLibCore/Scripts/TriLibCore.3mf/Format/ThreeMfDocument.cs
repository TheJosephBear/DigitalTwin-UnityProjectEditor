using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using TriLibCore.ThreeMf.Extensions;

namespace TriLibCore.ThreeMf
{
    /// <summary>
    /// Represents the contents of a 3MF model part, holding its resources and its build items.
    /// </summary>
    /// <remarks>
    /// The model is read as the stream is consumed, and the meshes are read straight into the vertex and triangle
    /// lists of their objects, so neither the model XML nor a triangle list holding its vertices by value is ever
    /// held in memory.
    /// </remarks>
    public class ThreeMfDocument
    {
        internal const string ModelNamespace = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";
        internal const string MaterialNamespace = "http://schemas.microsoft.com/3dmanufacturing/material/2015/02";
        internal const string ProductionNamespace = "http://schemas.microsoft.com/3dmanufacturing/production/2015/06";

        private const string UnitAttributeName = "unit";
        private const string NameAttributeName = "name";
        private const string RequiredExtensionsAttributeName = "requiredextensions";

        private static XmlReaderSettings ReaderSettings = new XmlReaderSettings
        {
            IgnoreComments = true,
            IgnoreProcessingInstructions = true,
            IgnoreWhitespace = true,
            CloseInput = false
        };

        private static XName ModelName = XName.Get("model", ModelNamespace);
        private static XName BuildName = XName.Get("build", ModelNamespace);
        private static XName ResourcesName = XName.Get("resources", ModelNamespace);
        private static XName MetadataName = XName.Get("metadata", ModelNamespace);

        internal static XName PathAttributeName = XName.Get("path", ProductionNamespace);

        private static HashSet<string> KnownExtensionNamespaces = new HashSet<string>
        {
            ModelNamespace,
            MaterialNamespace,
            ProductionNamespace
        };

        public ThreeMfModelUnits ModelUnits { get; set; }

        public Dictionary<string, string> Metadata { get; } = new Dictionary<string, string>();

        public IList<ThreeMfResource> Resources { get; } = new List<ThreeMfResource>();

        public IList<ThreeMfModelItem> Items { get; } = new List<ThreeMfModelItem>();

        /// <summary>
        /// The resources of this model, indexed by their id, so other model parts can reference them.
        /// </summary>
        internal Dictionary<int, ThreeMfResource> ResourceMap { get; private set; } = new Dictionary<int, ThreeMfResource>();

        public ThreeMfDocument()
        {
            ModelUnits = ThreeMfModelUnits.Millimeter;
        }

        /// <summary>
        /// Reads a model from the given stream.
        /// </summary>
        /// <param name="stream">The stream holding the model part contents.</param>
        /// <param name="context">The context shared by every model part of the same package.</param>
        /// <returns>The model read from the stream.</returns>
        internal static ThreeMfDocument Load(Stream stream, LoadContext context)
        {
            using (var reader = XmlReader.Create(stream, ReaderSettings))
            {
                while (reader.Read())
                {
                    if (reader.NodeType == XmlNodeType.Element)
                    {
                        if (!reader.IsElement(ModelName.LocalName, ModelNamespace))
                        {
                            throw new ThreeMfParseException($"Expected element <{ModelName.LocalName}>.");
                        }

                        return ReadModel(reader, context);
                    }
                }
            }

            throw new ThreeMfParseException($"Expected element <{ModelName.LocalName}>.");
        }

        private static ThreeMfDocument ReadModel(XmlReader reader, LoadContext context)
        {
            var model = new ThreeMfDocument();
            model.ParseModelUnits(reader.GetAttribute(UnitAttributeName));
            ValidateRequiredExtensions(reader);

            var resourceMap = new Dictionary<int, ThreeMfResource>();
            model.ResourceMap = resourceMap;
            if (reader.IsEmptyElement)
            {
                return model;
            }

            var depth = reader.Depth;
            var advanced = false;
            while (reader.ReadToChildElement(depth, ref advanced))
            {
                if (reader.IsElement(MetadataName.LocalName, ModelNamespace))
                {
                    model.ReadMetadata(reader);
                }
                else if (reader.IsElement(ResourcesName.LocalName, ModelNamespace))
                {
                    model.ReadResources(reader, resourceMap, context, ref advanced);
                }
                else if (reader.IsElement(BuildName.LocalName, ModelNamespace))
                {
                    model.ReadBuild(reader, resourceMap, context);
                }
                else
                {
                    reader.SkipElementContents();
                }
            }

            return model;
        }

        private static void ValidateRequiredExtensions(XmlReader reader)
        {
            var requiredPrefixes = (reader.GetAttribute(RequiredExtensionsAttributeName) ?? string.Empty)
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (var prefix in requiredPrefixes)
            {
                var rns = reader.LookupNamespace(prefix);
                if (rns == null)
                {
                    throw new ThreeMfParseException($"The required namespace prefix '{prefix}' is not declared.");
                }
                if (!KnownExtensionNamespaces.Contains(rns))
                {
                    throw new ThreeMfParseException($"The required namespace '{rns}' is not supported.");
                }
            }
        }

        private static string ReadElementText(XmlReader reader)
        {
            if (reader.IsEmptyElement)
            {
                return string.Empty;
            }

            var depth = reader.Depth;
            var text = new StringBuilder();
            while (reader.Read())
            {
                if (reader.NodeType == XmlNodeType.EndElement && reader.Depth <= depth)
                {
                    break;
                }

                if (reader.NodeType == XmlNodeType.Text ||
                    reader.NodeType == XmlNodeType.CDATA ||
                    reader.NodeType == XmlNodeType.SignificantWhitespace)
                {
                    text.Append(reader.Value);
                }
            }

            return text.ToString();
        }

        private void ParseModelUnits(string value)
        {
            switch (value)
            {
                case "micron":
                    ModelUnits = ThreeMfModelUnits.Micron;
                    break;
                case "millimeter":
                case null:
                    ModelUnits = ThreeMfModelUnits.Millimeter;
                    break;
                case "centimeter":
                    ModelUnits = ThreeMfModelUnits.Centimeter;
                    break;
                case "inch":
                    ModelUnits = ThreeMfModelUnits.Inch;
                    break;
                case "foot":
                    ModelUnits = ThreeMfModelUnits.Foot;
                    break;
                case "meter":
                    ModelUnits = ThreeMfModelUnits.Meter;
                    break;
                default:
                    throw new ThreeMfParseException($"Unsupported model unit '{value}'");
            }
        }

        private void ReadMetadata(XmlReader reader)
        {
            var metadataName = reader.GetAttribute(NameAttributeName);
            var metadataValue = ReadElementText(reader);
            if (metadataName == null)
            {
                return;
            }

            Metadata[metadataName] = Metadata.TryGetValue(metadataName, out var existingValue)
                ? string.Concat(existingValue, "\r\n", metadataValue)
                : metadataValue;
        }

        private void ReadResources(XmlReader reader, Dictionary<int, ThreeMfResource> resourceMap, LoadContext context, ref bool advanced)
        {
            if (reader.IsEmptyElement)
            {
                return;
            }

            var depth = reader.Depth;
            while (reader.ReadToChildElement(depth, ref advanced))
            {
                ThreeMfResource resource;
                if (reader.IsElement(ThreeMfResource.ObjectName.LocalName, ModelNamespace))
                {
                    resource = ThreeMfObject.ReadObject(reader, resourceMap, context);
                }
                else
                {
                    // Read the remaining small material, color, and texture-coordinate resources at once.
                    var element = (XElement)XNode.ReadFrom(reader);
                    advanced = true;
                    resource = ThreeMfResource.ParseResource(element, resourceMap, context);
                }

                if (resource != null)
                {
                    Resources.Add(resource);
                    resourceMap.Add(resource.Id, resource);
                }
            }
        }

        private void ReadBuild(XmlReader reader, Dictionary<int, ThreeMfResource> resourceMap, LoadContext context)
        {
            if (reader.IsEmptyElement)
            {
                return;
            }

            var depth = reader.Depth;
            var advanced = false;
            while (reader.ReadToChildElement(depth, ref advanced))
            {
                if (reader.IsElement(ThreeMfModelItem.ItemName.LocalName, ModelNamespace))
                {
                    Items.Add(ThreeMfModelItem.ReadItem(reader, resourceMap, context));
                }
                else
                {
                    reader.SkipElementContents();
                }
            }
        }

        /// <summary>
        /// Keeps the state shared by every model part loaded from the same package, so objects living in other
        /// model parts, as defined by the production extension, can be resolved and reused.
        /// </summary>
        internal class LoadContext
        {
            private readonly Dictionary<string, Dictionary<int, ThreeMfResource>> _resourcesByPath = new Dictionary<string, Dictionary<int, ThreeMfResource>>();
            private readonly HashSet<string> _pathsBeingLoaded = new HashSet<string>();
            private readonly List<ThreeMfResource> _externalResources = new List<ThreeMfResource>();

            public ThreeMfPackage Package { get; }

            /// <summary>
            /// The value every vertex position is multiplied by while the model is read.
            /// </summary>
            public double VertexScale { get; }

            public LoadContext(ThreeMfPackage package, double vertexScale = 1.0)
            {
                Package = package;
                VertexScale = vertexScale;
            }

            /// <summary>
            /// Gets the resources of the model part at the given path, loading the part when needed.
            /// </summary>
            /// <param name="path">The path of the model part, as given by the production extension.</param>
            /// <returns>The resources of the model part, indexed by their id.</returns>
            public Dictionary<int, ThreeMfResource> GetResources(string path)
            {
                if (_resourcesByPath.TryGetValue(path, out var resources))
                {
                    return resources;
                }

                if (!_pathsBeingLoaded.Add(path))
                {
                    throw new ThreeMfParseException($"The model part '{path}' references itself.");
                }

                try
                {
                    var part = Package.GetPart(new Uri(path, UriKind.RelativeOrAbsolute));
                    using (var stream = part.GetStream())
                    {
                        if (stream == null)
                        {
                            throw new ThreeMfParseException($"Unable to find the model part '{path}'.");
                        }

                        var model = Load(stream, this);
                        resources = model.ResourceMap;
                        CollectExternalResources(model);
                    }
                }
                finally
                {
                    _pathsBeingLoaded.Remove(path);
                }

                _resourcesByPath[path] = resources;
                return resources;
            }

            /// <summary>
            /// Adds the materials, colors and textures loaded from other model parts to the given model, so they can
            /// be processed along the model own resources.
            /// </summary>
            /// <param name="model">The model to add the resources to.</param>
            public void MergeExternalResources(ThreeMfDocument model)
            {
                foreach (var resource in _externalResources)
                {
                    if (!model.Resources.Contains(resource))
                    {
                        model.Resources.Add(resource);
                    }
                }
            }

            private void CollectExternalResources(ThreeMfDocument model)
            {
                foreach (var resource in model.Resources)
                {
                    if (!(resource is ThreeMfObject) && !_externalResources.Contains(resource))
                    {
                        _externalResources.Add(resource);
                    }
                }
            }
        }
    }
}
