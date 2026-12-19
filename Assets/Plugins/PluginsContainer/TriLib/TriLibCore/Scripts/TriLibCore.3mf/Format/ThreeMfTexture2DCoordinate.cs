using System.Xml.Linq;
using TriLibCore.ThreeMf.Extensions;

namespace TriLibCore.ThreeMf
{
    public class ThreeMfTexture2DCoordinate : IThreeMfPropertyItem
    {
        private const string UAttributeName = "u";
        private const string VAttributeName = "v";

        internal static XName Texture2DCoordinateName = XName.Get("tex2coord", ThreeMfDocument.MaterialNamespace);

        public double U { get; set; }
        public double V { get; set; }

        public ThreeMfTexture2DCoordinate(double u, double v)
        {
            U = u;
            V = v;
        }

        internal static ThreeMfTexture2DCoordinate ParseCoordinate(XElement element)
        {
            var u = element.AttributeDoubleValueOrThrow(UAttributeName);
            var v = element.AttributeDoubleValueOrThrow(VAttributeName);
            return new ThreeMfTexture2DCoordinate(u, v);
        }
    }
}
