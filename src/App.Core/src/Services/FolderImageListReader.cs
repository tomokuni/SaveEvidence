using EsUtil.Feature.Annotation;
using EsUtil.Platform.Core;
using EsUtil.Platform.Core.Imaging;

namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>保存フォルダに表示する画像ファイル一覧を列挙する共通処理。</summary>
public static class FolderImageListReader
{
    /// <summary>画像ファイルを列挙して名前順へ並べる。</summary>
    /// <param name="folderPath">保存フォルダ。 null または存在しない場合は空の一覧を返す。</param>
    /// <param name="isSortAscending">名前の昇順の場合は true、降順の場合は false。</param>
    /// <returns>画像ファイルの絶対パス一覧。</returns>
    public static IReadOnlyList<string> Read(string? folderPath, bool isSortAscending)
    {
        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
        {
            return [];
        }

        try
        {
            var files = Directory
                .EnumerateFiles(folderPath)
                .Where(path => EsImageFileExtensions.IsImageFile(path) && !AnnotationCore.IsCompanionFile(path))
                .ToList();

            files.Sort(StringComparer.OrdinalIgnoreCase);
            if (!isSortAscending)
            {
                files.Reverse();
            }

            return files;
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // フォルダーの削除・アクセス拒否などの経路では一覧を空として扱い、ページの操作を継続する。
            return [];
        }
    }
}
