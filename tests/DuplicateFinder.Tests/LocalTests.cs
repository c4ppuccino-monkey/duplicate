using DuplicateFinder.Api;
using DuplicateFinder.Api.Matching;
using DuplicateFinder.Api.Scanning;
using Xunit;

namespace DuplicateFinder.Tests;

public class LocalTests : IDisposable
{
    readonly DirectoryInfo root = Directory.CreateTempSubdirectory();

    [Fact]
    public async Task RecursesWithoutFollowingLinksOrModifyingFiles()
    {
        var child = root.CreateSubdirectory("nested");
        string first = Path.Combine(root.FullName, "a");
        string second = Path.Combine(child.FullName, "renamed");
        File.WriteAllText(first, "abc");
        File.WriteAllText(second, "abc");
        if (OperatingSystem.IsLinux()) Directory.CreateSymbolicLink(Path.Combine(child.FullName, "cycle"), root.FullName);
        var paths = new[] { first, second };
        var before = paths.Select(File.GetLastWriteTimeUtc).ToArray();
        var inventory = new Inventory(10);
        LocalSource.Collect(root.FullName, inventory, default);
        var result = await Matcher.FindAsync(inventory.Items, default, inventory.Warnings);
        Assert.Equal(paths, Assert.Single(result.Groups).Copies.Select(c => c.FullLocation));
        if (OperatingSystem.IsLinux()) Assert.Equal("partial", result.Status);
        Assert.Equal(before, paths.Select(File.GetLastWriteTimeUtc));
        Assert.All(paths, path => Assert.Equal("abc", File.ReadAllText(path)));
        Assert.Throws<InventoryLimitException>(() => LocalSource.Collect(root.FullName, new Inventory(1), default));
    }

    [Fact]
    public async Task ChangedCandidateIsDiscarded()
    {
        var path = Path.Combine(root.FullName, "a");
        File.WriteAllText(path, "abc");
        File.WriteAllText(Path.Combine(root.FullName, "b"), "abc");
        var inventory = new Inventory(10);
        LocalSource.Collect(root.FullName, inventory, default);
        File.WriteAllText(path, "changed");
        var result = await Matcher.FindAsync(inventory.Items);
        Assert.Equal("partial", result.Status);
        Assert.Empty(result.Groups);
        Assert.Equal(path, Assert.Single(result.Warnings).Location);
    }

    [Fact]
    public void ScopeUsesWholeComponents()
    {
        Assert.False(Scope.Contains(root.FullName, root.FullName + "-other"));
        Assert.Throws<ArgumentException>(() => Scope.Normalize(Path.Combine(root.FullName, "..", "other")));
    }

    public void Dispose() => root.Delete(true);
}
