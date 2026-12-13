using EsUtil.Platform.Core.Common;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Native;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>保存先フォルダのパスに含まれる別名（<c>{名前}</c>）を実際のパスへ展開する。</summary>
/// <remarks>
/// <b>規則の単一所有</b>: 展開の規則は本クラスだけが持つ（各 UI 版に書き分けない）。 別名の一覧と既定値は
/// <see cref="Models.FolderAlias"/> / <see cref="Models.FolderAliasDefaults"/> が持つ。<br/>
/// <b>大文字小文字</b>: 名前は区別しない（<c>{mypictures}</c> も展開する）。<br/>
/// <b>知らない名前</b>: 展開せずにそのまま残す（<c>{Foo}</c> は <c>{Foo}</c> のまま。 存在しないパスとして
/// 設定ページの枠が赤くなるため、誤りに気付ける）。<br/>
/// <b>展開先の書き方</b>: <c>shell:</c> の名前（<c>shell:My Pictures</c> など）を既定にする。 手書きの
/// <see cref="Environment.SpecialFolder"/> の名前・Windows の既知フォルダ名・環境変数入りのパスも受け付ける。
/// </remarks>
public static class FolderAliasResolver
{
    /// <summary>展開先の指定を区切る文字（<c>%USERPROFILE%\Pictures</c> のような「フォルダ + サブフォルダ」を分解する）。</summary>
    private static readonly char[] s_separators = ['\\', '/'];

    /// <summary>パスを短く表すときに使う環境変数（長い値から順に照合する）。</summary>
    /// <remarks>
    /// <b>長い値から照合する理由</b>: <c>%OneDrive%</c> は <c>%USERPROFILE%</c> の下、<c>%LOCALAPPDATA%</c> は
    /// <c>%USERPROFILE%\AppData\Local</c> の下にある。 短い値で先に置き換えると、より具体的な変数を使えず
    /// 表示が長くなる（または意図しない表記になる）。
    /// </remarks>
    private static readonly string[] s_variableNames =
    [
        "OneDrive",
        "OneDriveConsumer",
        "OneDriveCommercial",
        "LOCALAPPDATA",
        "APPDATA",
        "USERPROFILE",
        "PUBLIC",
        "ProgramData",
        "ProgramFiles(x86)",
        "ProgramFiles",
        "SystemRoot",
    ];

