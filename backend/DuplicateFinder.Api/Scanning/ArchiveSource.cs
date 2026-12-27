using DuplicateFinder.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace DuplicateFinder.Api.Scanning;

public static class ArchiveSource
{
    public static async Task CollectAsync(ArchiveDb db, Scope scope, Inventory inventory, CancellationToken token)
    {
        if (scope.Archive == null) throw new IOException("No archive configured.");
        Scope.CheckLinks(scope.Archive);
        await foreach (var row in db.Documents.AsNoTracking().AsAsyncEnumerable().WithCancellation(token))
        {
            inventory.Observe();
            string path = row.Id.ToString();
            try
            {
                path = scope.StoredPath(row.StorageKey);
                var file = LocalSource.Inspect(path);
                if (file.Length != row.SizeBytes || file.LastWriteTimeUtc != row.StoredModifiedUtc.UtcDateTime
                    || row.Sha256.Length != 32) throw new IOException();
                inventory.Add(new(new("archive", row.OriginalName, path), path, row.SizeBytes,
                    row.StoredModifiedUtc.UtcTicks.ToString(), _ => throw new IOException(),
                    Convert.ToHexStringLower(row.Sha256)));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                inventory.Warn("archive", path, "Stored file missing or inconsistent with index.");
            }
        }
    }
}
