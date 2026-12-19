using System.Xml.Linq;
using TriLibCore.ThreeMf.Extensions;

namespace TriLibCore.ThreeMf
{
    public class ThreeMfColor : IThreeMfPropertyItem
    {
        private const string ColorAttributeName = "color";

        internal static XName ColorName = XName.Get("color", ThreeMfDocument.MaterialNamespace);

        public ThreeMfsRGBColor Color { get; set; }

        public ThreeMfColor(ThreeMfsRGBColor color)
        {
            Color = color;
        }

        internal static ThreeMfColor ParseColor(XElement element)
        {
            var color = ThreeMfsRGBColor.Parse(element.AttributeValueOrThrow(ColorAttributeName));
            return new ThreeMfColor(color);
        }
    }
}
