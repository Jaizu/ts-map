using System.IO;
using TsMap.Helpers.Logger;

namespace TsMap.FileSystem.Folder
{
    /// <summary>
    /// A mod mounted from a plain folder (how Steam Workshop mods with loose files are mounted, e.g.
    /// workshop/content/227300/&lt;id&gt;/universal). Files override earlier archives, like zip mods.
    /// </summary>
    public class DirectoryArchiveFile : ArchiveFile
    {
        public DirectoryArchiveFile(string path) : base(path) { }

        public override bool Parse()
        {
            if (!Directory.Exists(_path))
            {
                Logger.Instance.Error($"Could not find directory {_path}");
                return false;
            }

            var root = Path.GetFullPath(_path).TrimEnd('\\', '/');
            var count = 0;
            foreach (var dir in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories))
            {
                AddDirectory(Relative(root, dir));
                count++;
            }
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                var name = Relative(root, file);
                var entry = new DirectoryEntry(this, file) { Hash = CityHash.CityHash64(name), Size = (uint)new FileInfo(file).Length };
                entry.CompressedSize = entry.GetSize();
                var parent = GetOrCreateDirectory(ParentOf(name));
                if (UberFileSystem.Instance.Files.ContainsKey(entry.GetHash()))
                {
                    UberFileSystem.Instance.Files[entry.GetHash()] = new UberFile(entry);
                }
                else
                {
                    parent.AddSubFileName(Path.GetFileName(name));
                    UberFileSystem.Instance.Files.Add(entry.GetHash(), new UberFile(entry));
                }
                count++;
            }
            Logger.Instance.Info($"Mounted folder '{_path}' with {count} entries");
            return true;
        }

        private static string Relative(string root, string path) =>
            path.Substring(root.Length).TrimStart('\\', '/').Replace('\\', '/');

        private static string ParentOf(string name)
        {
            var i = name.LastIndexOf('/');
            return i < 0 ? "" : name.Substring(0, i);
        }

        private static UberDirectory GetOrCreateDirectory(string name)
        {
            var hash = CityHash.CityHash64(name);
            if (!UberFileSystem.Instance.Directories.TryGetValue(hash, out var dir))
            {
                dir = new UberDirectory();
                UberFileSystem.Instance.Directories.Add(hash, dir);
            }
            return dir;
        }

        private static void AddDirectory(string name)
        {
            var existed = UberFileSystem.Instance.Directories.ContainsKey(CityHash.CityHash64(name));
            GetOrCreateDirectory(name);
            if (!existed && name.Length > 0) GetOrCreateDirectory(ParentOf(name)).AddSubDirName(Path.GetFileName(name));
        }
    }

    public class DirectoryEntry : Entry
    {
        private readonly string _file;

        public DirectoryEntry(DirectoryArchiveFile archive, string file) : base(archive)
        {
            _file = file;
        }

        public override byte[] Read() => File.ReadAllBytes(_file);

        protected override byte[] Inflate(byte[] buff) => buff;

        public override bool IsCompressed() => false;

        public override bool IsDirectory() => false;
    }
}
