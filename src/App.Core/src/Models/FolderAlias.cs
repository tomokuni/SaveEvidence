using System.Text.Json.Serialization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace EsUtil.SaveEvidence.App.Core.Models;

/// <summary>保存先フォルダのパスで <c>{名前}</c> として使える別名（1 件）。</summary>
/// <remarks>
/// <b>使い方</b>: <see cref="Name"/> と <see cref="Aliases"/> のどれも、<c>{...}</c> で囲んで保存先フォルダへ書ける
/// （例: <c>{MyPictures}\SaveEvidence</c>）。<br/>
/// <b>展開先</b>: <see cref="Target"/> が決める。 <see cref="Environment.SpecialFolder"/> の名前（<c>MyPictures</c> 等）か、
/// <c>%USERPROFILE%\Downloads</c> のような環境変数入りのパスを書ける（解決は
/// <see cref="Services.FolderAliasResolver.ResolveTarget"/> が単一所有する）。<br/>
/// <b>設定での編集</b>: 一覧は設定ファイル（<c>FolderAliases</c>）と設定ページの表で追加・編集・削除できる。
/// </remarks>
public sealed partial class FolderAlias : ObservableObject
{
    /// <summary>別名の入力欄が区切りとして扱う文字。</summary>
    private static readonly char[] s_aliasSeparators = [',', '、', ';'];

    /// <summary>名前（<c>{名前}</c> の主の表記）を取得または設定する。</summary>
    [ObservableProperty]
    private string _name = "";

    /// <summary>展開先（<see cref="Environment.SpecialFolder"/> の名前、または環境変数入りのパス）を取得または設定する。</summary>
    [ObservableProperty]
    private string _target = "";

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
