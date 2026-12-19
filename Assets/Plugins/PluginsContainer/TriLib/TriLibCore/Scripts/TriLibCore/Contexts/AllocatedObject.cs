using Object = UnityEngine.Object;

namespace TriLibCore
{
    /// <summary>
    /// Represents an UnityEngine.Object allocated during the import process.
    /// </summary>
    public class AllocatedObject
    {
        /// <summary>
        /// The allocated UnityEngine.Object itself.
        /// </summary>
        public Object Source;

        /// <summary>
        /// Whether the source of the allocated object was embedded.
        /// </summary>
        public bool IsEmbedded;

        public AllocatedObject(Object source, bool isEmbedded)
        {
            Source = source;
            IsEmbedded = isEmbedded;
        }

        public static implicit operator Object (AllocatedObject obj) => obj.Source;
    }
}
