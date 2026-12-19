using System;
using TriLibCore.Interfaces;

namespace TriLibCore.Utils
{
    /// <summary>
    /// Provides methods for comparing and hashing <see cref="ITexture"/> instances.
    /// </summary>
    public static class TextureComparators
    {
        /// <summary>
        /// Determines whether two <see cref="ITexture"/> instances represent the same texture.
        /// Textures having a file name are compared by their short file names, and only textures without
        /// a file name are compared by their names.
        /// </summary>
        /// <param name="a">The first texture to compare.</param>
        /// <param name="b">The second texture to compare.</param>
        /// <returns>
        /// <see langword="true"/> if both textures are considered equal; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool TextureEquals(ITexture a, ITexture b)
        {
            if (ReferenceEquals(a, b))
            {
                return true;
            }
            if (a == null || b == null)
            {
                return false;
            }

            var shortFilenameA = GetShortFilenameSafe(a.Filename);
            var shortFilenameB = GetShortFilenameSafe(b.Filename);
            if (shortFilenameA != null || shortFilenameB != null)
            {
                return shortFilenameA == shortFilenameB;
            }

            return !string.IsNullOrEmpty(a.Name) && a.Name == b.Name;
        }

        /// <summary>
        /// Safely gets the short file name (i.e., without directory paths) from the given file name.
        /// </summary>
        /// <param name="filename">The file name to process.</param>
        /// <returns>
        /// The short file name, or <see langword="null"/> if <paramref name="filename"/> is null, empty,
        /// or has no file name portion.
        /// </returns>
        private static string GetShortFilenameSafe(string filename)
        {
            if (string.IsNullOrEmpty(filename))
            {
                return null;
            }
            var shortFilename = FileUtils.GetShortFilename(filename);
            return string.IsNullOrEmpty(shortFilename) ? null : shortFilename;
        }

        /// <summary>
        /// Determines whether an <see cref="ITexture"/> instance is equal to the specified object.
        /// </summary>
        /// <param name="a">The texture to compare.</param>
        /// <param name="b">The object to compare against.</param>
        /// <returns>
        /// <see langword="true"/> if <paramref name="b"/> is an <see cref="ITexture"/> and represents the same texture as <paramref name="a"/>; otherwise, <see langword="false"/>.
        /// </returns>
        public static bool Equals(ITexture a, object b)
        {
            // If 'b' is not an ITexture, return false immediately.
            return b is ITexture other && TextureEquals(a, other);
        }

        /// <summary>
        /// Generates a hash code for the specified <see cref="ITexture"/> using its short file name, falling back
        /// to its name when the texture has no file name.
        /// </summary>
        /// <param name="a">The texture for which to generate a hash code.</param>
        /// <returns>
        /// An integer hash code suitable for use in data structures like hash tables, or zero if <paramref name="a"/> is <see langword="null"/>.
        /// </returns>
        public static int GetHashCode(ITexture a)
        {
            if (a == null)
            {
                return 0;
            }

            // Attempt to get a short file name to hash.
            var shortFilename = GetShortFilenameSafe(a.Filename);
            if (shortFilename != null)
            {
                return shortFilename.GetHashCode();
            }

            // If there is no short file name, fall back to the texture's name.
            if (!string.IsNullOrEmpty(a.Name))
            {
                return a.Name.GetHashCode();
            }

            return 0;
        }
    }
}
