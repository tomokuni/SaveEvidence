using EsUtil.SaveEvidence.App.Core.Services;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="FolderImageListDiff"/> の差分計算を検証する。</summary>
public class FolderImageListDiffTests
{
    [Fact]
    internal void Create_同じ並びなら変更なしになる()
    {
        var files = new[] { @"C:\Folder\a.png", @"C:\Folder\b.png" };

        var diff = FolderImageListDiff.Create(files, files);

        Assert.False(diff.IsChanged);
        Assert.Empty(diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    internal void Create_追加削除と並び替えを区別する()
    {
        var previous = new[] { @"C:\Folder\a.png", @"C:\Folder\b.png" };
        var current = new[] { @"C:\Folder\c.png", @"C:\Folder\b.png", @"C:\Folder\a.png" };

        var diff = FolderImageListDiff.Create(previous, current);

        Assert.True(diff.IsChanged);
        Assert.Equal([@"C:\Folder\c.png"], diff.Added);
        Assert.Empty(diff.Removed);
    }

    [Fact]
    internal void Create_削除だけでも変更になる()
    {
        var previous = new[] { @"C:\Folder\a.png", @"C:\Folder\b.png" };
        var current = new[] { @"C:\Folder\a.png" };

        var diff = FolderImageListDiff.Create(previous, current);

        Assert.True(diff.IsChanged);
        Assert.Empty(diff.Added);
        Assert.Equal([@"C:\Folder\b.png"], diff.Removed);
    }
}
