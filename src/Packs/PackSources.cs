using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace IdleX.Packs
{
    internal interface IPackSource : IDisposable
    {
        byte[] Read(string relativePath);

        IEnumerable<string> List();
    }

    internal sealed class FolderSource : IPackSource
    {
        private readonly string _root;

        public FolderSource(string root)
        {
            _root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
        }

        public byte[] Read(string relativePath)
        {
            var full = Path.GetFullPath(Path.Combine(_root, relativePath));
            if (!full.StartsWith(_root, StringComparison.OrdinalIgnoreCase)) return null;
            return File.Exists(full) ? File.ReadAllBytes(full) : null;
        }

        public IEnumerable<string> List()
        {
            foreach (var file in Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories))
                yield return file.Substring(_root.Length).Replace('\\', '/');
        }

        public void Dispose() { }
    }

    internal sealed class ZipSource : IPackSource
    {
        private readonly ZipArchive _zip;
        private readonly string _prefix;
        private readonly Dictionary<string, ZipArchiveEntry> _entries = new Dictionary<string, ZipArchiveEntry>();

        public ZipSource(string file, string prefix)
        {
            _zip = ZipFile.OpenRead(file);
            _prefix = Normalize(prefix);
            foreach (var entry in _zip.Entries)
            {
                if (entry.FullName.EndsWith("/") || entry.FullName.EndsWith("\\")) continue;
                _entries[Normalize(entry.FullName)] = entry;
            }
        }

        public byte[] Read(string relativePath)
        {
            if (!_entries.TryGetValue(_prefix + Normalize(relativePath), out var entry)) return null;
            using (var stream = entry.Open())
            using (var ms = new MemoryStream())
            {
                stream.CopyTo(ms);
                return ms.ToArray();
            }
        }

        public IEnumerable<string> List()
        {
            foreach (var key in _entries.Keys)
                if (key.StartsWith(_prefix, StringComparison.Ordinal))
                    yield return key.Substring(_prefix.Length);
        }

        public void Dispose() => _zip.Dispose();

        internal static string Normalize(string path) =>
            path.Replace('\\', '/').TrimStart('/').ToLowerInvariant();
    }
}
