using System.Collections.Concurrent;
using DuplicateFinder.Api.Data;
using DuplicateFinder.Api.Matching;

namespace DuplicateFinder.Api.Scanning;

public class LiveScans(ILogger<LiveScans> log)
{
    readonly ConcurrentDictionary<Guid, ScanProgress> active = new();

    public IResult Progress(Guid id) =>
        active.TryGetValue(id, out var progress) ? Results.Ok(progress) : Results.NoContent();

    public async Task<IResult> Run(Selection selection, Guid? id, Scope scope, ArchiveDb db,
        S3Source cloud, CancellationToken token)
    {
        var progress = new ScanProgress();
        if (id.HasValue && !active.TryAdd(id.Value, progress))
            return Errors.Problem(409, "scan_active", "Scan ID already in use.");
        try
        {
            return await Scans.Run(selection, scope, db, cloud, token, progress, log);
        }
        finally
        {
            if (id.HasValue) active.TryRemove(id.Value, out _);
        }
    }
}
