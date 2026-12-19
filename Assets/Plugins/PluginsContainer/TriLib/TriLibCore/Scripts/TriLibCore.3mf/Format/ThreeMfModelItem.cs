using System;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using TriLibCore.ThreeMf.Extensions;

namespace TriLibCore.ThreeMf
{
    public class ThreeMfModelItem
    {
        private const string ObjectIdAttributeName = "objectid";
        private const string PartNumberAttributeName = "partnumber";

        internal static XName ItemName = XName.Get("item", ThreeMfDocument.ModelNamespace);

        private ThreeMfResource _obj;

        public ThreeMfResource Object
        {
            get => _obj;
            set => _obj = value ?? throw new ArgumentNullException(nameof(value));
        }

        public ThreeMfMatrix Transform { get; set; }
        public string PartNumber { get; set; }

        public ThreeMfModelItem(ThreeMfResource obj)
        {
            Object = obj;
            Transform = ThreeMfMatrix.Identity;
        }

        internal static ThreeMfModelItem ReadItem(XmlReader reader, Dictionary<int, ThreeMfResource> resourceMap, ThreeMfDocument.LoadContext context)
        {
            var path = reader.GetAttribute(ThreeMfDocument.PathAttributeName.LocalName, ThreeMfDocument.ProductionNamespace);
            var objectIdValue = reader.AttributeValueOrThrow(ObjectIdAttributeName);
            var transform = ThreeMfMatrix.ParseMatrix(reader.GetAttribute(ThreeMfMatrix.TransformAttributeName));
            var partNumber = reader.GetAttribute(PartNumberAttributeName);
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

            var modelItem = new ThreeMfModelItem(resourceMap[objectId]);
            modelItem.Transform = transform;
            modelItem.PartNumber = partNumber;
            return modelItem;
        }
    }
}