    /// <summary>シェルの名前（<c>shell:</c> の後ろ）から、展開先の表記への対応。</summary>
    /// <remarks>
    /// <b>名前は Windows のシェル フォルダ名に合わせる</b>（<c>shell:My Pictures</c> や <c>shell:Common Desktop</c> は
    /// エクスプローラーでも同じ場所を開ける。 設定ページの値がそのまま Explorer のアドレス欄で使える）。
    /// よく使う名前（<c>Documents</c> / <c>Pictures</c> など）も受け付ける。<br/>
    /// <b>値は内部の表記</b>（<see cref="Environment.SpecialFolder"/> の名前・既知フォルダ名・環境変数入りのパス）。
    /// <see cref="ResolveTarget"/> がその表記を実パスへ解決する（解決の規則を 1 か所に保つ）。
    /// </remarks>
    private static readonly Dictionary<string, string> s_shellFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Desktop"] = nameof(Environment.SpecialFolder.Desktop),
        ["Personal"] = nameof(Environment.SpecialFolder.Personal),
        ["Documents"] = nameof(Environment.SpecialFolder.Personal),
        ["Downloads"] = "Downloads",
        ["My Pictures"] = nameof(Environment.SpecialFolder.MyPictures),
        ["Pictures"] = nameof(Environment.SpecialFolder.MyPictures),
        ["Screenshots"] = @"MyPictures\Screenshots",
        ["Camera Roll"] = @"MyPictures\Camera Roll",
        ["CameraRoll"] = @"MyPictures\Camera Roll",
        ["SavedPictures"] = @"MyPictures\Saved Pictures",
        ["Saved Pictures"] = @"MyPictures\Saved Pictures",
        ["My Music"] = nameof(Environment.SpecialFolder.MyMusic),
        ["Music"] = nameof(Environment.SpecialFolder.MyMusic),
        ["My Video"] = nameof(Environment.SpecialFolder.MyVideos),
        ["Video"] = nameof(Environment.SpecialFolder.MyVideos),
        ["Captures"] = @"MyVideos\Captures",
        ["OneDrive"] = "OneDrive",
        ["Public"] = @"%PUBLIC%",
        ["Common Desktop"] = nameof(Environment.SpecialFolder.CommonDesktopDirectory),
        ["PublicDesktop"] = nameof(Environment.SpecialFolder.CommonDesktopDirectory),
        ["Common Documents"] = nameof(Environment.SpecialFolder.CommonDocuments),
        ["PublicDocuments"] = nameof(Environment.SpecialFolder.CommonDocuments),
        ["Common Downloads"] = @"%PUBLIC%\Downloads",
        ["PublicDownloads"] = @"%PUBLIC%\Downloads",
        ["CommonPictures"] = nameof(Environment.SpecialFolder.CommonPictures),
        ["Public Pictures"] = nameof(Environment.SpecialFolder.CommonPictures),
        ["PublicPictures"] = nameof(Environment.SpecialFolder.CommonPictures),
        ["CommonMusic"] = nameof(Environment.SpecialFolder.CommonMusic),
        ["Public Music"] = nameof(Environment.SpecialFolder.CommonMusic),
        ["PublicMusic"] = nameof(Environment.SpecialFolder.CommonMusic),
        ["CommonVideo"] = nameof(Environment.SpecialFolder.CommonVideos),
        ["Public Videos"] = nameof(Environment.SpecialFolder.CommonVideos),
        ["PublicVideos"] = nameof(Environment.SpecialFolder.CommonVideos),
    };

    /// <summary>シェルの名前の接頭辞。</summary>
    private const string ShellPrefix = "shell:";

    /// <summary>プロファイル直下の名前から、実際の場所への対応。</summary>
    /// <remarks>
    /// <b>名称と実際の場所がずれる理由</b>: プロファイル直下のフォルダは OneDrive などへ移動できる
    /// （<c>%USERPROFILE%\Pictures</c> が実在しない、または空である一方、実際のピクチャは
    /// <c>%USERPROFILE%\OneDrive\Pictures</c> にある）。 環境変数の展開だけで決めると誤ったパスになるため、
    /// 名前ごとに <see cref="Environment.GetFolderPath(Environment.SpecialFolder)"/> から実際の場所を引き直す。
    /// </remarks>
    private static readonly Dictionary<string, Environment.SpecialFolder> s_profileFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Desktop"] = Environment.SpecialFolder.Desktop,
        ["Documents"] = Environment.SpecialFolder.Personal,
        ["Pictures"] = Environment.SpecialFolder.MyPictures,
        ["Music"] = Environment.SpecialFolder.MyMusic,
        ["Videos"] = Environment.SpecialFolder.MyVideos,
    };

    /// <summary>パスに含まれる別名（<c>{名前}</c>）を展開する。</summary>
    /// <param name="path">別名を含む可能性のあるパス。</param>
    /// <param name="aliases">別名の一覧（null の場合は展開しない）。</param>
    /// <returns>展開後のパス。 別名が無ければ入力をそのまま返す。</returns>
    /// <remarks>展開先を解決できない項目（展開先が空、または解決結果が空）は飛ばす（その名前は残る）。</remarks>
    public static string Resolve(string path, IEnumerable<FolderAlias>? aliases)
    {
        if (string.IsNullOrEmpty(path) || aliases is null)
        {
            return path;
        }

        var result = path;
        foreach (var alias in aliases)
        {
            var target = ResolveAlias(alias);
            if (string.IsNullOrEmpty(target))
            {
                continue;
            }

            foreach (var name in alias.EnumerateNames())
            {
                result = result.Replace($"{{{name}}}", target, StringComparison.OrdinalIgnoreCase);
            }
        }

        return result;
    }

    /// <summary>別名の展開先を解決する（shell コマンドを優先し、無効なら既定パスの目安を使う）。</summary>
    /// <param name="alias">対象の別名。</param>
    /// <returns>解決したパス。 どちらも解決できない場合は空文字。</returns>
    /// <remarks>
    /// <b>shell コマンドを優先する理由</b>: プロファイル直下のフォルダは OneDrive などへ移動でき、
    /// パスの組み立てでは実際の場所にならない（<c>shell:My Pictures</c> は移動を吸収する）。<br/>
    /// <b>既定パスの目安へ落とす理由</b>: shell コマンドが無効・空のときも <c>{...}</c> を展開できるようにする
    /// （設定ページの「既定パスの目安」に入力した値を使う）。
    /// </remarks>
    public static string ResolveAlias(FolderAlias alias)
    {
        ArgumentNullException.ThrowIfNull(alias);

        var shell = ResolveShell(alias.Target);
        return shell.Length > 0 ? shell : ResolveTarget(alias.Path);
    }

    /// <summary>shell コマンドが有効かどうかを判定する。</summary>
    /// <param name="command"><c>shell:</c> で始まる指定。</param>
    /// <returns>名前が分かり、実在のフォルダへ解決できた場合は <see langword="true"/>。</returns>
    public static bool IsValidShellCommand(string? command) => ResolveShell(command).Length > 0;

    /// <summary>shell コマンド（<c>shell:My Pictures</c> など）を実在のフォルダのパスへ解決する。</summary>
    /// <param name="command">shell コマンド。 名前の後ろへサブフォルダを続けられる。</param>
    /// <returns>解決したパス。 shell コマンドでない・名前が分からない・解決できない場合は空文字。</returns>
    public static string ResolveShell(string? command)
    {
        var text = command?.Trim() ?? "";
        if (text.Length == 0 || !text.StartsWith(ShellPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return "";
        }

        var inner = text[ShellPrefix.Length..].Trim();
        var innerSeparator = inner.IndexOfAny(s_separators);
        var shellName = (innerSeparator > 0 ? inner[..innerSeparator] : inner).Trim();
        var shellRest = innerSeparator > 0 ? inner[innerSeparator..] : "";

        if (!s_shellFolders.TryGetValue(shellName, out var mapped))
        {
            return "";
        }

        var shellPath = ResolveTarget(mapped);
        return shellPath.Length == 0
            ? ""
            : TrimTrailingSeparator(shellPath + shellRest.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>展開先の指定を実際のフォルダのパスへ解決する。</summary>
    /// <param name="target">
    /// シェルの名前（<c>shell:My Pictures\Screenshots</c> など）、<c>%USERPROFILE%\Pictures</c> のような環境変数入りのパス、
    /// Windows の既知フォルダ名（<c>Downloads</c> など）、<see cref="Environment.SpecialFolder"/> の名前（<c>MyPictures</c> など）。
    /// </param>
    /// <returns>解決したパス（末尾の区切りを除く）。 空の指定、または解決できない場合は空文字。</returns>
    /// <remarks>
    /// <b>解決の順序</b>: <c>shell:</c> の名前 → 環境変数の展開 → 既知フォルダ名 / <see cref="Environment.SpecialFolder"/> の名前
    /// （手書きの場合）→ プロファイル直下の名前を実際の場所へ寄せる。<br/>
    /// <b>shell: を使う理由</b>: プロファイル直下のフォルダは OneDrive などへ移動できるため、
    /// <c>%USERPROFILE%\Pictures</c> のようなパスの組み立てでは実際の場所にならない（存在しないキーになる）。
    /// シェル フォルダ（<c>shell:My Pictures</c> など）は移動を吸収して実際の場所を返す。<br/>
    /// <b>未定義の環境変数</b>: 展開できない変数が残る場合は空文字（解決できない）を返す。
    /// 存在しないフォルダとして扱われ、設定ページの枠が赤くなるため誤りに気付ける。
    /// </remarks>
    public static string ResolveTarget(string? target)
    {
        var text = target?.Trim() ?? "";
        if (text.Length == 0)
        {
            return "";
        }

        // 1) shell: 名前はシェル フォルダ（実在の場所）へ置き換える（後ろのサブフォルダも続く）
        if (text.StartsWith(ShellPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return ResolveShell(text);
        }

        // 2) 環境変数を展開する（未定義の変数が残ったら解決しない）
        var expanded = text.Contains('%', StringComparison.Ordinal) ? Environment.ExpandEnvironmentVariables(text) : text;
        if (expanded.Contains('%', StringComparison.Ordinal))
        {
            return "";
        }

        // 3) 名前で始まる場合はフォルダへ置き換える（手書きの MyPictures なども受け付ける）
        var resolved = ResolveNamedPrefix(expanded);

        // 4) プロファイル直下の名前は実際の場所（OneDrive などへ移動されうる）へ寄せる
        resolved = RelocateProfileFolder(resolved);

        // 5) 区切りの表記を Windows へ揃え、末尾の区切りを除く
        return TrimTrailingSeparator(resolved.Replace('/', Path.DirectorySeparatorChar));
    }

    /// <summary>先頭の区切りまでを名前として解決し、残りのサブフォルダを繋ぐ。</summary>
    /// <param name="text">解決する指定（環境変数を展開済み）。</param>
    /// <returns>解決したパス。 名前でなければ入力をそのまま返す。</returns>
    private static string ResolveNamedPrefix(string text)
    {
        var separator = text.IndexOfAny(s_separators);
        var head = separator > 0 ? text[..separator] : text;
        var rest = separator > 0 ? text[separator..] : "";

        if (WinKnownFolder.FindPath(head) is { Length: > 0 } knownPath)
        {
            return TrimTrailingSeparator(knownPath) + rest;
        }

        if (EnumCanonical.TryParse(head, out Environment.SpecialFolder folder))
        {
            var folderPath = Environment.GetFolderPath(folder);
            if (!string.IsNullOrEmpty(folderPath))
            {
                return TrimTrailingSeparator(folderPath) + rest;
            }
        }

        return text;
    }

    /// <summary>プロファイル直下の名前（Desktop / Pictures など）を実際の場所へ寄せる。</summary>
    /// <param name="path">解決するパス。</param>
    /// <returns>実際の場所へ寄せたパス。 対象でなければ入力をそのまま返す。</returns>
    /// <remarks>環境変数の展開だけでは、OneDrive などへ移動したフォルダの実際の場所にならない。</remarks>
    private static string RelocateProfileFolder(string path)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (profile.Length == 0 || !Path.IsPathRooted(path))
        {
            return path;
        }

        var relative = Path.GetRelativePath(profile, path);
        if (Path.IsPathRooted(relative) || relative.StartsWith("..", StringComparison.Ordinal))
        {
            return path;
        }

        var separator = relative.IndexOfAny(s_separators);
        var head = separator > 0 ? relative[..separator] : relative;
        var rest = separator > 0 ? relative[separator..] : "";

        if (string.Equals(head, "Downloads", StringComparison.OrdinalIgnoreCase))
        {
            return WinKnownFolder.FindPath("Downloads") is { Length: > 0 } downloads
                ? TrimTrailingSeparator(downloads) + rest
                : path;
        }

        if (s_profileFolders.TryGetValue(head, out var folder))
        {
            var folderPath = Environment.GetFolderPath(folder);
            if (!string.IsNullOrEmpty(folderPath))
            {
                return TrimTrailingSeparator(folderPath) + rest;
            }
        }

        return path;
    }

    /// <summary>パスを環境変数表記へ短くする（画面に出す目安用。 解決には使わない）。</summary>
    /// <param name="path">短くするパス（解決済みの絶対パス）。</param>
    /// <returns>
    /// 環境変数で置き換えた表記（<c>%USERPROFILE%\Pictures</c> など）。 どの変数にも当てはまらなければ入力をそのまま返す。
    /// </returns>
    /// <remarks>
    /// <b>表示専用である理由</b>: 設定ページの「既定パスの目安」は利用者が場所を確かめるための値であり、
    /// 保存・解決には使わない。 実パスのままだと利用者名が入って長く、別の PC の値と見比べにくい。
    /// 短い表記でも同じ場所を指すことが分かるよう、環境変数の値を<b>長いものから</b>照合する。
    /// </remarks>
    public static string ShortenPath(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        var candidates = s_variableNames
            .Select(name => (Name: name, Value: Environment.GetEnvironmentVariable(name)?.TrimEnd(s_separators)))
            .Where(candidate => !string.IsNullOrEmpty(candidate.Value))
            .OrderByDescending(candidate => candidate.Value!.Length);

        foreach (var (name, value) in candidates)
        {
            if (string.Equals(path, value, StringComparison.OrdinalIgnoreCase))
            {
                return $"%{name}%";
            }

            if (path.Length > value!.Length
                && path.StartsWith(value, StringComparison.OrdinalIgnoreCase)
                && s_separators.Contains(path[value.Length]))
            {
                return $"%{name}%{path[value.Length..]}";
            }
        }

        return path;
    }

    /// <summary>パスの末尾の区切りを除く（ドライブのルートは残す）。</summary>
    /// <param name="path">対象のパス。</param>
    /// <returns>末尾の区切りを除いたパス。</returns>
    /// <remarks>別名の後ろへ <c>\SaveEvidence</c> を書いたときに区切りが重ならないようにする。</remarks>
    private static string TrimTrailingSeparator(string path)
    {
        var root = Path.GetPathRoot(path) ?? "";
        var trimmed = path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return trimmed.Length < root.Length ? path : trimmed;
    }
}
