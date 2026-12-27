using DuplicateFinder.Api.Matching;

namespace DuplicateFinder.Api.Scanning;

public sealed class InventoryLimitException : Exception { }

public sealed class Inventory(int limit, ScanProgress? progress = null)
{
    public List<string> Directories { get; } = [];
    public List<Entry> Items { get; } = [];
    public List<Warning> Warnings { get; } = [];
    int observed;

    public void Add(Entry entry)
    {
        Items.Add(entry);
        progress?.DiscoveredFile();
    }

    public void Warn(string source, string location, Exception error)
    {
        var failure = ScanFailure.Describe(error);
        Warnings.Add(new(source, location, failure.Code, failure.Message));
    }

    public void Observe()
    {
        if (++observed > limit) throw new InventoryLimitException();
    }

    public void Warn(string source, string location, string reason = "Location unavailable or changed.")
        => Warnings.Add(new(source, location, "unavailable", reason));
}
