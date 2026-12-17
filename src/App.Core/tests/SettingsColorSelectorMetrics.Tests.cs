using EsUtil.SaveEvidence.App.Core.Services;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="SettingsColorSelectorMetrics"/> の幅の決め方を検証するテスト。</summary>
public class SettingsColorSelectorMetricsTests
{
    /// <summary>色名の基準が、代表色の最も長い語へ不透明度を付けた文字列になることを検証する。</summary>
    [Fact]
    public void 代表色の最も長い色名へ不透明度を付ける()
    {
        Assert.EndsWith(SettingsColorSelectorMetrics.OpacitySuffix, SettingsColorSelectorMetrics.NameReferenceText, StringComparison.Ordinal);
        Assert.Equal(11, SettingsColorSelectorMetrics.NameReferenceText.Length); // 6 文字（最薄ベージュ）+ "+100%"
    }

    /// <summary>幅が、カラーコードと色名の広いほう + 四角と展開ボタンの分になることを検証する。</summary>
    [Fact]
    public void 幅は広いほうの実寸へ余白を足す()
    {
        // 1 文字 10 DIP のフォントとみなす（カラーコード 9 文字 = 90 DIP、色名 11 文字 = 110 DIP の広いほう）
        static double Advance(string text) => text.Length * 10.0;

        var width = SettingsColorSelectorMetrics.ResolveWidth(Advance);

        Assert.Equal(110 + 72, width);
    }

    /// <summary>色名のほうが広ければ色名の実寸で決まることを検証する。</summary>
    [Fact]
    public void 幅は色名が広ければ色名で決まる()
    {
        // 色名の基準の文字列だけを他の 2 倍で測る（プロポーショナル フォントを模す）
        Func<string, double> advance = text => text == SettingsColorSelectorMetrics.NameReferenceText ? 200.0 : 90.0;

        var width = SettingsColorSelectorMetrics.ResolveWidth(advance);

        Assert.Equal(200 + 72, width);
    }

    /// <summary>測る関数が null の場合は例外になることを検証する。</summary>
    [Fact]
    public void 測る関数がnullの場合は例外になる()
        => Assert.Throws<ArgumentNullException>(() => SettingsColorSelectorMetrics.ResolveWidth(null!));
}
