namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>設定保存の連続要求を短い間隔でまとめる遅延保存。</summary>
public sealed class SettingsSaveDebouncer : IDisposable
{
    /// <summary>既定の遅延時間。</summary>
    public static readonly TimeSpan DefaultDelay = TimeSpan.FromMilliseconds(250);

    private readonly Lock _lock = new();
    private readonly Action _save;
    private readonly TimeSpan _delay;
    private Timer? _timer;

    /// <summary>遅延保存を初期化する。</summary>
    /// <param name="save">遅延時間経過後に保存する処理。</param>
    /// <param name="delay">遅延時間。 負の場合は既定値を使う。</param>
    public SettingsSaveDebouncer(Action save, TimeSpan? delay = null)
    {
        ArgumentNullException.ThrowIfNull(save);
        _save = save;
        _delay = delay is { } value && value >= TimeSpan.Zero ? value : DefaultDelay;
    }

    /// <summary>保存要求を遅延キューへ入れる。 連続した要求は最後の要求だけ残す。</summary>
    public void Request()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = new Timer(
                static state =>
                {
                    var self = (SettingsSaveDebouncer)state!;
                    self.SaveFromTimer();
                },
                this,
                _delay,
                Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>保留中の遅延保存をキャンセルして直ちに保存する。</summary>
    public void SaveNow()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
        }

        _save();
    }

    /// <summary>保留中の遅延保存をキャンセルする。</summary>
    public void CancelPending()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    /// <summary>タイマーから保存処理を呼ぶ。</summary>
    private void SaveFromTimer()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
        }

        _save();
    }
}
