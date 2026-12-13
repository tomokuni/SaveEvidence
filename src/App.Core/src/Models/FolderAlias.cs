using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace EsUtil.SaveEvidence.App.Core.Models;

/// <summary>保存先フォルダのパスで <c>{名前}</c> として使える別名（1 件）。</summary>
/// <remarks>
/// <b>使い方</b>: <see cref="Name"/> と <see cref="Aliases"/> のどれも、<c>{...}</c> で囲んで保存先フォルダへ書ける
/// （例: <c>{MyPictures}\SaveEvidence</c>）。<br/>
/// <b>展開先</b>: <see cref="Target"/>（shell コマンド）を優先し、解決できない（無効・空の）ときだけ
/// <see cref="Path"/>（既定パスの目安）を使う。 解決の規則は
/// <see cref="Services.FolderAliasResolver"/> が単一所有する。<br/>
/// <b>設定での編集</b>: 一覧は設定ファイル（<c>FolderAliases</c>）と設定ページの表で追加・編集・削除できる。
/// </remarks>
public sealed partial class FolderAlias : ObservableObject
{
    /// <summary>別名の入力欄が区切りとして扱う文字。</summary>
    private static readonly char[] s_aliasSeparators = [',', '、', ';'];

    /// <summary>名前（<c>{名前}</c> の主の表記）を取得または設定する。</summary>
    [ObservableProperty]
    private string _name = "";

    /// <summary>展開先の shell コマンド（<c>shell:My Pictures</c> など）を取得または設定する。</summary>
    /// <remarks>
    /// 有効な shell コマンドのときは <see cref="Path"/> を使わない（表の「既定パスの目安」は入力できず、
    /// 設定ファイルにも記録しない）。 無効・空のときは <see cref="Path"/> を展開に使う。
    /// </remarks>
    [ObservableProperty]
    private string _target = "";

    /// <summary>shell コマンドが無効なときに展開へ使うパス（既定パスの目安）を取得または設定する。</summary>
    /// <value>shell コマンドが有効なときは <see langword="null"/>（設定ファイルへ記録しない）。</value>
    /// <remarks>
    /// 設定ページの「既定パスの目安」の入力欄と対応する。 環境変数入りのパス・
    /// <see cref="Environment.SpecialFolder"/> の名前・名前 + サブフォルダを書ける。
    /// </remarks>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Path
    {
        get => field;
        set
        {
            if (!SetProperty(ref field, value))
            {
                return;
            }

            OnPropertyChanged(nameof(PathDisplayText));
        }
    }

    /// <summary><see cref="Path"/> を入力できるかどうか（shell コマンドが無効なときだけ編集できる）。</summary>
    [JsonIgnore]
    public bool IsPathEditable => !Services.FolderAliasResolver.IsValidShellCommand(Target);

    /// <summary><see cref="Path"/> を入力できないかどうか（表の入力欄の IsEnabled 用）。</summary>
    [JsonIgnore]
    public bool IsPathReadOnly => !IsPathEditable;

    /// <summary>表の「既定パスの目安」に出す文字列を取得する。</summary>
    /// <value>
    /// shell コマンドが有効なときは解決結果を環境変数表記へ短くした文字列。 無効なときは空
    /// （その欄は <see cref="Path"/> の入力欄になる）。
    /// </value>
    [JsonIgnore]
    public string PathDisplayText
    {
        get
        {
            var resolved = Services.FolderAliasResolver.ResolveShell(Target);
            return resolved.Length == 0 ? "" : Services.FolderAliasResolver.ShortenPath(resolved);
        }
    }

    /// <summary>shell コマンドが変わったときに、表の「既定パスの目安」の状態を作り直す。</summary>
    /// <param name="value">新しい shell コマンド。</param>
    /// <remarks>
    /// <b>有効になったら <see cref="Path"/> を捨てる</b>: 使わない値であり、設定ファイルにも記録しない。
    /// </remarks>
    partial void OnTargetChanged(string value)
    {
        if (Services.FolderAliasResolver.IsValidShellCommand(value))
        {
            Path = null;
        }

        OnPropertyChanged(nameof(IsPathEditable));
        OnPropertyChanged(nameof(IsPathReadOnly));
        OnPropertyChanged(nameof(PathDisplayText));
    }

