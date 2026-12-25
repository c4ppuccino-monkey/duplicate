using DuplicateFinder.Api;
using DuplicateFinder.Api.Data;
using DuplicateFinder.Api.Matching;
using DuplicateFinder.Api.Scanning;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace DuplicateFinder.Tests;

public class ScanTests : IDisposable
{
    readonly DirectoryInfo root = Directory.CreateTempSubdirectory();

    [Fact]
    public async Task MixedScanReusesOnlyConsistentArchiveFiles()
    {
        var archive = root.CreateSubdirectory("archive");
        var local = root.CreateSubdirectory("local");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Archive:Root"] = archive.FullName, ["Scan:AllowedRoots:0"] = local.FullName
        }).Build();
        var scope = new Scope(config);
        using var cloud = new S3Source(config);
        await using var db = new ArchiveDb(new DbContextOptionsBuilder<ArchiveDb>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var id = Guid.NewGuid();
        var path = scope.StoredPath($"{id:N}.bin");
        await File.WriteAllTextAsync(path, "abc");
        await File.WriteAllTextAsync(Path.Combine(local.FullName, "renamed"), "abc");
        db.Documents.Add(new Document
        {
            Id = id, OriginalName = "one", StorageKey = $"{id:N}.bin", SizeBytes = 3,
            StoredModifiedUtc = File.GetLastWriteTimeUtc(path), CreatedUtc = DateTimeOffset.UtcNow,
            Sha256 = System.Security.Cryptography.SHA256.HashData("abc"u8)
        });
        await db.SaveChangesAsync();

        async Task<Snapshot> Scan()
        {
            var response = await Scans.Run(new(local.FullName, true), scope, db, cloud, default);
            return Assert.IsType<Snapshot>(((IValueHttpResult)response).Value);
        }
        var child = local.CreateSubdirectory("nested");
        var empty = child.CreateSubdirectory("empty");
        await File.WriteAllTextAsync(Path.Combine(child.FullName, "unique"), "longer");
        var mixed = await Scan();
        Assert.Contains(new LocationCount("local", local.FullName, 1, 2), mixed.Locations);
        Assert.Contains(new LocationCount("local", child.FullName, 1, 1), mixed.Locations);
        Assert.Contains(new LocationCount("local", empty.FullName, 0, 0), mixed.Locations);
        Assert.Contains(new LocationCount("archive", "Archive", 1, 1), mixed.Locations);
        Assert.Equal(mixed.Summary.InventoryCount, mixed.Locations.Sum(row => row.Direct));
        Assert.Equal(1, mixed.Summary.ReusedHashes);
        Assert.Equal(1, mixed.Summary.FreshHashes);
        Assert.Equal(3, Assert.Single(mixed.Groups).RedundantBytes);

        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-1));
        var stale = await Scan();
        Assert.Equal("partial", stale.Status);
        Assert.Empty(stale.Groups);
        Assert.Contains(new LocationCount("archive", "Archive", 0, 0), stale.Locations);
        Assert.Equal(stale.Summary.InventoryCount, stale.Locations.Sum(row => row.Direct));
        Assert.Equal(0, stale.Summary.ReusedHashes);
        Assert.Equal(path, Assert.Single(stale.Warnings).Location);

        var denied = await Scans.Run(new(local.FullName, true, new("unapproved")), scope, db, cloud, default);
        Assert.Equal(403, ((IStatusCodeHttpResult)denied).StatusCode);
    }

    [Fact]
    public async Task CompareFoldersHonorsRecursionAndRejectsOverlap()
    {
        var a = root.CreateSubdirectory("left");
        var b = root.CreateSubdirectory("right");
        var child = b.CreateSubdirectory("child");
        await File.WriteAllTextAsync(Path.Combine(a.FullName, "file"), "abc");
        await File.WriteAllTextAsync(Path.Combine(child.FullName, "renamed"), "abc");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Scan:AllowedRoots:0"] = root.FullName
        }).Build();
        using var cloud = new S3Source(config);
        var scope = new Scope(config);
        await using var db = new ArchiveDb(new DbContextOptionsBuilder<ArchiveDb>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        Task<IResult> Run(Selection s) => Scans.Run(s, scope, db, cloud, default);
        var both = new Selection(LocalRoots: [a.FullName, b.FullName], Compare: true);
        var report = Assert.IsType<Snapshot>(((IValueHttpResult)await Run(both)).Value);
        Assert.Equal(2, Assert.Single(report.Groups).CopyCount);
        Assert.Equal(2, report.Locations.Sum(row => row.Direct));
        var shallow = await Run(both with { Recursive = false });
        Assert.Empty(Assert.IsType<Snapshot>(((IValueHttpResult)shallow).Value).Groups);
        var overlap = await Run(both with { LocalRoots = [b.FullName, child.FullName] });
        Assert.Equal(400, ((IStatusCodeHttpResult)overlap).StatusCode);
        var single = await Run(both with { LocalRoots = [a.FullName] });
        Assert.Equal(400, ((IStatusCodeHttpResult)single).StatusCode);
    }

    [Fact]
    public async Task FailedSourceIsNeverClean()
    {
        var local = root.CreateSubdirectory("empty");
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Scan:AllowedRoots:0"] = local.FullName
        }).Build();
        using var cloud = new S3Source(config);
        var scope = new Scope(config);
        await using var db = new ArchiveDb(new DbContextOptionsBuilder<ArchiveDb>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var failed = await Scans.Run(new(IncludeArchive: true), scope, db, cloud, default);
        Assert.Equal(503, ((IStatusCodeHttpResult)failed).StatusCode);
        var partial = await Scans.Run(new(local.FullName, true), scope, db, cloud, default);
        Assert.Equal("partial", Assert.IsType<Snapshot>(((IValueHttpResult)partial).Value).Status);
    }

    public void Dispose() => root.Delete(true);
}
