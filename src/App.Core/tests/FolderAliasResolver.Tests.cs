using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using Xunit;
using MockImageWriter = EsUtil.SaveEvidence.App.Core.Tests.MainViewModelTests.MockImageWriter;
using MockSettingsService = EsUtil.SaveEvidence.App.Core.Tests.MainViewModelTests.MockSettingsService;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="FolderAliasResolver"/> と別名の一覧（<see cref="FolderAlias"/>) の単体テスト。</summary>
/// <remarks>
/// 保存先フォルダの <c>{名前}</c> の展開規則（大文字小文字・知らない名前・展開先の書き方）を固定する。<br/>
/// 実在するフォルダのパスは <see cref="Environment.GetFolderPath(Environment.SpecialFolder)"/> と突き合わせる
/// （OneDrive の既知フォルダ移動など、環境によって変わる値はテストへ直書きしない）。
/// </remarks>
public class FolderAliasResolverTests
{
    /// <summary>既定の一覧でパスを展開する。</summary>
    /// <param name="path">別名を含む可能性のあるパス。</param>
    /// <returns>展開後のパス。</returns>
    private static string ResolveDefault(string path)
        => FolderAliasResolver.Resolve(path, FolderAliasDefaults.Entries);

    [Fact]
    internal void 既定の一覧は18件で名前が重複しない()
    {
        var entries = FolderAliasDefaults.Entries;

        Assert.Equal(18, entries.Count);
        Assert.Equal(entries.Count, entries.Select(entry => entry.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(entries, entry => Assert.False(string.IsNullOrWhiteSpace(entry.Target)));
    }

    [Fact]
    internal void 既定の一覧はMyPicturesの別名をピクチャフォルダへ展開する()
    {
        var expected = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);

        Assert.Equal(expected, ResolveDefault("{MyPictures}"));
        Assert.Equal(expected, ResolveDefault("{My Pictures}"));
    }

    [Fact]
    internal void 環境変数の展開先を展開する()
    {
        // 実行環境（ランナーの TEMP）に依存させないため、テスト専用の環境変数を立てる
        var name = "SAVEEVIDENCE_TEST_ENV_" + Guid.NewGuid().ToString("N");
        var expected = Path.Combine(Path.GetTempPath(), "saveevidence-env");
        Environment.SetEnvironmentVariable(name, expected);
        try
        {
            var aliases = new[] { new FolderAlias("EnvFolder", "") { Path = $"%{name}%" } };

            var resolved = FolderAliasResolver.Resolve("{EnvFolder}", aliases);

            Assert.Equal(Path.TrimEndingDirectorySeparator(expected), Path.TrimEndingDirectorySeparator(resolved));
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    internal void 大文字小文字を区別せずに展開する()
    {
        var expected = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);

        Assert.Equal(expected, ResolveDefault("{mymusic}"));
        Assert.Equal(expected, ResolveDefault("{MYMUSIC}"));
    }

    [Fact]
    internal void 知らない名前はそのまま残す()
    {
        Assert.Equal(@"{Unknown}\SaveEvidence", ResolveDefault(@"{Unknown}\SaveEvidence"));
    }

    [Fact]
    internal void 展開先のSpecialFolder名を解決する()
    {
        Assert.Equal(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments),
            FolderAliasResolver.ResolveTarget("CommonDocuments"));
        Assert.Equal(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments),
            FolderAliasResolver.ResolveTarget("commondocuments"));
    }

