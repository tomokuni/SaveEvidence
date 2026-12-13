using System.Diagnostics.CodeAnalysis;
namespace EsUtil.SaveEvidence.App.Core.Models;

/// <summary>保存先フォルダの別名の既定値（設定ファイルに無いときに使う 18 件）。</summary>
/// <remarks>
/// <b>展開先</b>: <c>shell:</c> の名前（<c>shell:My Pictures</c> など）で書く。 プロファイル直下のフォルダは OneDrive などへ
/// 移動できるため、<c>%USERPROFILE%\Pictures</c> のようなパスの組み立てでは実際の場所にならない（存在しないキーになる）。
/// シェル フォルダの名前は移動を吸収し、エクスプローラーのアドレス欄にもそのまま書ける。
/// 解決は <see cref="Services.FolderAliasResolver.ResolveTarget"/> が単一所有する。<br/>
/// <b>別名</b>: 同じフォルダを指す別の表記（<c>{Pictures}</c> も <c>{My Pictures}</c> も <c>{MyPictures}</c> も同じ場所へ展開する）。<br/>
/// <b>単一所有</b>: 既定値の一覧は本クラスだけが持つ（各 UI 版に書き分けない）。
/// </remarks>
public static class FolderAliasDefaults
{
    /// <summary>旧表記（<c>%環境変数%</c> 入りのパス・SpecialFolder 名・既知フォルダ名）から <c>shell:</c> 表記への対応。</summary>
    /// <remarks>
    /// 別名の機能を入れた版は展開先を名前や環境変数のパスで保存していた。 表記を <c>shell:</c> へ揃えた後も、
    /// 既存の設定ファイルがそのまま動くよう、読み込み時に読み替える（解決結果は変わらない）。
    /// </remarks>
    private static readonly Dictionary<string, string> s_oldTargets = new(StringComparer.OrdinalIgnoreCase)
    {
        // 名前だけの表記（最初の版）
        ["Desktop"] = "shell:Desktop",
        ["Personal"] = "shell:Personal",
        ["Documents"] = "shell:Personal",
        ["Downloads"] = "shell:Downloads",
        ["MyPictures"] = "shell:My Pictures",
        [@"MyPictures\Screenshots"] = @"shell:My Pictures\Screenshots",
        [@"MyPictures\Camera Roll"] = @"shell:My Pictures\Camera Roll",
        [@"MyPictures\Saved Pictures"] = @"shell:My Pictures\Saved Pictures",
        ["Screenshots"] = @"shell:My Pictures\Screenshots",
        ["CameraRoll"] = @"shell:My Pictures\Camera Roll",
        ["SavedPictures"] = @"shell:My Pictures\Saved Pictures",
        ["MyMusic"] = "shell:My Music",
        ["MyVideos"] = "shell:My Video",
        [@"MyVideos\Captures"] = @"shell:My Video\Captures",
        ["Captures"] = @"shell:My Video\Captures",
        ["OneDrive"] = "shell:OneDrive",
        ["CommonDesktopDirectory"] = "shell:Common Desktop",
        ["CommonDocuments"] = "shell:Common Documents",
        ["CommonPictures"] = "shell:CommonPictures",
        ["CommonMusic"] = "shell:CommonMusic",
        ["CommonVideos"] = "shell:CommonVideo",

        // 環境変数入りのパス（直前の版）
        [@"%USERPROFILE%\Desktop"] = "shell:Desktop",
        [@"%USERPROFILE%\Documents"] = "shell:Personal",
        [@"%USERPROFILE%\Downloads"] = "shell:Downloads",
        [@"%USERPROFILE%\Pictures"] = "shell:My Pictures",
        [@"%USERPROFILE%\Pictures\Screenshots"] = @"shell:My Pictures\Screenshots",
        [@"%USERPROFILE%\Pictures\Camera Roll"] = @"shell:My Pictures\Camera Roll",
        [@"%USERPROFILE%\Pictures\Saved Pictures"] = @"shell:My Pictures\Saved Pictures",
        [@"%USERPROFILE%\Music"] = "shell:My Music",
        [@"%USERPROFILE%\Videos"] = "shell:My Video",
        [@"%USERPROFILE%\Videos\Captures"] = @"shell:My Video\Captures",
        ["%OneDrive%"] = "shell:OneDrive",
        ["%PUBLIC%"] = "shell:Public",
        [@"%PUBLIC%\Desktop"] = "shell:Common Desktop",
        [@"%PUBLIC%\Documents"] = "shell:Common Documents",
        [@"%PUBLIC%\Downloads"] = @"shell:Public\Downloads",
        [@"%PUBLIC%\Pictures"] = "shell:CommonPictures",
        [@"%PUBLIC%\Music"] = "shell:CommonMusic",
        [@"%PUBLIC%\Videos"] = "shell:CommonVideo",
    };

