using DuplicateFinder.Api.Matching;

namespace DuplicateFinder.Api.Scanning;

public sealed class LocationCounts
{
    readonly Dictionary<(string Source, string Location), LocationCount> rows = [];
    readonly string? localRoot;
    readonly string? s3Root;

    public LocationCounts(string? local, BucketSelection? s3, bool archive, IEnumerable<string> directories)
    {
        localRoot = local;
        foreach (var path in directories) Add("local", path);
        if (s3 != null)
        {
            s3Root = $"s3://{s3.Bucket}/{s3.Prefix}";
            Add("s3", s3Root);
        }
        if (archive) Add("archive", "Archive");
    }

    void Add(string source, string location) =>
        rows.TryAdd((source, location), new(source, location, 0, 0));

    public void Count(Copy copy)
    {
        switch (copy.Source)
        {
            case "local":
                var folder = Path.GetDirectoryName(copy.FullLocation)!;
                Increment("local", folder, true);
                while (folder != localRoot && Path.GetDirectoryName(folder) is string parent)
                {
                    Increment("local", parent, false);
                    folder = parent;
                }
                break;
            case "s3":
                // A selected prefix can end midway through a key component.
                var prefix = s3Root!;
                for (int i = prefix.Length; i < copy.FullLocation.Length; i++)
                {
                    if (copy.FullLocation[i] != '/') continue;
                    Increment("s3", prefix, false);
                    prefix = copy.FullLocation[..(i + 1)];
                }
                Increment("s3", prefix, true);
                break;
            case "archive":
                Increment("archive", "Archive", true);
                break;
        }
    }

    void Increment(string source, string location, bool direct)
    {
        var key = (source, location);
        rows.TryGetValue(key, out var row);
        rows[key] = new(source, location, (row?.Direct ?? 0) + (direct ? 1 : 0), (row?.Total ?? 0) + 1);
    }

    public LocationCount[] Results() => rows.Values.OrderBy(r => r.Source, StringComparer.Ordinal)
        .ThenBy(r => r.Location, StringComparer.Ordinal).ToArray();
}
