using System.Collections.Generic;
using System.Xml;
using System.Xml.Linq;
using TriLibCore.ThreeMf.Extensions;
using UnityEngine;

namespace TriLibCore.ThreeMf
{
    /// <summary>
    /// Represents a 3MF object, which either holds a mesh or is composed of other objects through its components.
    /// </summary>
    /// <remarks>
    /// The mesh is kept as the vertex positions and the triangle indices read from the file, instead of as a
    /// triangle list holding its vertices by value, so a model with millions of triangles does not need several
    /// times its own size in memory before it is converted.
    /// </remarks>
    public class ThreeMfObject : ThreeMfResource
    {
        private const string NameAttributeName = "name";
        private const string PartNumberAttributeName = "partnumber";
        private const string PropertyReferenceAttributeName = "pid";
        private const string PropertyIndexAttributeName = "pindex";
        private const string ThumbnailAttributeName = "thumbnail";
        private const string TypeAttributeName = "type";

        internal static XName MeshName = XName.Get("mesh", ThreeMfDocument.ModelNamespace);
        internal static XName ComponentsName = XName.Get("components", ThreeMfDocument.ModelNamespace);
        internal static XName VerticesName = XName.Get("vertices", ThreeMfDocument.ModelNamespace);
        internal static XName VertexName = XName.Get("vertex", ThreeMfDocument.ModelNamespace);
        internal static XName TrianglesName = XName.Get("triangles", ThreeMfDocument.ModelNamespace);
        internal static XName TriangleName = XName.Get("triangle", ThreeMfDocument.ModelNamespace);

        private const string XAttributeName = "x";
        private const string YAttributeName = "y";
        private const string ZAttributeName = "z";
        private const string V1AttributeName = "v1";
        private const string V2AttributeName = "v2";
        private const string V3AttributeName = "v3";
        private const string V1PropertyAttributeName = "p1";
        private const string V2PropertyAttributeName = "p2";
        private const string V3PropertyAttributeName = "p3";

        /// <summary>
        /// The value used on the triangle property indices when the triangle has no property index.
        /// </summary>
        public const int NoPropertyIndex = -1;

        public ThreeMfObjectType Type { get; set; }
        public IThreeMfPropertyResource PropertyResource { get; set; }
        public int PropertyIndex { get; set; }
        public string PartNumber { get; set; }
        public string Name { get; set; }
        public byte[] ThumbnailData { get; set; }

        /// <summary>
        /// The vertex positions of this object mesh, already converted to the Unity coordinate precision.
        /// </summary>
        public List<Vector3> Vertices { get; private set; }

        /// <summary>
        /// The vertex indices of this object mesh triangles, three per triangle.
        /// </summary>
        public List<int> TriangleIndices { get; private set; }

        /// <summary>
        /// Whether any triangle of this object mesh has properties.
        /// </summary>
        public bool HasTriangleProperties { get; private set; }

        /// <summary>
        /// The property resource shared by every triangle of this mesh, while they all share one.
        /// </summary>
        private IThreeMfPropertyResource _uniformPropertyResource;

        /// <summary>
        /// The property resource of each triangle of this object mesh, or <see langword="null"/> while every
        /// triangle shares <see cref="_uniformPropertyResource"/>.
        /// </summary>
        private List<IThreeMfPropertyResource> _trianglePropertyResources;

        /// <summary>
        /// The property indices of each triangle of this object mesh, three per triangle, holding
        /// <see cref="NoPropertyIndex"/> where the triangle has no index. This is <see langword="null"/> when no
        /// triangle of this mesh has properties.
        /// </summary>
        public List<int> TrianglePropertyIndices { get; private set; }

        /// <summary>
        /// Gets the property resource of the given triangle.
        /// </summary>
        /// <param name="triangleIndex">The index of the triangle.</param>
        /// <returns>The property resource, or <see langword="null"/> when the triangle has none.</returns>
        public IThreeMfPropertyResource GetTrianglePropertyResource(int triangleIndex)
        {
            return _trianglePropertyResources != null
                ? _trianglePropertyResources[triangleIndex]
                : _uniformPropertyResource;
        }

        /// <summary>
        /// The number of triangles of this object mesh.
        /// </summary>
        public int TriangleCount => TriangleIndices == null ? 0 : TriangleIndices.Count / 3;

