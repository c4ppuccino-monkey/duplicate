using DuplicateFinder.Api.Data;
using DuplicateFinder.Api.Matching;
using Microsoft.AspNetCore.Http.Features;

namespace DuplicateFinder.Api.Scanning;

public record Selection(string? LocalRoot = null, bool IncludeArchive = false, BucketSelection? S3 = null,
    string[]? LocalRoots = null, BucketSelection[]? Buckets = null, bool Recursive = true,
    bool Compare = false, Fingerprint? Reference = null);

public static class Scans
{
    public static async Task<IResult> FingerprintFile(HttpContext context, CancellationToken token)
    {
        const long limit = 2L * 1024 * 1024 * 1024;
        var bodyLimit = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodyLimit is { IsReadOnly: false }) bodyLimit.MaxRequestBodySize = limit;
        if (context.Request.ContentType != "application/octet-stream") return Errors.InvalidUpload();
        var (size, hash) = await ContentHash.ReadAsync(context.Request.Body, limit, token);
        return Results.Ok(new Fingerprint(size, hash));
    }

    public static async Task<IResult> Run(Selection selection, Scope scope, ArchiveDb db,
        S3Source cloud, CancellationToken token, ScanProgress? progress = null, ILogger? log = null)
    {
        var reference = selection.Reference;
        if (reference != null && (selection.Compare || reference.SizeBytes < 0 ||
            reference.Sha256 is not { Length: 64 } || !reference.Sha256.All(char.IsAsciiHexDigitLower)))
            return Errors.Problem(400, "invalid_reference", "Invalid reference file or scan mode.");

        var buckets = (selection.Buckets ?? []).ToList();
        if (selection.S3 != null) buckets.Add(selection.S3);
        var roots = (selection.LocalRoots ?? []).ToList();
        if (selection.LocalRoot != null) roots.Add(selection.LocalRoot);
        int sources = roots.Count + buckets.Count + (selection.IncludeArchive ? 1 : 0);
        if (sources == 0) return Errors.Problem(400, "no_source", "Select at least one source.");
        if (selection.Compare && sources < 2)
            return Errors.Problem(400, "compare_sources", "Select at least two locations to compare.");

        var locals = new List<string>();
        foreach (var root in roots)
        {
            try
            {
                var local = Scope.Normalize(root);
                if (!scope.Roots.Any(r => Scope.Contains(r, local))) return Forbidden();
                Scope.CheckLinks(local);
                if (!Directory.Exists(local)) return Missing();
                if (locals.Any(r => Scope.Contains(r, local) || Scope.Contains(local, r))) return Overlap();
                locals.Add(local);
            }
            catch (ArgumentException) { return Errors.Problem(400, "invalid_path", "Invalid local path."); }
            catch (UnauthorizedAccessException) { return Forbidden(); }
            catch (IOException) { return Missing(); }
        }
        var prefixes = new List<BucketSelection>();
        foreach (var bucket in buckets)
        {
            if (string.IsNullOrWhiteSpace(bucket?.Bucket) ||
                !scope.Buckets.Contains(bucket.Bucket, StringComparer.Ordinal)) return Forbidden();
            if (prefixes.Any(p => p.Bucket == bucket.Bucket &&
                ((p.Prefix ?? "").StartsWith(bucket.Prefix ?? "", StringComparison.Ordinal) ||
                 (bucket.Prefix ?? "").StartsWith(p.Prefix ?? "", StringComparison.Ordinal)))) return Overlap();
            prefixes.Add(bucket);
        }

        var inventory = new Inventory(scope.EntryLimit, progress);
        var counts = new List<LocationCounts>();
        var sourceIds = new Dictionary<Copy, int>();
        int completed = 0;
        async Task Collect(string source, string location, Func<Task> action, BucketSelection? bucket = null)
        {
            token.ThrowIfCancellationRequested();
            int start = inventory.Items.Count;
            try
            {
                await action();
                completed++;
            }
            catch (InventoryLimitException) { throw; }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                or System.Data.Common.DbException or InvalidOperationException or TimeoutException)
            {
                token.ThrowIfCancellationRequested();
                inventory.Warn(source, location, ex);
            }
            for (int i = start; i < inventory.Items.Count; i++)
                sourceIds[inventory.Items[i].Copy] = counts.Count;
            counts.Add(new(source == "local" ? location : null, bucket, source == "archive", inventory.Directories));
            inventory.Directories.Clear();
        }

        try
        {
            foreach (var local in locals)
                await Collect("local", local, () =>
                {
                    LocalSource.Collect(local, inventory, token, selection.Recursive);
                    return Task.CompletedTask;
                });
            if (selection.IncludeArchive)
                await Collect("archive", scope.Archive ?? "archive",
                    () => ArchiveSource.CollectAsync(db, scope, inventory, token));
            foreach (var bucket in buckets)
                await Collect("s3", $"s3://{bucket.Bucket}/{bucket.Prefix}",
                    () => cloud.CollectAsync(bucket, inventory, token, selection.Recursive), bucket);
        }
        catch (InventoryLimitException)
        {
            return Errors.Problem(422, "inventory_limit", "Too many entries. Narrow the selection.");
        }
        void LogWarnings()
        {
            foreach (var warning in inventory.Warnings)
                log?.LogWarning("Scan {Source} {Code} at {Location}: {Reason}", warning.Source, warning.Code,
                    warning.Location.ReplaceLineEndings(" "), warning.Message);
        }
        if (completed == 0)
        {
            LogWarnings();
            var last = inventory.Warnings.Last();
            return Errors.Problem(503, last.Code, $"No source completed. {last.Source}: {last.Message}");
        }
        var result = await Matcher.FindAsync(inventory.Items, token, inventory.Warnings,
            copy => counts[sourceIds[copy]].Count(copy), selection.Compare ? copy => sourceIds[copy] : null, reference, progress);
        LogWarnings();
        return Results.Ok(result with { Locations = counts.SelectMany(c => c.Results()).ToArray() });
    }

    static IResult Overlap() => Errors.Problem(400, "overlap", "Choose separate folders or S3 prefixes that do not overlap.");
    static IResult Forbidden() => Errors.Problem(403, "scope_denied", "Selection outside allowed scope.");
    static IResult Missing() => Errors.Problem(404, "missing_root", "Local directory unavailable.");
}
