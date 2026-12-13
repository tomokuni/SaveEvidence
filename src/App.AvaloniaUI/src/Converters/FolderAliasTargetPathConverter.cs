using System.Globalization;
using Avalonia.Data.Converters;
using EsUtil.SaveEvidence.App.Core.Services;

namespace EsUtil.SaveEvidence.App.AvaloniaUI.Converters;

/// <summary>別名の展開先（<c>shell:</c> の名前や環境変数入りのパス）を実際のフォルダのパスへ変換する。</summary>
/// <remarks>
/// <b>設定ページの「既定パスの目安」列</b>に使う。 展開先の指定（<c>shell:My Pictures</c> など）はそのままでは
/// どのフォルダか分からないため、解決した実際のパスを表へ出す（OneDrive などへ移動していても実際の場所が見える）。<br/>
/// 解決の規則は <see cref="FolderAliasResolver"/>（App.Core）が単一所有する。
/// </remarks>
public sealed class FolderAliasTargetPathConverter : IValueConverter
{
    /// <summary>解決できない場合に出す文字列。</summary>
    public const string UnresolvedText = "(解決できません)";

    /// <inheritdoc/>
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string target || string.IsNullOrWhiteSpace(target))
        {
            return "";
        }

        var resolved = FolderAliasResolver.ResolveTarget(target);
        return resolved.Length == 0 ? UnresolvedText : resolved;
    }

    /// <inheritdoc/>
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
