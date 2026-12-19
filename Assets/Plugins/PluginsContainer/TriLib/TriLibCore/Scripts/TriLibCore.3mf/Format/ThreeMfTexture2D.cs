using System;
using System.Collections.Generic;
using System.Xml.Linq;
using TriLibCore.ThreeMf.Extensions;

namespace TriLibCore.ThreeMf
{
    public class ThreeMfTexture2D : ThreeMfResource
    {
        private const string PathAttributeName = "path";
        private const string ContentTypeAttributeName = "contenttype";
        private const string TileStyleUAttributeName = "tilestyleu";
        private const string TileStyleVAttributeName = "tilestylev";

        private byte[] _textureBytes;

        public ThreeMfImageContentType ContentType { get; set; }
        public ThreeMfBoundingBox BoundingBox { get; set; }
        public ThreeMfTileStyle TileStyleU { get; set; }
        public ThreeMfTileStyle TileStyleV { get; set; }

        public byte[] TextureBytes
        {
            get => _textureBytes;
            set => _textureBytes = value ?? throw new ArgumentNullException(nameof(value));
        }

        public ThreeMfTexture2D(byte[] textureBytes, ThreeMfImageContentType contentType)
        {
            BoundingBox = ThreeMfBoundingBox.Default;
            TextureBytes = textureBytes;
            ContentType = contentType;
        }

        internal static ThreeMfTexture2D ParseTexture(XElement element, ThreeMfPackage package)
        {
            var path = element.AttributeValueOrThrow(PathAttributeName);
            var id = element.AttributeIntValueOrThrow(IdAttributeName);
            var textureBytes = package.GetPartBytes(path);
            if (textureBytes == null)
            {
                throw new ThreeMfParseException($"Unable to find the texture part '{path}'.");
            }
            var contentType = ThreeMfImageContentTypeExtensions.ParseContentType(element.AttributeValueOrThrow(ContentTypeAttributeName));
            var texture = new ThreeMfTexture2D(textureBytes, contentType)
            {
                BoundingBox = ThreeMfBoundingBox.ParseBoundingBox(element.Attribute(ThreeMfBoundingBox.BoundingBoxAttributeName)?.Value),
                TileStyleU = ThreeMfTileStyleExtensions.ParseTileStyle(element.Attribute(TileStyleUAttributeName)?.Value),
                TileStyleV = ThreeMfTileStyleExtensions.ParseTileStyle(element.Attribute(TileStyleVAttributeName)?.Value)
            };

            texture.Id = id;
            return texture;
        }
    }
}
