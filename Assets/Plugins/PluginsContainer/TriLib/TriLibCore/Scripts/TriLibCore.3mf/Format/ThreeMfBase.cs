using System.Xml.Linq;
using TriLibCore.ThreeMf.Extensions;

namespace TriLibCore.ThreeMf
{
    public class ThreeMfBase : IThreeMfPropertyItem
    {
        private const string NameAttributeName = "name";
        private const string DisplayColorAttributeName = "displaycolor";

        internal static XName BaseName = XName.Get("base", ThreeMfDocument.ModelNamespace);

        public string Name { get; set; }
        public ThreeMfsRGBColor Color { get; set; }

        public ThreeMfBase(string name, ThreeMfsRGBColor color)
        {
            Name = name;
            Color = color;
        }

        internal static ThreeMfBase ParseBaseMaterial(XElement baseElement)
        {
            var name = baseElement.AttributeValueOrThrow(NameAttributeName);
            var color = ThreeMfsRGBColor.Parse(baseElement.AttributeValueOrThrow(DisplayColorAttributeName));
            return new ThreeMfBase(name, color);
        }
    }
}