    /// <summary>既定の別名の一覧を取得する（共有インスタンス。 変更しないこと）。</summary>
    public static IReadOnlyList<FolderAlias> Entries { get; } = CreateEntries();

    /// <summary>既定の別名の一覧を新しいコレクションとして作る。</summary>
    /// <returns>設定の初期値に使うコレクション（各項目は複製）。</returns>
    public static FolderAliasCollection Create()
        => new(Entries.Select(entry => new FolderAlias(entry.Name, entry.Target, [.. entry.Aliases])));

    /// <summary>展開先を <c>shell:</c> 表記へ読み替える（旧表記の設定ファイルをそのまま使えるようにする）。</summary>
    /// <param name="target">設定ファイルに保存されていた展開先。</param>
    /// <param name="upgraded">読み替えた展開先。 旧表記でなければ入力をそのまま返す。</param>
    /// <returns>読み替えた場合は <see langword="true"/>。</returns>
    public static bool TryUpgradeOldTarget(string? target, out string upgraded)
    {
        var text = target?.Trim() ?? "";
        if (s_oldTargets.TryGetValue(text, out var mapped))
        {
            upgraded = mapped;
            return true;
        }

        upgraded = text;
        return false;
    }

    /// <summary>展開先が一致する既定の項目を探す（表記を揃えるときに名前と別名を既定へ合わせる）。</summary>
    /// <param name="target">展開先（<c>shell:</c> 表記）。</param>
    /// <param name="entry">見つかった既定の項目。</param>
    /// <returns>見つかった場合は <see langword="true"/>。</returns>
    public static bool TryGetEntryByTarget(string? target, [NotNullWhen(true)] out FolderAlias? entry)
    {
        var text = target?.Trim() ?? "";
        entry = Entries.FirstOrDefault(candidate => string.Equals(candidate.Target, text, StringComparison.OrdinalIgnoreCase));
        return entry is not null;
    }

    /// <summary>既定の別名の一覧を作る。</summary>
    /// <returns>既定の 18 件。</returns>
    private static List<FolderAlias> CreateEntries() =>
    [
        new("Desktop", "shell:Desktop"),
        new("Documents", "shell:Personal", "Personal"),
        new("Downloads", "shell:Downloads"),
        new("Pictures", "shell:My Pictures", "My Pictures", "MyPictures"),
        new("Screenshots", @"shell:My Pictures\Screenshots"),
        new("Camera Roll", @"shell:My Pictures\Camera Roll"),
        new("SavedPictures", @"shell:My Pictures\Saved Pictures", "Saved Pictures"),
        new("Music", "shell:My Music", "My Music", "MyMusic"),
        new("Video", "shell:My Video", "My Video", "MyVideo"),
        new("Captures", @"shell:My Video\Captures"),
        new("OneDrive", "shell:OneDrive"),
        new("Public", "shell:Public"),
        new("PublicDesktop", "shell:Common Desktop", "Public Desktop", "Common Desktop", "CommonDesktop"),
        new("PublicDocuments", "shell:Common Documents", "Public Documents", "Common Documents", "CommonDocuments"),
        new("PublicDownloads", @"shell:Public\Downloads", "Public Downloads", "Common Downloads", "CommonDownloads"),
        new("PublicPictures", "shell:CommonPictures", "Public Pictures", "Common Pictures", "CommonPictures"),
        new("PublicMusic", "shell:CommonMusic", "Public Music", "Common Music", "CommonMusic"),
        new("PublicVideos", "shell:CommonVideo", "Public Videos", "Common Video", "CommonVideo"),
    ];
}
