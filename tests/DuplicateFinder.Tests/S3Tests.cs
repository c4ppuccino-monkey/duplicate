using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using DuplicateFinder.Api.Matching;
using DuplicateFinder.Api.Scanning;
using Xunit;

namespace DuplicateFinder.Tests;

public class S3Tests
{
    sealed class Fake() : AmazonS3Client(new AnonymousAWSCredentials(), RegionEndpoint.USEast1)
    {
        public int Lists;
        public List<string> Reads = [];
        public bool Fail;
        public bool BrokenPage;
        public Exception? ListingFailure;

        public override Task<ListObjectsV2Response> ListObjectsV2Async(ListObjectsV2Request request,
            CancellationToken token = default)
        {
            Assert.Equal("demo-archive", request.BucketName);
            Assert.Equal("2026/", request.Prefix);
            if (ListingFailure != null) throw ListingFailure;
            Lists++;
            bool first = request.ContinuationToken == null;
            if (!first) Assert.Equal("next", request.ContinuationToken);
            return Task.FromResult(new ListObjectsV2Response
            {
                IsTruncated = first, NextContinuationToken = first && !BrokenPage ? "next" : null,
                S3Objects = first ? [
                    new() { Key = "2026/", Size = 0 },
                    new() { Key = "2026/copy.dat", Size = 3, ETag = "v1" },
                    new() { Key = "2026/unique.dat", Size = 5 },
                    new() { Key = "20260/not-selected", Size = 3 }
                ] : [new() { Key = "2026/x//nested", Size = 3, ETag = "v1" }]
            });
        }

        public override Task<GetObjectResponse> GetObjectAsync(GetObjectRequest request,
            CancellationToken token = default)
        {
            Reads.Add(request.Key);
            Assert.Equal("v1", request.EtagToMatch);
            if (Fail) throw new AmazonS3Exception("Precondition failed");
            return Task.FromResult(new GetObjectResponse
            {
                ResponseStream = new MemoryStream("abc"u8.ToArray()), ContentLength = 3, ETag = "v1"
            });
        }
    }

    [Fact]
    public async Task AcrossPagesOnlyCandidatesAreRead()
    {
        using var client = new Fake();
        var inventory = new Inventory(10);
        await S3Source.ListAsync(client, new("demo-archive", "2026/"), inventory, default);
        var counts = new LocationCounts(null, new("demo-archive", "2026/"), false, []);
        inventory.Items.Add(inventory.Items[0]); // repeated sighting across pages
        var result = await Matcher.FindAsync(inventory.Items, onAccepted: counts.Count);
        Assert.Equal([
            new LocationCount("s3", "s3://demo-archive/2026/", 2, 3),
            new LocationCount("s3", "s3://demo-archive/2026/x/", 0, 1),
            new LocationCount("s3", "s3://demo-archive/2026/x//", 1, 1)
        ], counts.Results());
        Assert.Equal(2, client.Lists);
        Assert.Equal(new[] { "2026/copy.dat", "2026/x//nested" }, client.Reads);
        Assert.Equal(3, result.Summary.InventoryCount);
        Assert.Equal(2, Assert.Single(result.Groups).CopyCount);
        client.Fail = true;
        var partial = await Matcher.FindAsync(inventory.Items);
        Assert.Equal("partial", partial.Status);
        Assert.Equal(2, partial.Warnings.Count);
        Assert.Empty(partial.Groups);
    }

    [Theory]
    [InlineData("")]
    [InlineData("bat")]
    public void BucketAndLiteralPrefixCountOnlySelectedObjects(string prefix)
    {
        var counts = new LocationCounts(null, new("demo", prefix), false, []);
        counts.Count(new("s3", "a", "s3://demo/batch/a", "demo", "batch/a"));
        counts.Count(new("s3", "batch.csv", "s3://demo/batch.csv", "demo", "batch.csv"));
        Assert.Equal([
            new LocationCount("s3", "s3://demo/" + prefix, 1, 2),
            new LocationCount("s3", "s3://demo/batch/", 1, 1)
        ], counts.Results());
    }

    [Fact]
    public async Task ListingFailuresAreSpecificAndPreserveCallerCancellation()
    {
        using var client = new Fake();
        async Task List(CancellationToken token = default) =>
            await S3Source.ListAsync(client, new("demo-archive", "2026/"), new Inventory(10), token);

        client.ListingFailure = new AmazonS3Exception("private", ErrorType.Sender,
            "AccessDenied", "request", System.Net.HttpStatusCode.Forbidden);
        var denied = await Assert.ThrowsAsync<ScanFailure>(() => List());
        Assert.Equal("access_denied", denied.Code);
        Assert.DoesNotContain("private", denied.Message);
        client.ListingFailure = new TaskCanceledException();
        Assert.Equal("timeout", (await Assert.ThrowsAsync<ScanFailure>(() => List())).Code);
        client.ListingFailure = new HttpRequestException();
        Assert.Equal("connection", (await Assert.ThrowsAsync<ScanFailure>(() => List())).Code);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => List(new CancellationToken(true)));
    }

    [Fact]
    public async Task ShallowPrefixExcludesNestedKeys()
    {
        using var client = new Fake();
        var inventory = new Inventory(10);
        await S3Source.ListAsync(client, new("demo-archive", "2026/"), inventory, default, recursive: false);
        Assert.Equal(["copy.dat", "unique.dat"], inventory.Items.Select(e => e.Copy.Name));
        Assert.Empty(client.Reads);
    }

    [Fact]
    public async Task TruncatedPageRequiresAnotherToken()
    {
        using var client = new Fake { BrokenPage = true };
        await Assert.ThrowsAsync<IOException>(() => S3Source.ListAsync(client,
            new("demo-archive", "2026/"), new Inventory(10), default));
    }

    [LiveBucketFact]
    public async Task OptionalDesignatedReadOnlyBucket()
    {
        var bucket = Environment.GetEnvironmentVariable("DUPS_TEST_BUCKET");
        if (string.IsNullOrWhiteSpace(bucket)) throw new InvalidOperationException();
        var region = Environment.GetEnvironmentVariable("DUPS_TEST_REGION")
            ?? throw new InvalidOperationException("Set DUPS_TEST_REGION.");
        using var client = new AmazonS3Client(RegionEndpoint.GetBySystemName(region));
        var inventory = new Inventory(100);
        await S3Source.ListAsync(client, new(bucket, "dups-test/"), inventory, default);
        var result = await Matcher.FindAsync(inventory.Items);
        Assert.Empty(result.Warnings);
        Assert.NotEmpty(result.Groups);
    }

    public sealed class LiveBucketFactAttribute : FactAttribute
    {
        public LiveBucketFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DUPS_TEST_BUCKET")))
                Skip = "No read-only test bucket designated.";
        }
    }
}
