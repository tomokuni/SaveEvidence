using Aprillz.MewUI;
using Aprillz.MewUI.Rendering;
using EsUtil.Platform.Core.Imaging;
using Microsoft.Extensions.Logging;


namespace EsUtil.SaveEvidence.App.MewUI.Tests;

/// <summary>テストで共用するユーティリティ。</summary>
internal static class TestHelper
{
    /// <summary>バックエンドを登録済みかどうか。</summary>
    private static bool s_registered;

    /// <summary>テストの実行前にGDIバックエンドを登録する。</summary>
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Initialize() => _ = Factory;

    /// <summary>グラフィックスファクトリを取得する（初回にGDIバックエンドを登録する）。</summary>
    public static IGraphicsFactory Factory
    {
        get
        {
            if (!s_registered)
            {
                GdiBackend.Register();
                s_registered = true;
            }

            return Application.DefaultGraphicsFactory;
        }
    }

    /// <summary>指定サイズの画像を生成する（内容は単色）。</summary>
    /// <param name="width">幅（1 以上）。</param>
    /// <param name="height">高さ（1 以上）。</param>
    /// <returns>生成した画像。 所有権は呼び出し側。</returns>
    public static EsBitmap CreateBitmap(int width = 4, int height = 4)
    {
        return EsBitmap.Create(width, height, System.Drawing.Color.CornflowerBlue);
    }

    /// <summary>一時ファイルのパスを作る（ファイルは作成しない）。</summary>
    /// <param name="extension">拡張子（例: ".png"）。</param>
    /// <returns>一時ディレクトリ配下の一意なパス。</returns>
    public static string CreateTempPath(string extension)
        => Path.Combine(Path.GetTempPath(), $"saveevidence-test-{Guid.NewGuid():N}{extension}");
}

/// <summary>ログ出力を収集するテスト用 <see cref="ILogger"/> 実装。</summary>
/// <remarks>
/// LoggerMessage ソース生成コードの state 走査（Count・インデクサ・列挙・範囲外アクセス）を実行させつつ、<br/>
/// 整形済みのメッセージを収集して内容を検証できるようにする。
/// </remarks>
internal sealed class RecordingLogger : ILogger
{
    /// <summary>収集したログメッセージ。</summary>
    public List<string> Messages { get; } = [];

    /// <inheritdoc />
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc />
    public bool IsEnabled(LogLevel logLevel) => true;

    /// <inheritdoc />
    public void Log<TState>(
        LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        // LoggerMessage 生成コードが state を走査する経路を実行する（Count・インデクサ・列挙・範囲外）
        if (state is IReadOnlyList<KeyValuePair<string, object?>> list)
        {
            _ = list.Count;
            for (var i = 0; i < list.Count; i++)
            {
                _ = list[i];
            }

            try
            {
                // 範囲外アクセスは例外になる（生成コードの防御経路の確認）
                _ = list[list.Count];
            }
            catch (IndexOutOfRangeException)
            {
                // 期待どおり（範囲外は例外）
            }
        }

        Messages.Add(formatter(state, exception));
    }
}

