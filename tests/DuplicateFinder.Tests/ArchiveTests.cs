using DuplicateFinder.Api;
using DuplicateFinder.Api.Data;
using DuplicateFinder.Api.Matching;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DuplicateFinder.Tests;

public class ArchiveTests : IDisposable
{
    readonly DirectoryInfo root = Directory.CreateTempSubdirectory();
    readonly string database = Guid.NewGuid().ToString();
    readonly Scope scope;

    public ArchiveTests()
    {
        scope = new Scope(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Archive:Root"] = root.FullName }).Build());
    }

    ArchiveDb Database(bool fail = false)
    {
        var options = new DbContextOptionsBuilder<ArchiveDb>().UseInMemoryDatabase(database);
        if (fail) options.AddInterceptors(new FailSave());
        return new ArchiveDb(options.Options);
    }

    sealed class FailSave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData data, InterceptionResult<int> result, CancellationToken token = default)
            => throw new InvalidOperationException("Injected save failure");
    }

    async Task<int?> Upload(string name, string? confirmed = null, bool fail = false)
    {
        await using var db = Database(fail);
        var request = new DefaultHttpContext().Request;
        request.ContentType = "multipart/form-data; boundary=test";
        var fields = new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>();
        if (confirmed != null) fields["confirmedSha256"] = confirmed;
        using var input = new MemoryStream("abc"u8.ToArray());
        request.Form = new FormCollection(fields, new FormFileCollection
            { new FormFile(input, 0, input.Length, "file", name) });
        var response = await Documents.Add(request, db, scope, NullLogger<ArchiveDb>.Instance, default);
        return ((IStatusCodeHttpResult)response).StatusCode;
    }

    [Fact]
    public async Task WarningAndStaleConfirmationLeaveFirstCopyAlone()
    {
        Assert.Equal(201, await Upload("one"));
        var original = Assert.Single(root.GetFiles());
        Assert.Equal(409, await Upload("two"));
        Assert.Equal(409, await Upload("two", new string('0', 64)));
        Assert.Single(root.GetFiles());
        await using var db = Database();
        var row = Assert.Single(await db.Documents.ToListAsync());
        Assert.Equal(201, await Upload("two", Convert.ToHexStringLower(row.Sha256)));
        Assert.Equal(2, root.GetFiles().Length);
        Assert.Equal(2, await db.Documents.CountAsync());
        Assert.Equal("abc", await File.ReadAllTextAsync(original.FullName));
    }

    [Fact]
    public async Task ConcurrentFirstUploadsPublishOnce()
    {
        var codes = await Task.WhenAll(Upload("a"), Upload("b"));
        Assert.Equal(new int?[] { 201, 409 }, codes.Order());
        Assert.Single(root.GetFiles());
    }

    [Fact]
    public async Task PublishedCopySurvivesSaveFailure()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Upload("a", fail: true));
        Assert.Equal("abc", await File.ReadAllTextAsync(Assert.Single(root.GetFiles("*.bin")).FullName));
        await using var db = Database();
        Assert.Empty(db.Documents);
    }

    [Fact]
    public async Task BrokenStagingDirectoryDoesNotPublish()
    {
        root.Delete();
        await Assert.ThrowsAnyAsync<IOException>(() => Upload("a"));
        await using var db = Database();
        Assert.Empty(db.Documents);
    }

    public void Dispose()
    {
        if (Directory.Exists(root.FullName)) Directory.Delete(root.FullName, true);
    }
}
