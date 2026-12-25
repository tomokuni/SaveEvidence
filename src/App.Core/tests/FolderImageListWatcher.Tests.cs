using EsUtil.SaveEvidence.App.Core.Services;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="FolderImageListWatcher"/> の実ファイル変更監視を検証する。</summary>
public class FolderImageListWatcherTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("SaveEvidenceWatcher").FullName;

    /// <inheritdoc />
    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // テスト終了時のファイル競合だけを無視する。
        }

        GC.SuppressFinalize(this);
    }

    [Fact]
    internal async Task Start_ファイルの追加と削除を差分通知する()
    {
        using var watcher = new FolderImageListWatcher();
        var source = new TaskCompletionSource<FolderImageListChangedEventArgs>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Changed += (_, e) =>
        {
            if (!source.Task.IsCompleted)
            {
                source.TrySetResult(e);
            }
        };

        watcher.Start(_folder, isSortAscending: true);
        var path = Path.Combine(_folder, "new.png");
        await File.WriteAllTextAsync(path, "image", TestContext.Current.CancellationToken);

        var added = await source.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.Single(added.Diff.Added);
        Assert.Equal(path, added.Diff.Added[0]);

        var removedSource = new TaskCompletionSource<FolderImageListChangedEventArgs>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        watcher.Changed += (_, e) => removedSource.TrySetResult(e);
        File.Delete(path);

        var removed = await removedSource.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(removed.Diff.Removed.Count > 0);
        Assert.Contains(removed.Diff.Removed, item => string.Equals(item, path, StringComparison.OrdinalIgnoreCase));
    }
}
