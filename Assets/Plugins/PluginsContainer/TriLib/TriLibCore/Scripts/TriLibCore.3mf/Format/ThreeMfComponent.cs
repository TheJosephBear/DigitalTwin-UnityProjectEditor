using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using TriLibCore.ThreeMf.Extensions;

namespace TriLibCore.ThreeMf
{
    public class ThreeMfComponent
    {
        private const string ObjectIdAttributeName = "objectid";
        private const string TransformAttributeName = "transform";

        internal static XName ComponentName = XName.Get("component", ThreeMfDocument.ModelNamespace);

        private ThreeMfResource _obj;

        public ThreeMfResource Object
        {
            get => _obj;
            set => _obj = value ?? throw new ArgumentNullException(nameof(value));
        }

        public ThreeMfMatrix Transform { get; set; }

        public ThreeMfComponent(ThreeMfResource obj, ThreeMfMatrix transform)
        {
            Object = obj;
            Transform = transform;
        }

        internal static ThreeMfComponent ReadComponent(XmlReader reader, Dictionary<int, ThreeMfResource> resourceMap, ThreeMfDocument.LoadContext context)
        {
            var path = reader.GetAttribute(ThreeMfDocument.PathAttributeName.LocalName, ThreeMfDocument.ProductionNamespace);
            var objectIdValue = reader.AttributeValueOrThrow(ObjectIdAttributeName);
            var transform = ThreeMfMatrix.ParseMatrix(reader.GetAttribute(ThreeMfMatrix.TransformAttributeName));
            reader.SkipElementContents();

            if (!string.IsNullOrEmpty(path))
            {
                resourceMap = context.GetResources(path);
            }

            if (!int.TryParse(objectIdValue, out var objectId) || !resourceMap.ContainsKey(objectId))
            {
                throw new ThreeMfParseException(string.IsNullOrEmpty(path)
                    ? $"Invalid object id {objectIdValue}."
                    : $"Invalid object id {objectIdValue} on model part '{path}'.");
            }

            return new ThreeMfComponent(resourceMap[objectId], transform);
        }
    }
}
