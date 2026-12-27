namespace DuplicateFinder.Api;

// Require existing, trusted directories. Never create a scan root.
public sealed class Scope
{
    public string? Archive { get; }
    public string[] Roots { get; }
    public string[] Buckets { get; }
    public long UploadLimit { get; }
    public int EntryLimit { get; }

    public Scope(IConfiguration config)
    {
        UploadLimit = config.GetValue<long>("Limits:UploadBytes", 104857600);
        EntryLimit = config.GetValue<int>("Limits:ScanEntries", 50000);
        if (UploadLimit < 0 || UploadLimit > long.MaxValue - 65536 || EntryLimit < 1)
            throw new InvalidOperationException("Invalid limits.");
        Roots = (config.GetSection("Scan:AllowedRoots").Get<string[]>() ?? []).Select(Root).ToArray();
        Buckets = config.GetSection("Scan:AllowedBuckets").Get<string[]>() ?? [];
        if (!string.IsNullOrEmpty(config["Archive:Root"]))
        {
            Archive = Root(config["Archive:Root"]!);
            if (Roots.Any(r => Contains(r, Archive) || Contains(Archive, r)))
                throw new InvalidOperationException("Archive and scan roots must be disjoint.");
        }
    }

    public static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)
            || path.StartsWith(@"\\") || path.StartsWith("//") || path.Any(char.IsControl)
            || path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Contains("..")
            || (OperatingSystem.IsWindows() && path.Split('\\', '/').Skip(1)
                .Any(part => part.EndsWith(' ') || part.EndsWith('.')))
            || (OperatingSystem.IsWindows() && (path[2..].Contains(':') ||
                new DriveInfo(Path.GetPathRoot(path)!).DriveType == DriveType.Network)))
            throw new ArgumentException("An absolute local directory is required.");
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (full == Path.GetPathRoot(full)) throw new ArgumentException("Root volumes are disallowed.");
        return full;
    }

    static string Root(string path)
    {
        string root = Normalize(path);
        CheckLinks(root);
        if (!Directory.Exists(root)) throw new ArgumentException("Configured directory is unavailable.");
        return root;
    }

    public static void CheckLinks(string path)
    {
        for (string? current = path; current != null; current = Path.GetDirectoryName(current))
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new UnauthorizedAccessException("Links are disallowed.");
    }

    public static bool Contains(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return !Path.IsPathRooted(relative) && relative != ".."
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    public string StoredPath(string key)
    {
        if (Archive == null || !key.EndsWith(".bin", StringComparison.Ordinal)
            || !Guid.TryParseExact(key[..^4], "N", out _))
            throw new IOException("Invalid managed location.");
        return Path.Combine(Archive, key);
    }
}
