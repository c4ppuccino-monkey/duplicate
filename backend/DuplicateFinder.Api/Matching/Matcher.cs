namespace DuplicateFinder.Api.Matching;

public static class Matcher
{
    public static async Task<Snapshot> FindAsync(IEnumerable<Entry> inventory,
        CancellationToken token = default, List<Warning>? warnings = null, Action<Copy>? onAccepted = null,
        Func<Copy, int>? compareBy = null, Fingerprint? reference = null, ScanProgress? progress = null)
    {
        bool HasMatchCandidates(IEnumerable<Copy> copies)
        {
            if (reference != null) return true;
            if (compareBy == null) return copies.Skip(1).Any();
            return copies.Select(compareBy).Distinct().Skip(1).Any();
        }

        warnings ??= [];
        token.ThrowIfCancellationRequested();
        var accepted = new List<Entry>();
        foreach (var sightings in inventory.GroupBy(e => (e.Copy.Source, e.Identity)))
        {
            token.ThrowIfCancellationRequested();
            var first = sightings.First();
            if (sightings.Any(e => e.SizeBytes != first.SizeBytes || e.Version != first.Version
                || e.VerifiedArchiveHash != first.VerifiedArchiveHash))
            {
                warnings.Add(new(first.Copy.Source, first.Copy.FullLocation, "unstable",
                    "Conflicting metadata for this location."));
                continue;
            }
            accepted.Add(first);
            onAccepted?.Invoke(first.Copy);
        }

        int skipped = 0, fresh = 0, reused = 0;
        long streamed = 0, avoided = 0;
        var candidates = new List<IGrouping<long, Entry>>();
        var groups = new List<DuplicateGroup>();
        foreach (var bucket in accepted.GroupBy(e => e.SizeBytes))
        {
            token.ThrowIfCancellationRequested();
            if ((reference != null && bucket.Key != reference.SizeBytes) ||
                !HasMatchCandidates(bucket.Select(e => e.Copy)))
            {
                skipped += bucket.Count();
                avoided = checked(avoided + bucket.Key * bucket.Count());
                continue;
            }

            candidates.Add(bucket);
        }

        progress?.BeginMatching(accepted.Count - skipped);
        var timer = System.Diagnostics.Stopwatch.StartNew();
        foreach (var bucket in candidates)
        {
            var matches = new Dictionary<string, List<Copy>>();
            foreach (var entry in bucket)
            {
                token.ThrowIfCancellationRequested();
                string hash;
                if (entry.Copy.Source == "archive" && entry.VerifiedArchiveHash is string verified)
                {
                    hash = verified;
                    reused++;
                    avoided = checked(avoided + entry.SizeBytes);
                }
                else
                {
                    try
                    {
                        await using var stream = await entry.Open(token);
                        var read = await ContentHash.ReadAsync(stream, entry.SizeBytes, token,
                            onRead: n => { streamed = checked(streamed + n); progress?.Read(n); });
                        if (read.Size != entry.SizeBytes) throw new EndOfStreamException();
                        entry.VerifyAfterRead?.Invoke();
                        hash = read.Hash;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or TimeoutException)
                    {
                        token.ThrowIfCancellationRequested();
                        var failure = ScanFailure.Describe(ex);
                        warnings.Add(new(entry.Copy.Source, entry.Copy.FullLocation, failure.Code, failure.Message));
                        progress?.FinishedFile();
                        continue;
                    }
                    fresh++;
                }
                progress?.FinishedFile();
                if (reference != null && hash != reference.Sha256) continue;
                if (!matches.TryGetValue(hash, out var copies))
                    matches[hash] = copies = [];
                copies.Add(entry.Copy);
            }
            foreach (var (hash, copies) in matches)
                if (HasMatchCandidates(copies))
                    groups.Add(new(hash, bucket.Key, copies.OrderBy(c => c.Source, StringComparer.Ordinal)
                        .ThenBy(c => c.FullLocation, StringComparer.Ordinal).ToArray()));
        }

        token.ThrowIfCancellationRequested();
        int locations = groups.Sum(g => g.CopyCount);
        var summary = new Summary(accepted.Count, skipped, fresh, reused, groups.Count,
            locations, locations - groups.Count, groups.Sum(g => g.TotalGroupBytes),
            groups.Sum(g => g.RedundantBytes), streamed);
        return new(summary, groups.OrderByDescending(g => g.RedundantBytes)
            .ThenBy(g => g.Sha256, StringComparer.Ordinal).ToArray(), warnings)
        {
            InventoryBytes = accepted.Sum(e => e.SizeBytes),
            AvoidedBytes = avoided,
            MatchingMilliseconds = timer.Elapsed.TotalMilliseconds
        };
    }
}
