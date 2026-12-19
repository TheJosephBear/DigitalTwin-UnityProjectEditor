namespace TriLibCore
{
    /// <summary>
    /// Specifies where TriLib reads the texture pixels from, when a texture is both embedded into the model file
    /// and found on the file system.
    /// </summary>
    public enum TextureResolveOrder
    {
        /// <summary>
        /// Reads the texture from the resolved file, and only when there is no file, from the data embedded into
        /// the model file.
        /// This is the behavior from the previous TriLib versions.
        /// </summary>
        ResolvedFileFirst,

        /// <summary>
        /// Reads the texture from the data embedded into the model file, and only when there is no embedded data,
        /// from the resolved file.
        /// </summary>
        EmbeddedDataFirst
    }
}
