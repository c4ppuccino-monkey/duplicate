using DuplicateFinder.Api.Data;
using DuplicateFinder.Api.Matching;
using Microsoft.EntityFrameworkCore;

namespace DuplicateFinder.Api;

public static class Documents
{
    static readonly SemaphoreSlim Gate = new(1, 1);

    static object View(Document d, Scope scope) => new
    {
        d.Id, d.OriginalName, fullLocation = scope.StoredPath(d.StorageKey),
        d.SizeBytes, sha256 = Convert.ToHexStringLower(d.Sha256), d.CreatedUtc
    };

    public static async Task<IResult> List(ArchiveDb db, Scope scope, CancellationToken token,
        int page = 1, int pageSize = 25)
    {
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return Errors.Problem(400, "invalid_page", "Invalid page or page size.");
        if (scope.Archive == null) return Errors.Unavailable();
        var totalCount = await db.Documents.CountAsync(token);
        var rows = await db.Documents.AsNoTracking().OrderByDescending(d => d.CreatedUtc)
            .ThenByDescending(d => d.Id).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(token);
        return Results.Ok(new { items = rows.Select(d => View(d, scope)), page, pageSize, totalCount });
    }

    public static async Task<IResult> Add(HttpRequest request, ArchiveDb db, Scope scope,
        ILogger<ArchiveDb> log, CancellationToken token)
    {
        if (scope.Archive == null) return Errors.Unavailable();
        if (!request.HasFormContentType) return Errors.InvalidUpload();
        var form = await request.ReadFormAsync(token);
        if (form.Files.Count != 1 || form.Files[0].Name != "file") return Errors.InvalidUpload();
        var file = form.Files[0];
        var name = file.FileName.Replace('\\', '/').Split('/').Last();
        if (string.IsNullOrWhiteSpace(name) || name is "." or ".." || name.Length > 255
            || name.Any(char.IsControl)) return Errors.InvalidUpload();
        string? confirmed = form["confirmedSha256"].FirstOrDefault();
        if (form["confirmedSha256"].Count > 1 || (confirmed != null &&
            (confirmed.Length != 64 || !confirmed.All(char.IsAsciiHexDigit)))) return Errors.InvalidUpload();
        if (file.Length > scope.UploadLimit) return Errors.TooLarge();

        Scope.CheckLinks(scope.Archive);
        var id = Guid.NewGuid();
        var key = $"{id:N}.bin";
        var stage = Path.Combine(scope.Archive, $"{id:N}.tmp");
        bool staged = false;
        try
        {
            (long size, string hash) measured;
            await using (var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 65536, FileOptions.Asynchronous))
            {
                staged = true;
                await using var input = file.OpenReadStream();
                measured = await ContentHash.ReadAsync(input, scope.UploadLimit, token, output);
            }
            var (size, hash) = measured;
            if (confirmed != null && !hash.Equals(confirmed, StringComparison.OrdinalIgnoreCase))
                return Errors.Problem(409, "confirmation_mismatch", "Content changed. Select the file again.");
            byte[] digest = Convert.FromHexString(hash);
            await Gate.WaitAsync(token);
            try
            {
                var rows = await db.Documents.AsNoTracking()
                    .Where(d => d.SizeBytes == size && d.Sha256.SequenceEqual(digest)).ToListAsync(token);
                if (rows.Count > 0 && confirmed == null)
                    return Results.Problem(statusCode: 409, title: "This content already exists in the archive.",
                        extensions: new Dictionary<string, object?>
                        {
                            ["code"] = "duplicate_document", ["sha256"] = hash, ["sizeBytes"] = size,
                            ["matches"] = rows.Select(d => new { d.Id, d.OriginalName,
                                fullLocation = scope.StoredPath(d.StorageKey) }).ToArray()
                        });

                token.ThrowIfCancellationRequested();
                var path = scope.StoredPath(key);
                File.Move(stage, path, overwrite: false);
                staged = false;
                try
                {
                    var row = new Document
                    {
                        Id = id, OriginalName = name, StorageKey = key, SizeBytes = size,
                        Sha256 = digest, StoredModifiedUtc = File.GetLastWriteTimeUtc(path),
                        CreatedUtc = DateTimeOffset.UtcNow
                    };
                    db.Documents.Add(row);
                    await db.SaveChangesAsync(token);
                    return Results.Created("/api/documents", View(row, scope));
                }
                catch
                {
                    log.LogError("Reconcile published archive document {DocumentId}", id);
                    throw;
                }
            }
            finally { Gate.Release(); }
        }
        finally
        {
            if (staged) File.Delete(stage);
        }
    }
}
