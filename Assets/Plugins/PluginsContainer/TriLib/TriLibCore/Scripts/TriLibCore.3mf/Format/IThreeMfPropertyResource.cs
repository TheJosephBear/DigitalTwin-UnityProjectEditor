using System.Collections.Generic;

namespace TriLibCore.ThreeMf
{
    public interface IThreeMfPropertyResource
    {
        IEnumerable<IThreeMfPropertyItem> PropertyItems { get; }
    }
}
