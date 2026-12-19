using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Xml.Linq;

namespace TriLibCore.ThreeMf.Extensions
{
    internal static class IThreeMfPropertyResourceExtensions
    {
        public static bool TryGetPropertyResource(this Dictionary<int, ThreeMfResource> resourceMap, XElement element, string attributeName, out IThreeMfPropertyResource propertyResource)
        {
            propertyResource = null;
            var propertyReferenceAttribute = element.Attribute(attributeName);
            if (propertyReferenceAttribute != null)
            {
                if (!int.TryParse(propertyReferenceAttribute.Value, out var propertyIndex))
                {
                    throw new ThreeMfParseException($"Property reference index '{propertyReferenceAttribute.Value}' is not an int.");
                }

                if (resourceMap.ContainsKey(propertyIndex))
                {
                    propertyResource = resourceMap[propertyIndex] as IThreeMfPropertyResource;
                    if (propertyResource == null)
                    {
                        throw new ThreeMfParseException($"Property resource was expected to be of type {nameof(IThreeMfPropertyResource)}.");
                    }

                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Looks up the property resource referenced by an attribute value already read into a buffer.
        /// </summary>
        /// <param name="resourceMap">The resources of the model part being read, indexed by their id.</param>
        /// <param name="chars">The buffer holding the attribute value.</param>
        /// <param name="length">The length of the value in the buffer, or a negative value when the attribute is absent.</param>
        /// <param name="attributeName">The name of the attribute, used in the error message.</param>
        /// <param name="propertyResource">Receives the referenced resource.</param>
        /// <returns><see langword="true"/> when the attribute references a known resource; otherwise, <see langword="false"/>.</returns>
        public static bool TryGetPropertyResource(this Dictionary<int, ThreeMfResource> resourceMap, char[] chars, int length, string attributeName, out IThreeMfPropertyResource propertyResource)
        {
            propertyResource = null;
            if (length < 0)
            {
                return false;
            }

            var propertyIndex = XmlExtensions.ParseIntOrThrow(chars, length, attributeName, ReferenceIndexErrorFormat);
            if (!resourceMap.TryGetValue(propertyIndex, out var resource))
            {
                return false;
            }

            propertyResource = resource as IThreeMfPropertyResource;
            if (propertyResource == null)
            {
                throw new ThreeMfParseException($"Property resource was expected to be of type {nameof(IThreeMfPropertyResource)}.");
            }

            return true;
        }

        /// <summary>
        /// Parses and validates an optional property index already read into a buffer.
        /// </summary>
        /// <param name="propertyResource">The resource the index refers into.</param>
        /// <param name="chars">The buffer holding the attribute value.</param>
        /// <param name="length">The length of the value in the buffer, or a negative value when the attribute is absent.</param>
        /// <param name="attributeName">The name of the attribute, used in the error message.</param>
        /// <returns>The index, or <see langword="null"/> when the attribute is absent.</returns>
        public static int? ParseAndValidateOptionalResourceIndex(this IThreeMfPropertyResource propertyResource, char[] chars, int length, string attributeName)
        {
            if (length < 0)
            {
                return null;
            }

            var index = XmlExtensions.ParseIntOrThrow(chars, length, attributeName, PropertyIndexErrorFormat);
            propertyResource.ValidatePropertyIndex(index);
            return index;
        }

        /// <summary>
        /// Message format for a property reference value that is not an int.
        /// </summary>
        private const string ReferenceIndexErrorFormat = "Property reference index '{0}' is not an int.";

        private const string PropertyIndexErrorFormat = "Property index '{0}' is not an int.";

        public static int ParseAndValidateRequiredResourceIndex(this IThreeMfPropertyResource propertyResource, XElement element, string attributeName)
        {
            var index = element.AttributeIntValueOrThrow(attributeName);
            propertyResource.ValidatePropertyIndex(index);
            return index;
        }

        public static int? ParseAndValidateOptionalResourceIndex(this IThreeMfPropertyResource propertyResource, XElement element, string attributeName)
        {
            var attribute = element.Attribute(attributeName);
            if (attribute == null)
            {
                return null;
            }

            if (!int.TryParse(attribute.Value, out var index))
            {
                throw new ThreeMfParseException($"Property index '{attribute.Value}' is not an int.");
            }

            propertyResource.ValidatePropertyIndex(index);

            return index;
        }

        private static void ValidatePropertyIndex(this IThreeMfPropertyResource propertyResource, int index)
        {
            var propertyCount =
                (propertyResource.PropertyItems as IList<ThreeMfBase>)?.Count ??
                (propertyResource.PropertyItems as IList<ThreeMfColor>)?.Count ??
                (propertyResource.PropertyItems as IList<ThreeMfTexture2DCoordinate>)?.Count ??
                -1;
            if (propertyCount == -1)
            {
                Debug.Assert(false, "Unknown property item type.  Falling back to much slower .Count().");
                propertyCount = propertyResource.PropertyItems.Count();
            }

            if (index < 0 || index >= propertyCount)
            {
                throw new ThreeMfParseException($"Property index is out of range.  Value must be [0, {propertyCount}).");
            }
        }
    }
}
