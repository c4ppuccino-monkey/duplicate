using System.Text;
using DuplicateFinder.Api.Matching;
using Xunit;

namespace DuplicateFinder.Tests;

public class MatchingTests
{
    const string Abc = "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad";
    readonly List<string> opens = [];

    Entry Item(string source, string name, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return new(new(source, name, name), name, bytes.Length, "1", token =>
        {
            opens.Add(name);
            return Task.FromResult<Stream>(new MemoryStream(bytes));
        });
    }

    [Fact]
    public async Task ReferenceFindsOneCopyAndSkipsUnrelatedSizeGroups()
    {
        Entry[] files = [Item("local", "a", "abc"), Item("s3", "b", "xyz"),
            Item("local", "c", "long"), Item("s3", "d", "long")];
        var result = await Matcher.FindAsync(files, reference: new(3, Abc));
        Assert.Equal("a", Assert.Single(Assert.Single(result.Groups).Copies).Name);
        Assert.Equal(0, result.Summary.RedundantBytes);
        Assert.Equal(["a", "b"], opens);
        Assert.Empty((await Matcher.FindAsync(files, reference: new(3, new string('0', 64)))).Groups);
    }

    [Fact]
    public async Task CompareRequiresSameDigestInSeparateSelections()
    {
        Entry[] files = [Item("local", "A1", "abc"), Item("local", "A2", "abc"),
            Item("local", "B1", "xyz"), Item("local", "A3", "long"), Item("local", "A4", "long")];
        var result = await Matcher.FindAsync(files, compareBy: copy => copy.Name[0]);
        Assert.Empty(result.Groups);
        Assert.Equal(["A1", "A2", "B1"], opens);
    }

    [Fact]
    public async Task CountersSeparateSkippedReusedAndFailedReads()
    {
        var progress = new ScanProgress();
        Entry[] entries = [
            Item("archive", "archived", "abc") with { VerifiedArchiveHash = Abc },
            Item("s3", "timeout", "abc") with { Open = _ => throw new TimeoutException() },
            Item("local", "good", "abc"), Item("local", "unique", "hello")
        ];
        var result = await Matcher.FindAsync(entries, progress: progress);
        Assert.Equal("partial", result.Status);
        Assert.Equal("timeout", Assert.Single(result.Warnings).Code);
        Assert.Equal(14, result.InventoryBytes);
        Assert.Equal(8, result.AvoidedBytes);
        Assert.Equal(3, progress.Candidates);
        Assert.Equal(3, progress.Processed);
        Assert.Equal(3, progress.BytesStreamed);
        Assert.Equal(2, Assert.Single(result.Groups).CopyCount);
    }

    [Fact]
    public async Task FiveFileExample()
    {
        Entry[] files = [
            Item("archive", "stored.bin", "abc") with { VerifiedArchiveHash = Abc },
            Item("local", "renamed.txt", "abc"), Item("s3", "copy.dat", "abc"),
            Item("local", "other.txt", "xyz"), Item("s3", "unique.dat", "hello")
        ];
        var result = await Matcher.FindAsync(files);
        Assert.Equal("complete", result.Status);
        Assert.Equal(new Summary(5, 1, 3, 1, 1, 3, 2, 9, 6, 9), result.Summary);
        var group = Assert.Single(result.Groups);
        Assert.Equal(Abc, group.Sha256);
        Assert.Equal(new[] { "stored.bin", "renamed.txt", "copy.dat" }, group.Copies.Select(c => c.Name));
        Assert.Equal(new[] { "renamed.txt", "copy.dat", "other.txt" }, opens);
        Assert.Empty((await Matcher.FindAsync(files.Where(e => e.Copy.Source == "local"))).Groups);
    }

    [Fact]
    public async Task UniqueSizesAreReconsideredAcrossSources()
    {
        var one = Item("local", "one", "abc");
        var two = Item("s3", "two", "abc");
        Assert.Empty((await Matcher.FindAsync([one, one])).Groups);
        Assert.Empty(opens);
        Assert.Single((await Matcher.FindAsync([two, one, one])).Groups);
        Assert.Equal(2, opens.Count);
    }

    [Fact]
    public async Task EmptyFilesAndConflicts()
    {
        var a = Item("local", "a", "");
        var b = Item("local", "b", "");
        var c = Item("local", "c", "");
        var result = await Matcher.FindAsync([a, b, b, c, c with { Version = "2" }]);
        Assert.Equal("partial", result.Status);
        Assert.Equal(2, Assert.Single(result.Groups).CopyCount);
        Assert.Equal(0, result.Summary.RedundantBytes);
        Assert.Equal("c", Assert.Single(result.Warnings).Location);
    }

    [Fact]
    public async Task ShortReadDoesNotSpoilOtherMatchesOrRetry()
    {
        var large = new string('a', 200000);
        var a = Item("local", "a", large);
        var b = Item("local", "b", large);
        var c = Item("local", "c", large);
        var result = await Matcher.FindAsync([a, b, c with { Open = Item("local", "c", "a").Open }]);
        Assert.Equal("partial", result.Status);
        Assert.Equal(2, Assert.Single(result.Groups).CopyCount);
        Assert.Equal(3, Assert.Single((await Matcher.FindAsync([a, b, c])).Groups).CopyCount);
    }

    [Fact]
    public async Task LargeCandidatesUseBoundedReadsAndOpenOnceEach()
    {
        const int length = 8 * 1024 * 1024 + 1;
        var streams = new List<SyntheticStream>();
        Task<Stream> Open(CancellationToken token)
        {
            var stream = new SyntheticStream(length);
            streams.Add(stream);
            return Task.FromResult<Stream>(stream);
        }
        var a = Item("local", "a", "") with { SizeBytes = length, Open = Open };
        var b = Item("s3", "b", "") with { SizeBytes = length, Open = Open };
        var result = await Matcher.FindAsync([a, b]);
        Assert.Single(result.Groups);
        Assert.Equal(2L * length, result.Summary.BytesStreamed);
        Assert.Equal(2, streams.Count);
        Assert.All(streams, s => Assert.False(s.CanRead));
    }

    sealed class SyntheticStream(int remaining) : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            token.ThrowIfCancellationRequested();
            Assert.InRange(buffer.Length, 1, 65536);
            int count = Math.Min(remaining, buffer.Length);
            buffer.Span[..count].Fill(42);
            remaining -= count;
            return ValueTask.FromResult(count);
        }
    }

    [Fact]
    public async Task CancellationDisposesStream()
    {
        using var cancel = new CancellationTokenSource();
        var stream = new MemoryStream();
        var item = Item("local", "a", "") with { Open = token =>
        {
            cancel.Cancel();
            return Task.FromResult<Stream>(stream);
        }};
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Matcher.FindAsync([item, Item("local", "b", "")], cancel.Token));
        Assert.False(stream.CanRead);
    }
}
