namespace DuplicateFinder.Api.Matching;

// One scan writes counters. Polls read only numbers, never filenames or credentials.
public sealed class ScanProgress
{
    int discovered, candidates = -1, processed;
    long streamed;
    public int Discovered => Volatile.Read(ref discovered);
    public int Candidates => Volatile.Read(ref candidates);
    public int Processed => Volatile.Read(ref processed);
    public long BytesStreamed => Interlocked.Read(ref streamed);

    public void DiscoveredFile() => Interlocked.Increment(ref discovered);
    public void BeginMatching(int count) => Volatile.Write(ref candidates, count);
    public void Read(int bytes) => Interlocked.Add(ref streamed, bytes);
    public void FinishedFile() => Interlocked.Increment(ref processed);
}

public sealed class ScanFailure(string code, string message, Exception? inner = null)
    : IOException(message, inner)
{
    public string Code { get; } = code;

    public static ScanFailure Describe(Exception error) => error switch
    {
        ScanFailure failure => failure,
        UnauthorizedAccessException => new("access_denied", "Permission denied. Check read access."),
        TimeoutException => new("timeout", "The operation timed out. Try again."),
        FileNotFoundException or DirectoryNotFoundException => new("missing", "Location no longer exists."),
        EndOfStreamException or ContentTooLongException => new("changed", "File size changed or the stream ended early."),
        _ => new("unavailable", "Location unavailable, unreadable or changed.")
    };
}
