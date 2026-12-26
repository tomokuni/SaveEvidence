using EsUtil.SaveEvidence.App.Core.Services;
using System.Globalization;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="AppIdentity"/> の仕様テスト（名前・識別子・保存先の共通定義）。</summary>
/// <remarks>
/// 4 つの UI 版が同じ値を使うため、値そのものを固定する<br/>
/// （UI 版ごとに文字列を書くと、設定・ログ・タスク バーのグループ分けがずれる）。
/// </remarks>
public class AppIdentityTests
{
    [Fact]
    internal void 製品名_は4つのUI版で共通()
        => Assert.Equal("SaveEvidence", AppIdentity.ProductName);

    [Fact]
    internal void タスクバーの識別子_は逆ドメイン形式()
    {
        Assert.Equal("EsUtil.SaveEvidence", AppIdentity.AppUserModelId);
        Assert.Contains('.', AppIdentity.AppUserModelId);
        Assert.DoesNotContain(' ', AppIdentity.AppUserModelId);
    }

    [Fact]
    internal void アイコン_は共有のFluentアイコン()
        => Assert.Equal("ic_fluent_scan_table_24_regular.svg", AppIdentity.IconFileName);

    [Fact]
    internal void ネイティブアイコン資源_は共有のICOを埋め込む()
    {
        var root = FindRepositoryRoot();
        var iconPath = Path.Combine(root, "src", "App.Core", "src", "Icons", "SaveEvidence.ico");

        Assert.True(File.Exists(iconPath), $"共有アイコンがありません: {iconPath}");

        var iconBytes = File.ReadAllBytes(iconPath);
        Assert.True(iconBytes.Length >= 6, "ICO のヘッダーが短すぎます。");
        Assert.Equal(0, iconBytes[0]);
        Assert.Equal(0, iconBytes[1]);
        Assert.Equal(1, iconBytes[2]);
        Assert.Equal(0, iconBytes[3]);
        var count = BitConverter.ToUInt16(iconBytes, 4);
        Assert.Equal(7, count);

        for (var i = 0; i < count; i++)
        {
            var entryOffset = 6 + (i * 16);
            var payloadOffset = BitConverter.ToInt32(iconBytes, entryOffset + 12);
            Assert.True(payloadOffset >= 6 + (count * 16), "ICO の画像データの位置がヘッダーへ重なっています。");
            Assert.True(payloadOffset + 4 <= iconBytes.Length, "ICO の画像ヘッダーがファイルの外です。");
            Assert.Equal(40, BitConverter.ToInt32(iconBytes, payloadOffset));
        }

        var uiProjects = new[]
        {
            "App.AvaloniaUI",
            "App.MewUI",
            "App.WinForms",
            "App.WinUI3",
        };
        foreach (var uiProject in uiProjects)
        {
            var projectPath = Path.Combine(root, "src", uiProject, "src", uiProject + ".csproj");
            var project = File.ReadAllText(projectPath, System.Text.Encoding.UTF8);
            Assert.Contains("<OutputType>WinExe</OutputType>", project, StringComparison.Ordinal);
        }

        var targets = File.ReadAllText(
            Path.Combine(root, "Directory.Build.targets"),
            System.Text.Encoding.UTF8);

        Assert.Contains("<ApplicationIcon", targets, StringComparison.Ordinal);
        Assert.Contains("SaveEvidence.ico", targets, StringComparison.Ordinal);
        Assert.Contains("OutputType", targets, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "SaveEvidence.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("リポジトリのルートが見つかりません。");
    }

    [Fact]
    internal void 保存先_はLOCALAPPDATA配下の製品フォルダ()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        Assert.Equal(Path.Combine(localAppData, AppIdentity.ProductName), AppIdentity.LocalAppDataFolder);
        Assert.Equal(Path.Combine(AppIdentity.LocalAppDataFolder, "settings.json"), AppIdentity.SettingsFilePath);
        Assert.Equal(Path.Combine(AppIdentity.LocalAppDataFolder, "logs"), AppIdentity.LogsFolder);
    }

    /// <summary>ログ ファイル名が <c>&lt;アセンブリ名&gt;.&lt;yyyyMMdd&gt;.log</c> になることを検証する。</summary>
    /// <remarks>
    /// Serilog は拡張子の直前に日付を挿入するため、基点の名前は <c>&lt;アセンブリ名&gt;..log</c>（`.` が 2 つ）である。<br/>
    /// 基点の綴りを変えると実際のファイル名が <c>SaveEvidence.WinForms20261109.log</c> のように
    /// 区切り無しへ変わるため、日付を挿入した結果の形を固定する（実測 2026-11-09）。<br/>
    /// 規則の所有者は <c>.github/命名規約.md</c>「ファイル」と <c>.github/ログ規約.md</c> §1.1。
    /// </remarks>
    [Fact]
    internal void ログファイル名_はアセンブリ名と日付をドットで区切る()
    {
        var path = AppIdentity.GetLogFilePath("SaveEvidence.WinForms");

        Assert.Equal(AppIdentity.LogsFolder, Path.GetDirectoryName(path));
        Assert.Equal("SaveEvidence.WinForms..log", Path.GetFileName(path));

        // Serilog は拡張子の直前に日付を挿入する（基点の末尾の `.` が日付との区切りになる）
        var stem = Path.GetFileNameWithoutExtension(path);
        var actual = stem + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + Path.GetExtension(path);

        Assert.Matches(@"^SaveEvidence\.WinForms\.\d{8}\.log$", actual);
    }

    [Fact]
    internal void ログファイル名_はアセンブリ名が空なら例外()
        => Assert.Throws<ArgumentException>(() => AppIdentity.GetLogFilePath(" "));

    /// <summary>当日のログ ファイル名が <c>&lt;アセンブリ名&gt;.&lt;yyyyMMdd&gt;.log</c> になることを検証する。</summary>
    /// <remarks>
    /// 設定ページの「ログファイルを表示」はこの名前で実際のファイルを探すため、<br/>
    /// Serilog が作る名前（<see cref="AppIdentity.GetLogFilePath"/> の基点へ日付を挿入したもの）と一致させる必要がある。<br/>
    /// 規則の所有者は <c>.github/ログ規約.md</c> §1.1。
    /// </remarks>
    [Fact]
    internal void 当日のログファイル名_は実際のファイルと一致する()
    {
        var path = AppIdentity.GetDailyLogFilePath("SaveEvidence.WinForms", new DateTime(2026, 11, 9, 23, 59, 0));

        Assert.Equal(AppIdentity.LogsFolder, Path.GetDirectoryName(path));
        Assert.Equal("SaveEvidence.WinForms.20261109.log", Path.GetFileName(path));
    }

    [Fact]
    internal void 当日のログファイル名_はアセンブリ名が空なら例外()
        => Assert.Throws<ArgumentException>(() => AppIdentity.GetDailyLogFilePath(" ", DateTime.Now));

    [Fact]
    internal void 一時フォルダ_はTEMP配下の製品フォルダ()
        => Assert.Equal(
            Path.Combine(Path.GetTempPath(), AppIdentity.ProductName),
            AppIdentity.TempFolder);

    [Fact]
    internal void タスクバーの識別子の設定_は例外にしない()
    {
        // 同じ値を 2 回設定しても失敗しない（起動時に 1 回、呼び直しを許す）
        Assert.Equal(TaskbarIdentity.Apply(AppIdentity.AppUserModelId), TaskbarIdentity.Apply(AppIdentity.AppUserModelId));
    }
}
