namespace EsUtil.SaveEvidence.App.Core.Models;

/// <summary>保存先フォルダの別名の既定値（設定ファイルに無いときに使う 18 件）。</summary>
/// <remarks>
/// <b>展開先</b>: <see cref="Environment.SpecialFolder"/> に名前があるものはその名前を使う（OneDrive の既知フォルダ移動にも
/// 追随させるため）。 名前が無いもの（Downloads / Screenshots など）は Windows の既知フォルダの名前を使う
/// （解決は <see cref="Services.FolderAliasResolver.ResolveTarget"/> が単一所有する）。<br/>
/// <b>別名</b>: 括弧で併記されていた表記を別名として持つ（<c>{MyPictures}</c> も <c>{My Pictures}</c> も同じフォルダへ展開する）。<br/>
/// <b>単一所有</b>: 既定値の一覧は本クラスだけが持つ（各 UI 版に書き分けない）。
/// </remarks>
public static class FolderAliasDefaults
{
    /// <summary>既定の別名の一覧を取得する（共有インスタンス。 変更しないこと）。</summary>
    public static IReadOnlyList<FolderAlias> Entries { get; } = CreateEntries();

    /// <summary>既定の別名の一覧を新しいコレクションとして作る。</summary>
    /// <returns>設定の初期値に使うコレクション（各項目は複製）。</returns>
    public static FolderAliasCollection Create()
        => new(Entries.Select(entry => new FolderAlias(entry.Name, entry.Target, [.. entry.Aliases])));

    /// <summary>既定の別名の一覧を作る。</summary>
    /// <returns>既定の 18 件。</returns>
    private static List<FolderAlias> CreateEntries() =>
    [
        new("Desktop", nameof(Environment.SpecialFolder.Desktop)),
        new("Personal", nameof(Environment.SpecialFolder.Personal), "Documents"),
        new("Downloads", "Downloads"),
        new("My Pictures", nameof(Environment.SpecialFolder.MyPictures), "MyPictures"),
        new("Screenshots", @"MyPictures\Screenshots"),
        new("Camera Roll", @"MyPictures\Camera Roll"),
        new("SavedPictures", @"MyPictures\Saved Pictures", "Saved Pictures"),
        new("My Music", nameof(Environment.SpecialFolder.MyMusic), "MyMusic"),
        new("My Video", nameof(Environment.SpecialFolder.MyVideos), "MyVideo"),
        new("Captures", @"MyVideos\Captures"),
        new("OneDrive", "OneDrive"),
        new("Public", @"%PUBLIC%"),
        new("Common Desktop", nameof(Environment.SpecialFolder.CommonDesktopDirectory), "Public Desktop", "PublicDesktop", "CommonDesktop"),
        new("Common Documents", nameof(Environment.SpecialFolder.CommonDocuments), "Public Documents", "PublicDocuments"),
        new("Common Downloads", @"%PUBLIC%\Downloads", "Public Downloads", "PublicDownloads", "CommonDownloads"),
        new("Common Pictures", nameof(Environment.SpecialFolder.CommonPictures), "Public Pictures", "PublicPictures", "CommonPictures"),
        new("Common Music", nameof(Environment.SpecialFolder.CommonMusic), "Public Music", "PublicMusic", "CommonMusic"),
        new("Common Video", nameof(Environment.SpecialFolder.CommonVideos), "Public Videos", "PublicVideos", "CommonVideo"),
    ];
}
