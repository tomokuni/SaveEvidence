using EsUtil.Platform.Core;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>保存フォルダーの画像一覧変更を監視し、差分だけを通知する。</summary>
/// <remarks>
/// ファイルシステムイベントは連続するため、短い間隔へまとめてから一覧を再列挙する。<br/>
/// 並び（昇順・降順）も監視対象へ含め、実際の一覧が変わった場合だけ通知する。
/// </remarks>
public sealed class FolderImageListWatcher : IDisposable
{
    /// <summary>連続イベントをまとめる待機時間。</summary>
    private static readonly TimeSpan s_debounceInterval = TimeSpan.FromMilliseconds(200);

    private readonly Lock _lock = new();
    private FileSystemWatcher? _watcher;
    private CancellationTokenSource? _debounceCts;
    private IReadOnlyList<string> _snapshot = [];
    private string? _folderPath;
    private bool _isSortAscending;
    private bool _disposed;

    /// <summary>監視中のフォルダー。</summary>
    public string? FolderPath
    {
        get { lock (_lock) return _folderPath; }
    }

    /// <summary>監視中の並び。</summary>
    public bool IsSortAscending
    {
        get { lock (_lock) return _isSortAscending; }
    }

    /// <summary>監視中の一覧スナップショット。</summary>
    public IReadOnlyList<string> Snapshot
    {
        get { lock (_lock) return _snapshot; }
    }

    /// <summary>一覧に実差分が発生したときに通知する。</summary>
    public event EventHandler<FolderImageListChangedEventArgs>? Changed;

    /// <summary>UI側で再列挙した一覧を監視スナップショットへ同期する。</summary>
    /// <param name="files">UI側が現在保持している一覧。</param>
    public void UpdateSnapshot(IReadOnlyList<string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _snapshot = files;
        }
    }

    /// <summary>フォルダーと並びを監視対象へ設定する。</summary>
    public void Start(string? folderPath, bool isSortAscending)
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (string.Equals(_folderPath, folderPath, StringComparison.OrdinalIgnoreCase)
                && _isSortAscending == isSortAscending
                && _watcher is not null)
            {
                return;
            }

            StopCore();
            _folderPath = folderPath;
            _isSortAscending = isSortAscending;
            _snapshot = FolderImageListReader.Read(folderPath, isSortAscending);
        }

        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return;
        }

        try
        {
            lock (_lock)
            {
                if (_disposed)
                {
                    return;
                }

                var watcher = new FileSystemWatcher(folderPath)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName
                        | NotifyFilters.LastWrite | NotifyFilters.Size,
                };
                watcher.Created += OnChanged;
                watcher.Changed += OnChanged;
                watcher.Deleted += OnChanged;
                watcher.Renamed += OnRenamed;
                watcher.EnableRaisingEvents = true;
                _watcher = watcher;
            }
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // このフォルダーで監視を開始できない環境では監視だけを止め、手動更新・ページ再読み込みは継続する（記録はホストが行う）
            lock (_lock)
            {
                StopCore();
            }
        }
    }

    /// <summary>監視を停止する。</summary>
    public void Stop()
    {
        lock (_lock)
        {
            StopCore();
        }
    }

    /// <summary>監視と保留中の再列挙を破棄する。</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopCore();
        }
        GC.SuppressFinalize(this);
    }

    /// <summary>監視対象の追加・変更・削除イベントを再列挙へまとめる。</summary>
    private void OnChanged(object sender, FileSystemEventArgs e) => QueueScan();

    /// <summary>名前変更イベントを再列挙へまとめる。</summary>
    private void OnRenamed(object sender, RenamedEventArgs e) => QueueScan();

    /// <summary>連続したイベントを短い間隔へまとめる。</summary>
    private void QueueScan()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _debounceCts?.Cancel();
            _debounceCts?.Dispose();
            _debounceCts = new CancellationTokenSource();
            var token = _debounceCts.Token;
            _ = ScanAsync(token);
        }
    }

    /// <summary>保留イベントの後に一覧を再列挙し、実差分だけ通知する。</summary>
    private async Task ScanAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(s_debounceInterval, cancellationToken).ConfigureAwait(false);

            string? folderPath;
            bool isSortAscending;
            lock (_lock)
            {
                folderPath = _folderPath;
                isSortAscending = _isSortAscending;
            }

            var current = FolderImageListReader.Read(folderPath, isSortAscending);
            FolderImageListDiff diff;
            lock (_lock)
            {
                if (_disposed)
                {
                    return;
                }

                diff = FolderImageListDiff.Create(_snapshot, current);
                if (!diff.IsChanged)
                {
                    return;
                }

                _snapshot = current;
            }

            Changed?.Invoke(this, new FolderImageListChangedEventArgs(diff));
        }
        catch (OperationCanceledException)
        {
            // 後続のファイルシステムイベントにまとめられたため記録しない。
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // 再列挙だけが失敗した場合は次のイベントに任せる。
        }
    }

    /// <summary>ロック内で監視と保留再列挙を停止する。</summary>
    private void StopCore()
    {
        _debounceCts?.Cancel();
        _debounceCts?.Dispose();
        _debounceCts = null;

        if (_watcher is null)
        {
            _folderPath = null;
            _snapshot = [];
            return;
        }

        _watcher.EnableRaisingEvents = false;
        _watcher.Created -= OnChanged;
        _watcher.Changed -= OnChanged;
        _watcher.Deleted -= OnChanged;
        _watcher.Renamed -= OnRenamed;
        _watcher.Dispose();
        _watcher = null;
        _folderPath = null;
        _snapshot = [];
    }
}
