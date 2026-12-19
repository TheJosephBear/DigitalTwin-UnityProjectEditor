using System;

namespace TriLibCore.ThreeMf
{
    public enum ThreeMfImageContentType
    {
        Jpeg,
        Png
    }

    internal static class ThreeMfImageContentTypeExtensions
    {
        private const string JpegContentType = "image/jpeg";
        private const string PngContentType = "image/png";

        public static ThreeMfImageContentType ParseContentType(string contentType)
        {
            switch (contentType)
            {
                case JpegContentType:
                    return ThreeMfImageContentType.Jpeg;
                case PngContentType:
                    return ThreeMfImageContentType.Png;
                default:
                    throw new ThreeMfParseException($"Invalid image content type '{contentType}'.");
            }
        }
    }
}
