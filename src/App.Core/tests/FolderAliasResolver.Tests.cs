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
        var expected = Path.TrimEndingDirectorySeparator(Path.GetTempPath());
        var aliases = new[] { new FolderAlias("TempFolder", @"%TEMP%") };

        var resolved = FolderAliasResolver.Resolve("{TempFolder}", aliases);

        Assert.Equal(expected, Path.TrimEndingDirectorySeparator(resolved));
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
    internal void 既定の一覧の展開先はすべて絶対パスへ解決できる()
    {
        // 名前の綴り違い・解決できない名前（相対パスのまま残る）を既定値の追加時に検出する
        Assert.All(FolderAliasDefaults.Entries, entry =>
        {
            var resolved = FolderAliasResolver.ResolveTarget(entry.Target);
            Assert.True(Path.IsPathRooted(resolved), $"{entry.Name} の展開先を解決できません: {entry.Target} → {resolved}");
        });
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
        var aliases = new[] { new FolderAlias("Works", @"C:\work") };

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

        var item = new FolderAlias("Name", "Target");
        aliases.Add(item);
        item.Target = "Other";
        aliases.Remove(item);

        Assert.Equal(3, count);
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

        // 展開先を変えると解決結果が追随する（表のセルの編集はプロパティ変更を出さない）
        var mine = settings.Current.FolderAliases.First(entry => string.Equals(entry.Name, "My Pictures", StringComparison.Ordinal));
        mine.Target = @"C:\renamed";

        Assert.Equal(@"C:\renamed", vm.SaveFolderPathResolved);
        Assert.Equal(1, notified);
    }
}