    [Fact]
    internal void 展開先の末尾の区切りを除く()
    {
        Assert.Equal(@"C:\folder", FolderAliasResolver.ResolveTarget(@"C:\folder\"));
        Assert.Equal(@"C:\", FolderAliasResolver.ResolveTarget(@"C:\"));
    }

    [Fact]
    internal void 展開先が空の指定は空文字を返す()
    {
        Assert.Equal("", FolderAliasResolver.ResolveTarget(""));
        Assert.Equal("", FolderAliasResolver.ResolveTarget("   "));
        Assert.Equal("", FolderAliasResolver.ResolveTarget(null));
    }

    [Fact]
    internal void 展開先が空の項目は飛ばす()
    {
        var aliases = new[] { new FolderAlias("Empty", "") };

        Assert.Equal(@"{Empty}\SaveEvidence", FolderAliasResolver.Resolve(@"{Empty}\SaveEvidence", aliases));
    }

    [Fact]
    internal void 一覧がnullの場合は展開しない()
    {
        Assert.Equal(@"{MyPictures}", FolderAliasResolver.Resolve(@"{MyPictures}", aliases: null));
    }

    [Fact]
    internal void shellコマンドの有効判定()
    {
        Assert.True(FolderAliasResolver.IsValidShellCommand("shell:My Pictures"));
        Assert.True(FolderAliasResolver.IsValidShellCommand("SHELL:common desktop"));
        Assert.False(FolderAliasResolver.IsValidShellCommand("shell:No Such Folder"));
        Assert.False(FolderAliasResolver.IsValidShellCommand("MyPictures"));
        Assert.False(FolderAliasResolver.IsValidShellCommand(""));
        Assert.False(FolderAliasResolver.IsValidShellCommand(null));
    }

    [Fact]
    internal void 展開先はshellコマンドを優先し無効なときは既定パスを使う()
    {
        var shell = new FolderAlias("Pictures", "shell:My Pictures") { Path = @"D:\fallback" };
        var fallback = new FolderAlias("Pictures", "shell:No Such Folder") { Path = @"%USERPROFILE%\Downloads" };
        var empty = new FolderAlias("Pictures", "") { Path = "" };

        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), FolderAliasResolver.ResolveAlias(shell));
        Assert.Equal(
            Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\Downloads"),
            FolderAliasResolver.ResolveAlias(fallback));
        Assert.Equal("", FolderAliasResolver.ResolveAlias(empty));
    }

    [Fact]
    internal void shellコマンドが有効になると既定パスを捨てる()
    {
        var alias = new FolderAlias("Pictures", "shell:No Such Folder") { Path = @"D:\fallback" };
        Assert.True(alias.IsPathEditable);

        alias.Target = "shell:My Pictures";

        Assert.Null(alias.Path);
        Assert.False(alias.IsPathEditable);
        Assert.True(alias.IsPathReadOnly);
    }

    [Fact]
    internal void 既定パスの目安はshellコマンドの解決結果を短くして出す()
    {
        var alias = new FolderAlias("Pictures", "shell:My Pictures");

        Assert.Equal(
            FolderAliasResolver.ShortenPath(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)),
            alias.PathDisplayText);

        alias.Target = "shell:No Such Folder";
        Assert.Equal("", alias.PathDisplayText);
    }

    [Fact]
    internal void 既定パスの目安はshellコマンドが無効なときだけ保存する()
    {
        // shell コマンドが有効な項目は既定パスの目安を記録しない（null の項目は JSON へ出ない）
        var settings = new Settings();
        settings.FolderAliases.Clear();
        settings.FolderAliases.Add(new FolderAlias("Pictures", "shell:My Pictures") { Path = null });
        settings.FolderAliases.Add(new FolderAlias("Works", "shell:No Such Folder") { Path = @"D:\Work" });

        var json = System.Text.Json.JsonSerializer.Serialize(settings, TestSettingsJsonContext.Default.Settings);

        Assert.DoesNotContain("\"Path\":null", json, StringComparison.Ordinal);
        Assert.Contains("\"Path\":\"D:\\\\Work\"", json, StringComparison.Ordinal);

        // 有効な項目は既定パスを持たない
        Assert.All(
            settings.FolderAliases.Where(alias => FolderAliasResolver.IsValidShellCommand(alias.Target)),
            alias => Assert.Null(alias.Path));
    }

