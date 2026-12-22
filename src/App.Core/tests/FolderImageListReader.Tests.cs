using EsUtil.SaveEvidence.App.Core.Services;
using Xunit;

namespace EsUtil.SaveEvidence.App.Core.Tests;

/// <summary><see cref="FolderImageListReader"/> の一覧抽出を検証する。</summary>
public class FolderImageListReaderTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("SaveEvidenceFolderReader").FullName;

    /// <inheritdoc/>
    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
            // テスト終了時の削除競合だけを無視し、テストの結果を変更しない。
        }
        GC.SuppressFinalize(this);
    }

    /// <summary>画像だけを名前順に列挙し、注釈の付随ファイルを除外する。</summary>
    [Fact]
    internal void Read_画像だけを昇順に列挙する()
    {
        File.WriteAllText(Path.Combine(_folder, "b.png"), "b");
        File.WriteAllText(Path.Combine(_folder, "A.jpg"), "a");
        File.WriteAllText(Path.Combine(_folder, "note.txt"), "note");
        File.WriteAllText(Path.Combine(_folder, "A.annotations.json"), "{}");

        var files = FolderImageListReader.Read(_folder, isSortAscending: true);

        Assert.Equal(
            [Path.Combine(_folder, "A.jpg"), Path.Combine(_folder, "b.png")],
            files);
    }

    /// <summary>降順を指定すると名前の逆順を返す。</summary>
    [Fact]
    internal void Read_降順を返す()
    {
        File.WriteAllText(Path.Combine(_folder, "a.png"), "a");
        File.WriteAllText(Path.Combine(_folder, "b.png"), "b");

        var files = FolderImageListReader.Read(_folder, isSortAscending: false);

        Assert.Equal(
            [Path.Combine(_folder, "b.png"), Path.Combine(_folder, "a.png")],
            files);
    }

    /// <summary>存在しないフォルダーは空の一覧を返す。</summary>
    [Fact]
    internal void Read_存在しないフォルダーは空を返す()
        => Assert.Empty(FolderImageListReader.Read(Path.Combine(_folder, "missing"), isSortAscending: true));
}