    /// <summary>別名（<see cref="Name"/> 以外に <c>{...}</c> で使える名前）を取得または設定する。</summary>
    /// <remarks>設定ファイルでは配列として保存する（<see cref="AliasesText"/> は画面の入力欄のための表記である）。</remarks>
    public IList<string> Aliases { get; set; } = new List<string>();

    /// <summary>別名を 1 行の文字列（カンマ区切り）で取得または設定する。</summary>
    /// <value>空文字を設定した場合は別名なしになる。 空の項目と重複は捨てる。</value>
    /// <remarks>
    /// 設定ページの表は 1 つのセルで別名を編集するため、<see cref="Aliases"/> との相互変換をここで担う。
    /// </remarks>
    [JsonIgnore]
    public string AliasesText
    {
        get => string.Join(", ", Aliases);
        set
        {
            var parsed = ParseAliases(value);
            if (Aliases.SequenceEqual(parsed, StringComparer.Ordinal))
            {
                return;
            }

            Aliases = parsed;
            OnPropertyChanged();
            OnPropertyChanged(nameof(NamesText));
        }
    }

    /// <summary>名前と別名を 1 行の文字列（カンマ区切り。 先頭が名前）で取得または設定する。</summary>
    /// <value>空文字を設定した場合は名前も別名も空になる。 空の項目と重複は捨てる。</value>
    /// <remarks>
    /// <b>設定ページの表は 1 つのセルで編集する</b>: 名前と別名はどちらも <c>{...}</c> で書ける同じ種類の名前であり、
    /// 別々の欄に分けると「どちらに書くか」を利用者が決める必要がある。 先頭を名前（表の見出しに出す表記）、
    /// 残りを別名として扱う（設定ファイルの <see cref="Name"/> / <see cref="Aliases"/> は従来どおり分けて保存する）。
    /// </remarks>
    [JsonIgnore]
    public string NamesText
    {
        get => string.Join(", ", EnumerateNames());
        set
        {
            var parsed = ParseAliases(value);
            var name = parsed.Count > 0 ? parsed[0] : "";
            var aliases = parsed.Count > 1 ? parsed[1..] : [];
            if (string.Equals(Name, name, StringComparison.Ordinal)
                && Aliases.SequenceEqual(aliases, StringComparer.Ordinal))
            {
                return;
            }

            Name = name;
            Aliases = aliases;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AliasesText));
        }
    }

    /// <summary><see cref="FolderAlias"/> の新しいインスタンスを初期化する（設定の読み込み用）。</summary>
    public FolderAlias()
    {
    }

    /// <summary>名前・展開先・別名を指定して <see cref="FolderAlias"/> の新しいインスタンスを初期化する。</summary>
    /// <param name="name">名前。</param>
    /// <param name="target">展開先。</param>
    /// <param name="aliases">別名（省略可）。</param>
    public FolderAlias(string name, string target, params string[] aliases)
    {
        Name = name;
        Target = target;
        Aliases = [.. aliases];
    }

    /// <summary>この項目が受け付ける名前（<see cref="Name"/> と <see cref="Aliases"/>）を列挙する。</summary>
    /// <returns>空でない名前（前後の空白を除く）。</returns>
    /// <remarks>解決はこの並び（名前が先）で行う。</remarks>
    public IEnumerable<string> EnumerateNames()
    {
        if (!string.IsNullOrWhiteSpace(Name))
        {
            yield return Name.Trim();
        }

        foreach (var alias in Aliases)
        {
            if (!string.IsNullOrWhiteSpace(alias))
            {
                yield return alias.Trim();
            }
        }
    }

    /// <summary>1 行の表記を別名の一覧へ分解する。</summary>
    /// <param name="text">分解する表記。</param>
    /// <returns>空の項目を除き、大文字小文字を区別せずに重複を除いた別名（入力の順序を保つ）。</returns>
    private static List<string> ParseAliases(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        var result = new List<string>();
        foreach (var part in text.Split(s_aliasSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!result.Contains(part, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(part);
            }
        }

        return result;
    }
}