    [Fact]
    internal void 既定の一覧はshell表記で書く()
    {
        // プロファイル直下のフォルダは OneDrive などへ移動でき、%USERPROFILE% の組み立てでは実際の場所にならない
        Assert.All(FolderAliasDefaults.Entries, entry => Assert.StartsWith("shell:", entry.Target, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    internal void 既定の一覧の名前は表記を統一している()
    {
        Assert.Contains(FolderAliasDefaults.Entries, entry => entry.Name == "Documents");
        Assert.Contains(FolderAliasDefaults.Entries, entry => entry.Name == "Pictures");
        Assert.Contains(FolderAliasDefaults.Entries, entry => entry.Name == "Music");
        Assert.Contains(FolderAliasDefaults.Entries, entry => entry.Name == "Video");
        Assert.Contains(FolderAliasDefaults.Entries, entry => entry.Name == "PublicDesktop");
    }

    [Fact]
    internal void パスは環境変数表記へ短くする()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var publicFolder = Environment.GetEnvironmentVariable("PUBLIC");

        Assert.Equal(@"%USERPROFILE%\Documents", FolderAliasResolver.ShortenPath(Path.Combine(profile, "Documents")));
        Assert.Equal("%USERPROFILE%", FolderAliasResolver.ShortenPath(profile));

        if (!string.IsNullOrEmpty(publicFolder))
        {
            Assert.Equal(@"%PUBLIC%\Desktop", FolderAliasResolver.ShortenPath(Path.Combine(publicFolder, "Desktop")));
        }

        // どの変数にも当てはまらない場所はそのまま返す
        Assert.Equal(@"D:\images", FolderAliasResolver.ShortenPath(@"D:\images"));
    }

    [Fact]
    internal void パスの短縮はより具体的な環境変数を優先する()
    {
        var oneDrive = Environment.GetEnvironmentVariable("OneDrive");
        if (string.IsNullOrEmpty(oneDrive))
        {
            return;
        }

        // OneDrive は %USERPROFILE% の下にあるが、短い表記は %OneDrive% を使う
        Assert.Equal(@"%OneDrive%\Pictures", FolderAliasResolver.ShortenPath(Path.Combine(oneDrive, "Pictures")));
    }

    [Fact]
    internal void 前方一致するだけの別名は短くしない()
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        // %USERPROFILE%Test のような別のフォルダを %USERPROFILE% と取り違えない
        Assert.Equal(profile + "Test", FolderAliasResolver.ShortenPath(profile + "Test"));
    }

    [Fact]
    internal void 既定の一覧の展開先は実際の場所へ解決できる()
    {
        // 名前の綴り違い・解決できない名前（相対パスのまま残る）を既定値の追加時に検出する。
        // OneDrive が無い環境では shell:OneDrive を展開できない（その場合だけ未解決を許す）
        var hasOneDrive = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("OneDrive"));
        Assert.All(FolderAliasDefaults.Entries, entry =>
        {
            var resolved = FolderAliasResolver.ResolveTarget(entry.Target);
            var allowed = Path.IsPathRooted(resolved)
                || (!hasOneDrive && entry.Target.Contains("OneDrive", StringComparison.OrdinalIgnoreCase));
            Assert.True(allowed, $"{entry.Name} の展開先を解決できません: {entry.Target} → {resolved}");
        });
    }

    [Fact]
    internal void shell表記はシェルフォルダへ解決する()
    {
        Assert.Equal(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            FolderAliasResolver.ResolveTarget("shell:My Pictures"));

        Assert.Equal(
            Environment.GetFolderPath(Environment.SpecialFolder.Personal),
            FolderAliasResolver.ResolveTarget("shell:Personal"));

        Assert.Equal(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            FolderAliasResolver.ResolveTarget("shell:Common Desktop"));
    }

    [Fact]
    internal void shell表記にサブフォルダを続けられる()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

