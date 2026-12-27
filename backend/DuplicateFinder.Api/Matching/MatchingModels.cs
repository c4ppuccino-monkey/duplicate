namespace DuplicateFinder.Api.Matching;

public record Fingerprint(long SizeBytes, string Sha256);

public record Copy(string Source, string Name, string FullLocation,
    string? Bucket = null, string? Key = null);

public record Entry(Copy Copy, string Identity, long SizeBytes, string Version,
    Func<CancellationToken, Task<Stream>> Open,
    string? VerifiedArchiveHash = null, Action? VerifyAfterRead = null);

public record Warning(string Source, string Location, string Code, string Message);

public record DuplicateGroup(string Sha256, long SizeBytes, Copy[] Copies)
{
    public int CopyCount => Copies.Length;
    public long TotalGroupBytes => checked(SizeBytes * CopyCount);
    public long RedundantBytes => checked(SizeBytes * (CopyCount - 1));
}

public record Summary(int InventoryCount, int SkippedUniqueSize, int FreshHashes,
    int ReusedHashes, int GroupCount, int MatchingLocations, int RedundantCopies,
    long TotalGroupBytes, long RedundantBytes, long BytesStreamed);

public record LocationCount(string Source, string Location, int Direct, int Total);

public record Snapshot(Summary Summary, DuplicateGroup[] Groups, List<Warning> Warnings)
{
    public long InventoryBytes { get; init; }
    public long AvoidedBytes { get; init; }
    public double MatchingMilliseconds { get; init; }
    public LocationCount[] Locations { get; init; } = [];
    public string Status => Warnings.Count == 0 ? "complete" : "partial";
}