        public IList<ThreeMfComponent> Components { get; } = new List<ThreeMfComponent>();

        public ThreeMfObject()
        {
            Type = ThreeMfObjectType.Model;
        }

        /// <summary>
        /// Reads an object from the element the reader is positioned on, along its mesh and its components.
        /// </summary>
        /// <param name="reader">The reader, positioned on an object element.</param>
        /// <param name="resourceMap">The resources of the model part being read, indexed by their id.</param>
        /// <param name="context">The context shared by every model part of the same package.</param>
        /// <returns>The object read from the element.</returns>
        internal static ThreeMfObject ReadObject(XmlReader reader, Dictionary<int, ThreeMfResource> resourceMap, ThreeMfDocument.LoadContext context)
        {
            var obj = new ThreeMfObject();
            var element = reader.ReadElementAttributes();
            obj.Id = element.AttributeIntValueOrThrow(IdAttributeName);
            obj.Type = ParseObjectType(element.Attribute(TypeAttributeName)?.Value);
            obj.PartNumber = element.Attribute(PartNumberAttributeName)?.Value;
            obj.Name = element.Attribute(NameAttributeName)?.Value;

            var thumbnailPath = element.Attribute(ThumbnailAttributeName)?.Value;
            if (thumbnailPath != null)
            {
                obj.ThumbnailData = context.Package.GetPartBytes(thumbnailPath);
            }

            if (!reader.IsEmptyElement)
            {
                var depth = reader.Depth;
                var advanced = false;
                while (reader.ReadToChildElement(depth, ref advanced))
                {
                    if (reader.IsElement(MeshName.LocalName, ThreeMfDocument.ModelNamespace))
                    {
                        obj.ReadMesh(reader, resourceMap, context.VertexScale);
                    }
                    else if (reader.IsElement(ComponentsName.LocalName, ThreeMfDocument.ModelNamespace))
                    {
                        obj.ReadComponents(reader, resourceMap, context);
                    }
                    else
                    {
                        reader.SkipElementContents();
                    }
                }
            }

            if (resourceMap.TryGetPropertyResource(element, PropertyReferenceAttributeName, out var propertyResource))
            {
                obj.PropertyResource = propertyResource;
                obj.PropertyIndex = propertyResource.ParseAndValidateRequiredResourceIndex(element, PropertyIndexAttributeName);
            }
            else if (element.Attribute(PropertyReferenceAttributeName) == null && element.Attribute(PropertyIndexAttributeName) != null)
            {
                throw new ThreeMfParseException($"Attribute '{PropertyIndexAttributeName}' is only valid if '{PropertyReferenceAttributeName}' is also specified.");
            }

            return obj;
        }

        internal static ThreeMfObjectType ParseObjectType(string value)
        {
            switch (value)
            {
                case "model":
                case null:
                    return ThreeMfObjectType.Model;
                case "support":
                    return ThreeMfObjectType.Support;
                case "other":
                    return ThreeMfObjectType.Other;
                default:
                    throw new ThreeMfParseException($"Invalid object type '{value}'.");
            }
        }

        private void ReadMesh(XmlReader reader, Dictionary<int, ThreeMfResource> resourceMap, double vertexScale)
        {
            Vertices = new List<Vector3>();
            TriangleIndices = new List<int>();
            if (reader.IsEmptyElement)
            {
                return;
            }

            var buffers = new MeshAttributeBuffers();
            var depth = reader.Depth;
            var advanced = false;
            while (reader.ReadToChildElement(depth, ref advanced))
            {
                if (reader.IsElement(VerticesName.LocalName, ThreeMfDocument.ModelNamespace))
                {
                    ReadVertices(reader, vertexScale, buffers);
                }
                else if (reader.IsElement(TrianglesName.LocalName, ThreeMfDocument.ModelNamespace))
                {
                    ReadTriangles(reader, resourceMap, buffers);
                }
                else
                {
                    reader.SkipElementContents();
                }
            }
        }

        private void ReadVertices(XmlReader reader, double vertexScale, MeshAttributeBuffers buffers)
        {
            if (reader.IsEmptyElement)
            {
                return;
            }

            var depth = reader.Depth;
            var advanced = false;
            while (reader.ReadToChildElement(depth, ref advanced))
            {
                if (reader.IsElement(VertexName.LocalName, ThreeMfDocument.ModelNamespace))
                {
                    buffers.Read(reader, false);
                    var x = buffers.ParseDouble(SlotX, XAttributeName);
                    var y = buffers.ParseDouble(SlotY, YAttributeName);
                    var z = buffers.ParseDouble(SlotZ, ZAttributeName);
                    Vertices.Add(new Vector3((float)(x * vertexScale), (float)(y * vertexScale), (float)(z * vertexScale)));
                }
                reader.SkipElementContents();
            }
        }

