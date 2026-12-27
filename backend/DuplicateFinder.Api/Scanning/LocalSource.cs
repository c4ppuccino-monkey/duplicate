using System.Runtime.InteropServices;
using DuplicateFinder.Api.Matching;

namespace DuplicateFinder.Api.Scanning;

public static class LocalSource
{
    public static void Collect(string root, Inventory inventory, CancellationToken token, bool recursive = true)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.TryPop(out var directory))
        {
            token.ThrowIfCancellationRequested();
            try
            {
                Scope.CheckLinks(directory);
                inventory.Directories.Add(directory);
                foreach (var path in Directory.EnumerateFileSystemEntries(directory))
                {
                    token.ThrowIfCancellationRequested();
                    inventory.Observe();
                    try
                    {
                        var attributes = File.GetAttributes(path);
                        if ((attributes & (FileAttributes.ReparsePoint | FileAttributes.Device)) != 0)
                            inventory.Warn("local", path, "Link or device skipped.");
                        else if (attributes.HasFlag(FileAttributes.Directory))
                        {
                            if (recursive) pending.Push(path);
                        }
                        else
                            inventory.Add(Describe(path));
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        inventory.Warn("local", path, ex);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (directory == root) throw;
                inventory.Warn("local", directory, ex);
            }
        }
    }

    static Entry Describe(string path)
    {
        var info = Inspect(path);
        var size = info.Length;
        var modified = info.LastWriteTimeUtc;
        void Verify()
        {
            var current = Inspect(path);
            if (current.Length != size || current.LastWriteTimeUtc != modified)
                throw new IOException("Changed during scan.");
        }
        Task<Stream> Open(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Verify();
            return Task.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan));
        }
        string identity = OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
        return new(new("local", info.Name, path), identity, size, modified.Ticks.ToString(),
            Open, VerifyAfterRead: Verify);
    }

    public static FileInfo Inspect(string path)
    {
        Scope.CheckLinks(path);
        if (OperatingSystem.IsLinux())
        {
            // AT_FDCWD, AT_SYMLINK_NOFOLLOW, STATX_TYPE. Exclude pipes and sockets before opening.
            if (statx(-100, path, 0x100, 1, out var result) != 0 || (result.Mode & 0xf000) != 0x8000)
                throw new IOException("Not a regular file.");
        }
        else if (!OperatingSystem.IsWindows())
            throw new IOException("Unsupported file type checks.");
        var file = new FileInfo(path);
        if (!file.Exists || file.Attributes.HasFlag(FileAttributes.Device))
            throw new IOException("Missing or special file.");
        return file;
    }

    [StructLayout(LayoutKind.Explicit, Size = 256)]
    struct Statx
    {
        [FieldOffset(28)] public ushort Mode;
    }

    [DllImport("libc", CharSet = CharSet.Ansi)]
    static extern int statx(int directory, string path, int flags, uint mask, out Statx result);
}
