using System;

namespace TriLibCore.ThreeMf
{
    public enum ThreeMfTileStyle
    {
        Wrap,
        Mirror,
        Clamp
    }

    internal static class ThreeMfTileStyleExtensions
    {
        private const string WrapStyle = "wrap";
        private const string MirrorStyle = "mirror";
        private const string ClampStyle = "clamp";

        public static ThreeMfTileStyle ParseTileStyle(string tileStyle)
        {
            switch (tileStyle)
            {
                case WrapStyle:
                case null:
                    return ThreeMfTileStyle.Wrap;
                case MirrorStyle:
                    return ThreeMfTileStyle.Mirror;
                case ClampStyle:
                    return ThreeMfTileStyle.Clamp;
                default:
                    throw new ThreeMfParseException($"Invalid tile style '{tileStyle}'.");
            }
        }
    }
}