        private void ReadTriangles(XmlReader reader, Dictionary<int, ThreeMfResource> resourceMap, MeshAttributeBuffers buffers)
        {
            if (reader.IsEmptyElement)
            {
                return;
            }

            var depth = reader.Depth;
            var advanced = false;
            while (reader.ReadToChildElement(depth, ref advanced))
            {
                if (reader.IsElement(TriangleName.LocalName, ThreeMfDocument.ModelNamespace))
                {
                    ReadTriangle(reader, resourceMap, buffers);
                }
                reader.SkipElementContents();
            }
        }

        private void ReadTriangle(XmlReader reader, Dictionary<int, ThreeMfResource> resourceMap, MeshAttributeBuffers buffers)
        {
            buffers.Read(reader, true);

            var v1Index = buffers.ParseInt(SlotV1, V1AttributeName);
            var v2Index = buffers.ParseInt(SlotV2, V2AttributeName);
            var v3Index = buffers.ParseInt(SlotV3, V3AttributeName);

            if (v1Index == v2Index || v1Index == v3Index || v2Index == v3Index)
            {
                throw new ThreeMfParseException("Triangle must specify distinct indices.");
            }

            var vertexCount = Vertices.Count;
            if (v1Index < 0 || v1Index >= vertexCount ||
                v2Index < 0 || v2Index >= vertexCount ||
                v3Index < 0 || v3Index >= vertexCount)
            {
                throw new ThreeMfParseException("Triangle vertex index does not exist.");
            }

            TriangleIndices.Add(v1Index);
            TriangleIndices.Add(v2Index);
            TriangleIndices.Add(v3Index);

            if (resourceMap.TryGetPropertyResource(buffers.Values[SlotPid], buffers.Lengths[SlotPid], PropertyReferenceAttributeName, out var propertyResource))
            {
                if (!HasTriangleProperties)
                {
                    // Create property lists when the first triangle with properties is encountered.
                    var triangleCount = TriangleCount;
                    HasTriangleProperties = true;
                    TrianglePropertyIndices = new List<int>(triangleCount * 3);
                    for (var i = 0; i < triangleCount - 1; i++)
                    {
                        AddTriangleProperties(null, NoPropertyIndex, NoPropertyIndex, NoPropertyIndex);
                    }
                }

                AddTriangleProperties(
                    propertyResource,
                    propertyResource.ParseAndValidateOptionalResourceIndex(buffers.Values[SlotP1], buffers.Lengths[SlotP1], V1PropertyAttributeName) ?? NoPropertyIndex,
                    propertyResource.ParseAndValidateOptionalResourceIndex(buffers.Values[SlotP2], buffers.Lengths[SlotP2], V2PropertyAttributeName) ?? NoPropertyIndex,
                    propertyResource.ParseAndValidateOptionalResourceIndex(buffers.Values[SlotP3], buffers.Lengths[SlotP3], V3PropertyAttributeName) ?? NoPropertyIndex);
            }
            else if (HasTriangleProperties)
            {
                AddTriangleProperties(null, NoPropertyIndex, NoPropertyIndex, NoPropertyIndex);
            }
        }

        private void AddTriangleProperties(IThreeMfPropertyResource propertyResource, int v1PropertyIndex, int v2PropertyIndex, int v3PropertyIndex)
        {
            var triangleIndex = TrianglePropertyIndices.Count / 3;
            if (_trianglePropertyResources != null)
            {
                _trianglePropertyResources.Add(propertyResource);
            }
            else if (triangleIndex == 0)
            {
                _uniformPropertyResource = propertyResource;
            }
            else if (!ReferenceEquals(propertyResource, _uniformPropertyResource))
            {
                _trianglePropertyResources = new List<IThreeMfPropertyResource>(triangleIndex + 1);
                for (var i = 0; i < triangleIndex; i++)
                {
                    _trianglePropertyResources.Add(_uniformPropertyResource);
                }

                _trianglePropertyResources.Add(propertyResource);
            }

            TrianglePropertyIndices.Add(v1PropertyIndex);
            TrianglePropertyIndices.Add(v2PropertyIndex);
            TrianglePropertyIndices.Add(v3PropertyIndex);
        }