        Assert.Equal(expected, FolderAliasResolver.ResolveTarget(@"shell:My Pictures\Screenshots"));
    }

    [Fact]
    internal void shell表記は大文字小文字を区別しない()
    {
        Assert.Equal(
            Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            FolderAliasResolver.ResolveTarget("SHELL:my music"));
    }

    [Fact]
    internal void 知らないshell名は解決しない()
    {
        Assert.Equal("", FolderAliasResolver.ResolveTarget("shell:No Such Folder"));
    }

    [Fact]
    internal void プロファイル直下の環境変数表記は実際の場所へ寄せる()
    {
        // %USERPROFILE%\Pictures は OneDrive などへ移動していても、実際のピクチャフォルダへ解決する
        var folder = Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));

        Assert.Equal(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            FolderAliasResolver.ResolveTarget($@"%USERPROFILE%\{folder}"));
    }

    [Fact]
    internal void プロファイル直下の環境変数表記にサブフォルダを続けられる()
    {
        var folder = Path.GetFileName(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

        Assert.Equal(expected, FolderAliasResolver.ResolveTarget($@"%USERPROFILE%\{folder}\Screenshots"));
    }

    [Fact]
    internal void 未定義の環境変数を含む展開先は解決しない()
    {
        Assert.Equal("", FolderAliasResolver.ResolveTarget(@"%NO_SUCH_VARIABLE_XYZ%\Folder"));
    }

    [Fact]
    internal void 旧表記の展開先はshell表記へ読み替える()
    {
        Assert.True(FolderAliasDefaults.TryUpgradeOldTarget("MyPictures", out var pictures));
        Assert.Equal("shell:My Pictures", pictures);

        Assert.True(FolderAliasDefaults.TryUpgradeOldTarget(@"%USERPROFILE%\Pictures\Screenshots", out var screenshots));
        Assert.Equal(@"shell:My Pictures\Screenshots", screenshots);

        Assert.True(FolderAliasDefaults.TryUpgradeOldTarget(@"%PUBLIC%\Desktop", out var desktop));
        Assert.Equal("shell:Common Desktop", desktop);

        Assert.False(FolderAliasDefaults.TryUpgradeOldTarget("shell:My Pictures", out var keep));
        Assert.Equal("shell:My Pictures", keep);

        Assert.False(FolderAliasDefaults.TryUpgradeOldTarget(@"D:\images", out var custom));
        Assert.Equal(@"D:\images", custom);
    }

    [Fact]
    internal void 展開先を指定して既定の項目を探せる()
    {
        Assert.True(FolderAliasDefaults.TryGetEntryByTarget("shell:My Pictures", out var pictures));
        Assert.Equal("Pictures", pictures.Name);

        Assert.True(FolderAliasDefaults.TryGetEntryByTarget("shell:CommonVideo", out var videos));
        Assert.Equal("PublicVideos", videos.Name);

        Assert.False(FolderAliasDefaults.TryGetEntryByTarget(@"D:\images", out _));
    }

    [Fact]
    internal void 名前とサブフォルダの展開先を解決する()
    {
        var expected = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");

        Assert.Equal(expected, FolderAliasResolver.ResolveTarget(@"MyPictures\Screenshots"));
        Assert.Equal(expected, FolderAliasResolver.ResolveTarget(@"MyPictures/Screenshots"));
    }

    [Fact]
    internal void 追加した別名を展開する()
    {
        var aliases = new[] { new FolderAlias("Works", "") { Path = @"C:\work" } };

        Assert.Equal(@"C:\work\images", FolderAliasResolver.Resolve(@"{Works}\images", aliases));
    }

    [Fact]
    internal void 別名の表記はカンマ区切りで往復し重複を除く()
    {
        var alias = new FolderAlias { Name = "My Pictures", Target = "MyPictures", AliasesText = "MyPictures, my pictures,、" };

        Assert.Equal(["MyPictures", "my pictures"], alias.Aliases.AsEnumerable());
        Assert.Equal("MyPictures, my pictures", alias.AliasesText);
    }

    [Fact]
    internal void 一覧は項目の変更と追加削除を1つの通知で伝える()
    {
        var aliases = new FolderAliasCollection();
        var count = 0;
        aliases.Changed += (_, _) => count++;

        var item = new FolderAlias("Name", "shell:Desktop");
        aliases.Add(item);
        var afterAdd = count;
        item.Target = "shell:Downloads";
        var afterChange = count;
        aliases.Remove(item);

        Assert.Equal(1, afterAdd);
        Assert.True(afterChange > afterAdd);
        Assert.True(count > afterChange);
    }

    [Fact]
    internal void 名前と別名の1行表記は先頭を名前として往復する()
    {
        var alias = new FolderAlias { Target = "MyPictures", NamesText = "My Pictures, MyPictures, my pictures" };

        Assert.Equal("My Pictures", alias.Name);
        // 大文字小文字を区別しない重複（my pictures）は捨てる
        Assert.Equal(["MyPictures"], alias.Aliases.AsEnumerable());
        Assert.Equal("My Pictures, MyPictures", alias.NamesText);
    }

    [Fact]
    internal void 別名を変えると保存先の解決結果を通知する()
    {
        var settings = new MockSettingsService();
        settings.Current.SaveFolderPath = "{My Pictures}";
        var vm = new MainViewModel(settings, new MockImageWriter());
        var notified = 0;
        vm.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.SaveFolderPathResolved), StringComparison.Ordinal))
            {
                notified++;
            }
        };

        // 既定ではピクチャフォルダへ展開される
        Assert.Equal(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), vm.SaveFolderPathResolved);

        // 展開先（shell コマンドが無効なときの既定パス）を変えると解決結果が追随する
        var mine = settings.Current.FolderAliases.First(entry => string.Equals(entry.Name, "Pictures", StringComparison.Ordinal));
        mine.Target = "shell:No Such Folder";
        notified = 0;
        mine.Path = @"C:\renamed";

        Assert.Equal(@"C:\renamed", vm.SaveFolderPathResolved);
        Assert.True(notified >= 1);
    }
}
