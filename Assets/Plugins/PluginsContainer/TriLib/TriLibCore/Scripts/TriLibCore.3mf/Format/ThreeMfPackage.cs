using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using ICSharpCode.SharpZipLib.Core;
using ICSharpCode.SharpZipLib.Zip;

namespace TriLibCore.ThreeMf
{
    /// <summary>
    /// Represents a relationship between the 3MF package and one of its parts.
    /// </summary>
    public class ThreeMfPackageRelationship
    {
        public ThreeMfPackageRelationship(ThreeMfPackage package, string target, string id, string type)
        {
            Package = package;
            TargetUri = new Uri(target, UriKind.RelativeOrAbsolute);
            Id = id;
            Type = type;
        }

        public string Id { get; }
        public ThreeMfPackage Package { get; }
        public Uri TargetUri { get; }
        public string Type { get; }
    }

    /// <summary>
    /// Represents a single part (file) of a 3MF package.
    /// </summary>
    public class ThreeMfPackagePart
    {
        private readonly ThreeMfPackage _package;

        public Uri Uri { get; }

        public ThreeMfPackagePart(Uri uri, ThreeMfPackage package)
        {
            _package = package;
            Uri = uri;
        }

        /// <summary>
        /// Opens a stream to read this part contents.
        /// </summary>
        /// <returns>The part stream, or <see langword="null"/> when the part is not in the package.</returns>
        public Stream GetStream()
        {
            return _package.ReadFile(Uri.OriginalString, out _);
        }
    }

    /// <summary>
    /// Reads the parts of a 3MF package, which is a zip file holding the model parts, their relationships and
    /// their resources.
    /// </summary>
    /// <remarks>
    /// Every part stream keeps its own position and inflater, so parts can be read while another part is being read.
    /// </remarks>
    public class ThreeMfPackage : IDisposable
    {
        private const string RelationshipsPath = "_rels/.rels";

        private ZipFile _zipFile;
        private XDocument _relationships;

        public static ThreeMfPackage Open(Stream stream)
        {
            var package = new ThreeMfPackage();
            package._zipFile = new ZipFile(stream);
            package.ReadRelationships();
            return package;
        }

        /// <summary>
        /// Opens a stream to read the contents of the file at the given path.
        /// </summary>
        /// <param name="path">The path of the file, which may be given as an absolute part name.</param>
        /// <param name="fileSize">Receives the size of the file, or zero when the file is not in the package.</param>
        /// <returns>The file stream, or <see langword="null"/> when the file is not in the package.</returns>
        public Stream ReadFile(string path, out long fileSize)
        {
            path = new ZipNameTransform().TransformFile(path);
            var zipEntry = _zipFile.GetEntry(path);
            if (zipEntry == null)
            {
                fileSize = 0;
                return null;
            }
            fileSize = zipEntry.Size;
            return _zipFile.GetInputStream(zipEntry);
        }

        /// <summary>
        /// Reads the whole contents of the file at the given path.
        /// </summary>
        /// <param name="path">The path of the file, which may be given as an absolute part name.</param>
        /// <returns>The file contents, or <see langword="null"/> when the file is not in the package.</returns>
        public byte[] GetPartBytes(string path)
        {
            using (var stream = ReadFile(path, out var fileSize))
            {
                if (stream == null)
                {
                    return null;
                }
                if (fileSize > 0)
                {
                    var data = new byte[fileSize];
                    StreamUtils.ReadFully(stream, data);
                    return data;
                }
                using (var memoryStream = new MemoryStream())
                {
                    stream.CopyTo(memoryStream);
                    return memoryStream.ToArray();
                }
            }
        }

        /// <summary>
        /// Gets the package relationships having the given type.
        /// </summary>
        /// <param name="relationshipType">The relationship type to look for.</param>
        /// <returns>The matching relationships.</returns>
        public IEnumerable<ThreeMfPackageRelationship> GetRelationshipsByType(string relationshipType)
        {
            if (_relationships?.Root == null)
            {
                return Enumerable.Empty<ThreeMfPackageRelationship>();
            }
            var ns = _relationships.Root.Attribute(XName.Get("xmlns"))?.Value ?? _relationships.Root.Name.NamespaceName;
            return _relationships.Root
                .Descendants(XName.Get("Relationship", ns))
                .Where(relationship => relationship.Attribute(XName.Get("Type"))?.Value == relationshipType)
                .Select(relationship => new ThreeMfPackageRelationship(
                    this,
                    relationship.Attribute(XName.Get("Target"))?.Value,
                    relationship.Attribute(XName.Get("Id"))?.Value,
                    relationship.Attribute(XName.Get("Type"))?.Value));
        }

        public ThreeMfPackagePart GetPart(Uri uri)
        {
            return new ThreeMfPackagePart(uri, this);
        }

        public void Dispose()
        {
        }

        private void ReadRelationships()
        {
            using (var stream = ReadFile(RelationshipsPath, out _))
            {
                if (stream == null)
                {
                    return;
                }
                _relationships = XDocument.Load(stream);
            }
        }
    }
}