        private const int SlotV1 = 0;
        private const int SlotV2 = 1;
        private const int SlotV3 = 2;
        private const int SlotPid = 3;
        private const int SlotP1 = 4;
        private const int SlotP2 = 5;
        private const int SlotP3 = 6;

        private const int SlotX = 0;
        private const int SlotY = 1;
        private const int SlotZ = 2;

        /// <summary>
        /// Holds the attribute values of the vertex or triangle being read, one reusable buffer per
        /// attribute.
        /// </summary>
        private sealed class MeshAttributeBuffers
        {
            private const int SlotCount = 7;
            private const int InitialSlotSize = 32;

            /// <summary>
            /// The length recorded for an attribute the element does not carry.
            /// </summary>
            private const int Absent = -1;

            public readonly char[][] Values = new char[SlotCount][];
            public readonly int[] Lengths = new int[SlotCount];

            public MeshAttributeBuffers()
            {
                for (var i = 0; i < SlotCount; i++)
                {
                    Values[i] = new char[InitialSlotSize];
                }
            }

            /// <summary>
            /// Reads the attributes of the element the reader is positioned on into the buffers,
            /// leaving the reader on that element.
            /// </summary>
            /// <param name="reader">The reader, positioned on a vertex or triangle element.</param>
            /// <param name="triangle">Whether the element is a triangle rather than a vertex.</param>
            public void Read(XmlReader reader, bool triangle)
            {
                for (var i = 0; i < SlotCount; i++)
                {
                    Lengths[i] = Absent;
                }

                if (!reader.MoveToFirstAttribute())
                {
                    return;
                }

                do
                {
                    if (reader.Prefix.Length != 0)
                    {
                        continue;
                    }

                    var slot = triangle ? TriangleSlot(reader.LocalName) : VertexSlot(reader.LocalName);
                    if (slot >= 0)
                    {
                        Lengths[slot] = reader.ReadAttributeValue(ref Values[slot]);
                    }
                } while (reader.MoveToNextAttribute());

                reader.MoveToElement();
            }

            public int ParseInt(int slot, string attributeName)
            {
                if (Lengths[slot] == Absent)
                {
                    throw new ThreeMfParseException($"Expected attribute '{attributeName}'.");
                }

                return XmlExtensions.ParseIntOrThrow(Values[slot], Lengths[slot], attributeName);
            }

            public double ParseDouble(int slot, string attributeName)
            {
                if (Lengths[slot] == Absent)
                {
                    throw new ThreeMfParseException($"Expected attribute '{attributeName}'.");
                }

                return XmlExtensions.ParseDoubleOrThrow(Values[slot], Lengths[slot], attributeName);
            }

            private static int TriangleSlot(string localName)
            {
                switch (localName)
                {
                    case V1AttributeName: return SlotV1;
                    case V2AttributeName: return SlotV2;
                    case V3AttributeName: return SlotV3;
                    case PropertyReferenceAttributeName: return SlotPid;
                    case V1PropertyAttributeName: return SlotP1;
                    case V2PropertyAttributeName: return SlotP2;
                    case V3PropertyAttributeName: return SlotP3;
                    default: return -1;
                }
            }

            private static int VertexSlot(string localName)
            {
                switch (localName)
                {
                    case XAttributeName: return SlotX;
                    case YAttributeName: return SlotY;
                    case ZAttributeName: return SlotZ;
                    default: return -1;
                }
            }
        }

        private void ReadComponents(XmlReader reader, Dictionary<int, ThreeMfResource> resourceMap, ThreeMfDocument.LoadContext context)
        {
            if (reader.IsEmptyElement)
            {
                return;
            }

            var depth = reader.Depth;
            var advanced = false;
            while (reader.ReadToChildElement(depth, ref advanced))
            {
                if (reader.IsElement(ThreeMfComponent.ComponentName.LocalName, ThreeMfDocument.ModelNamespace))
                {
                    Components.Add(ThreeMfComponent.ReadComponent(reader, resourceMap, context));
                }
                else
                {
                    reader.SkipElementContents();
                }
            }
        }
    }
}
