using System.Collections.Generic;
using System.Xml.Linq;

namespace TriLibCore.ThreeMf
{
    public abstract class ThreeMfResource
    {
        protected const string IdAttributeName = "id";

        internal static XName ObjectName = XName.Get("object", ThreeMfDocument.ModelNamespace);
        internal static XName BaseMaterialsName = XName.Get("basematerials", ThreeMfDocument.ModelNamespace);
        internal static XName ColorGroupName = XName.Get("colorgroup", ThreeMfDocument.MaterialNamespace);
        internal static XName Texture2DName = XName.Get("texture2d", ThreeMfDocument.MaterialNamespace);
        internal static XName Texture2DGroupName = XName.Get("texture2dgroup", ThreeMfDocument.MaterialNamespace);

        public int Id { get; internal set; }

        internal static ThreeMfResource ParseResource(XElement element, Dictionary<int, ThreeMfResource> resourceMap, ThreeMfDocument.LoadContext context)
        {
            if (element.Name == BaseMaterialsName)
            {
                return ThreeMfBaseMaterials.ParseBaseMaterials(element);
            }
            else if (element.Name == ColorGroupName)
            {
                return ThreeMfColorGroup.ParseColorGroup(element);
            }
            else if (element.Name == Texture2DName)
            {
                return ThreeMfTexture2D.ParseTexture(element, context.Package);
            }
            else if (element.Name == Texture2DGroupName)
            {
                return ThreeMfTexture2DGroup.ParseTexture2DGroup(element, resourceMap);
            }
            else
            {
                return null;
            }
        }
    }
}
