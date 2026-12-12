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
/// <b>展開先の書き方</b>: <see cref="Environment.SpecialFolder"/> の名前（<c>MyPictures</c> など）を優先し、
/// そうでなければ環境変数（<c>%USERPROFILE%</c> など）を展開したパスとして扱う。
/// </remarks>
public static class FolderAliasResolver
{
    /// <summary>展開先の指定を区切る文字（<c>MyPictures\Screenshots</c> のような「名前 + サブフォルダ」を分解する）。</summary>
    private static readonly char[] s_separators = ['\\', '/'];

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
            var target = ResolveTarget(alias.Target);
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

    /// <summary>展開先の指定を実際のフォルダのパスへ解決する。</summary>
    /// <param name="target">
    /// 既知フォルダの名前・<see cref="Environment.SpecialFolder"/> の名前、または環境変数入りのパス。
    /// <c>MyPictures\Screenshots</c> のように名前の後ろへサブフォルダを続けられる。
    /// </param>
    /// <returns>解決したパス（末尾の区切りを除く）。 空の指定、または解決結果が空の場合は空文字。</returns>
    /// <remarks>
    /// <b>解決の順序</b>: Windows の既知フォルダ（<c>Downloads</c> / <c>OneDrive</c> など）→
    /// <see cref="Environment.SpecialFolder"/> の名前（<c>MyPictures</c> など）→ 環境変数入りのパス。<br/>
    /// <b>名前を先に見る理由</b>: <c>MyPictures</c> のような名前はそのままでは存在しない相対パスであり、
    /// 環境変数の展開では解決できない。<br/>
    /// <b>名前 + サブフォルダ</b>: 先頭の区切りまでを名前として解決し、残りをそのまま繋ぐ
    /// （<c>MyPictures</c> が OneDrive へ移動していても、その下の <c>Screenshots</c> は同じ場所にできる）。<br/>
    /// <b>見つからないフォルダ</b>: 定義されていない名前（取得結果が空のもの）は、環境変数入りのパスとして扱う
    /// （解決できない場合は指定がそのまま残り、誤りに気付ける）。
    /// </remarks>
    public static string ResolveTarget(string? target)
    {
        var text = target?.Trim() ?? "";
        if (text.Length == 0)
        {
            return "";
        }

        var separator = text.IndexOfAny(s_separators);
        if (separator > 0)
        {
            var head = ResolveSingle(text[..separator]);
            if (!string.IsNullOrEmpty(head))
            {
                // 区切りは Windows の表記（\）へ揃える（設定に / を書いても解決結果を 1 つの表記にする）
                var rest = text[separator..].Replace('/', Path.DirectorySeparatorChar);
                return TrimTrailingSeparator(TrimTrailingSeparator(head) + rest);
            }
        }

        return ResolveSingle(text);
    }

    /// <summary>1 つの名前（またはパス）を解決する。</summary>
    /// <param name="text">解決する名前（前後の空白を除いたもの）。</param>
    /// <returns>解決したパス。 解決できない場合は空文字。</returns>
    private static string ResolveSingle(string text)
    {
        if (WinKnownFolder.FindPath(text) is { Length: > 0 } knownPath)
        {
            return TrimTrailingSeparator(knownPath);
        }

        if (EnumCanonical.TryParse(text, out Environment.SpecialFolder folder))
        {
            var folderPath = Environment.GetFolderPath(folder);
            if (!string.IsNullOrEmpty(folderPath))
            {
                return TrimTrailingSeparator(folderPath);
            }
        }

        return TrimTrailingSeparator(Environment.ExpandEnvironmentVariables(text));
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
