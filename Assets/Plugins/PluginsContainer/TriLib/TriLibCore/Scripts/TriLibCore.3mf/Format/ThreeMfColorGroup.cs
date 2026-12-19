using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using TriLibCore.ThreeMf.Extensions;

namespace TriLibCore.ThreeMf
{
    public class ThreeMfColorGroup : ThreeMfResource, IThreeMfPropertyResource
    {
        public IList<ThreeMfColor> Colors { get; } = new List<ThreeMfColor>();

        IEnumerable<IThreeMfPropertyItem> IThreeMfPropertyResource.PropertyItems => Colors;

        internal static ThreeMfColorGroup ParseColorGroup(XElement element)
        {
            var colorGroup = new ThreeMfColorGroup();
            colorGroup.Id = element.AttributeIntValueOrThrow(IdAttributeName);
            foreach (var colorElement in element.Elements(ThreeMfColor.ColorName))
            {
                var color = ThreeMfColor.ParseColor(colorElement);
                colorGroup.Colors.Add(color);
            }

            return colorGroup;
        }
    }
}
