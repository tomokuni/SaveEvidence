using EsUtil.SaveEvidence.App.Core.Services;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="SettingsSaveDebouncer"/> の遅延保存を検証する。</summary>
public class SettingsSaveDebouncerTests
{
    /// <summary>連続した要求は最後の1回だけ保存する。</summary>
    [Fact]
    internal async Task Request_連続要求は1回だけ保存する()
    {
        var saveCount = 0;
        using var debouncer = new SettingsSaveDebouncer(
            () => Interlocked.Increment(ref saveCount),
            TimeSpan.FromMilliseconds(30));

        debouncer.Request();
        await Task.Delay(TimeSpan.FromMilliseconds(10), TestContext.Current.CancellationToken);
        debouncer.Request();

        await Task.Delay(TimeSpan.FromMilliseconds(80), TestContext.Current.CancellationToken);

        Assert.Equal(1, Volatile.Read(ref saveCount));
    }

    /// <summary>保留中の要求をキャンセルして直ちに保存する。</summary>
    [Fact]
    internal async Task SaveNow_保留中の要求をキャンセルして即時保存する()
    {
        var saveCount = 0;
        using var debouncer = new SettingsSaveDebouncer(
            () => Interlocked.Increment(ref saveCount),
            TimeSpan.FromMilliseconds(100));

        debouncer.Request();
        debouncer.SaveNow();
        await Task.Delay(TimeSpan.FromMilliseconds(150), TestContext.Current.CancellationToken);

        Assert.Equal(1, Volatile.Read(ref saveCount));
    }
}
