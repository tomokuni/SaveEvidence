using System.Reflection;
using System.Text.Json;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core.Input;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="Settings"/> の全プロパティが設定ファイルへ往復し、変更を通知することを検証する。</summary>
/// <remarks>
/// <b>全項目を対象にする理由</b>: 設定は数が多く、項目を追加したときに「保存されない」「変更が動作へ伝わらない」
/// 取りこぼしが起きやすい。 プロパティを並べた一覧を手で持たず、<see cref="Settings"/> の公開プロパティを
/// リフレクションで列挙して検証する（項目を追加すれば自動で対象になる）。<br/>
/// <b>ファイルへは書き込まない</b>（保存先は利用者の実設定に固定されているため、JSON の往復だけで検証する）。
/// </remarks>
public class SettingsRoundTripTests
{
    /// <summary>設定ファイルへ書き出す公開プロパティ（読み書きでき、インデクサーでないもの）。</summary>
    private static readonly PropertyInfo[] s_properties =
    [
        .. typeof(Settings)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.CanRead && property.CanWrite && property.GetIndexParameters().Length == 0),
    ];

    [Fact]
    internal void 直列化_全プロパティがキーとして現れる()
    {
        var json = Serialize(new Settings());

        Assert.NotEmpty(s_properties);
        var settings = new Settings();
        Assert.All(s_properties, property =>
        {
            // null の項目は設定ファイルへ記録しない（既定の別名の「既定パスの目安」など）
            if (property.GetValue(settings) is null)
            {
                return;
            }

            Assert.Contains($"\"{property.Name}\"", json, StringComparison.Ordinal);
        });
    }

    [Fact]
    internal void 直列化_全プロパティが往復で保持される()
    {
        // 既定値 → JSON → Settings → JSON が一致する（全項目が読み書きできる）
        var first = Serialize(new Settings());

        var options = CreateOptions();
        var restored = JsonSerializer.Deserialize(first, options.GetTypeInfo<Settings>());
        Assert.NotNull(restored);

        Assert.Equal(first, Serialize(restored!));
    }

    [Fact]
    internal void 全プロパティは設定が変わったことを通知する()
    {
        // 設定ページはこの通知で保存と画面の追随を行う（通知が無い項目は、変えても何も起きない）
        foreach (var property in s_properties)
        {
            var settings = new Settings();
            var changed = new List<string?>();
            settings.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

            property.SetValue(settings, CreateAlternative(property.PropertyType, property.GetValue(settings)));

            Assert.Contains(property.Name, changed);
        }
    }

    /// <summary>指定した型の「現在値と異なる値」を作る。</summary>
    /// <param name="type">プロパティの型。</param>
    /// <param name="current">現在値。</param>
    /// <returns>現在値と異なる値。</returns>
    /// <remarks>
    /// <b>未知の型は失敗させる理由</b>: 設定へ新しい型の項目を足したときに、その項目の検証を足し忘れたまま
    /// 通してしまわないようにする（対応する値をここへ足す）。
    /// </remarks>
    private static object? CreateAlternative(Type type, object? current)
    {
        if (type == typeof(string))
        {
            return "probe";
        }

        if (type == typeof(bool))
        {
            return !(bool)(current ?? false);
        }

        if (type == typeof(int))
        {
            return (int)(current ?? 0) + 1;
        }

        if (type == typeof(double))
        {
            return (double)(current ?? 0d) + 1;
        }

        if (type == typeof(EsRectInt?))
        {
            return new EsRectInt(11, 12, 13, 14);
        }

        if (type == typeof(HotKeySetting))
        {
            return new HotKeySetting(HotKeyModifiers.Control, EsKey.A);
        }

        if (type == typeof(FolderAliasCollection))
        {
            return new FolderAliasCollection([new FolderAlias("Probe", "Probe")]);
        }

        if (type.IsEnum)
        {
            // 現在値と異なるメンバー（先頭以外を選ぶ）
            var values = Enum.GetValues(type).Cast<object>().ToArray();
            return values.FirstOrDefault(value => !Equals(value, current)) ?? values[0];
        }

        Assert.Fail($"設定の検証に未対応の型です: {type.FullName}");
        return null;
    }

    /// <summary>設定を JSON へ直列化する。</summary>
    /// <param name="settings">対象の設定。</param>
    /// <returns>生成した JSON。</returns>
    private static string Serialize(Settings settings)
        => JsonSerializer.Serialize(settings, CreateOptions().GetTypeInfo<Settings>());

    /// <summary>ソース生成の型情報を使う JSON オプションを作る。</summary>
    /// <returns>読み取り専用にしたオプション。</returns>
    private static JsonSerializerOptions CreateOptions()
    {
        var options = SettingsService.CreateJsonOptions(TestSettingsJsonContext.Default);
        options.MakeReadOnly();
        return options;
    }
}
