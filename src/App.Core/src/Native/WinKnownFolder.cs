using System.Runtime.InteropServices;

namespace EsUtil.SaveEvidence.App.Core.Native;

/// <summary>Windows の既知フォルダのパスを取得する（<c>SHGetKnownFolderPath</c>）。</summary>
/// <remarks>
/// <b>用途</b>: <see cref="Environment.SpecialFolder"/> に名前が無いフォルダ（ダウンロード・スクリーンショットなど）や、
/// 移動されたフォルダのパスを解決するために使う（<c>shell:Downloads</c> と同じフォルダを返す）。<br/>
/// <b>SpecialFolder を使わない理由</b>: <see cref="Environment.SpecialFolder"/> は名前のあるフォルダしか扱えず、
/// <c>%USERPROFILE%\Downloads</c> の組み立てではフォルダが別のドライブへ移動されている場合に誤る
/// （利用者がダウンロード フォルダを移動していると実在しないパスになる）。<br/>
/// <b>OS の機能</b>: Windows Vista 以降の API である（本アプリの対象 OS は Windows 10 以降）。
/// </remarks>
internal static class WinKnownFolder
{
    /// <summary>名前からフォルダの ID（<c>KNOWNFOLDERID</c>）への対応。</summary>
    /// <remarks>
    /// 値は Windows SDK の <c>knownfolders.h</c> が定める GUID である（名前は保存先フォルダの別名の展開先として書ける）。<br/>
    /// <b>載せるのはプロファイルの外へ移せるフォルダだけ</b>にする: <c>Downloads</c> と <c>OneDrive</c> は別のドライブへ
    /// 移動できるため、名前から解決しないと誤ったパスになる。 スクリーンショット・カメラ ロールなどの
    /// ピクチャ / ビデオの下のフォルダは、ピクチャ / ビデオのフォルダ（<see cref="Environment.SpecialFolder"/>）から
    /// 辿れるため、ここには載せない（この環境ではフォルダ ID の取得に失敗するものがある。 実測 2026-12-12）。
    /// </remarks>
    private static readonly Dictionary<string, Guid> s_folderIds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Downloads"] = new("374DE290-123F-4565-9164-39C4925E467B"),
        ["OneDrive"] = new("A52BBA46-E9E1-435F-B3D9-28DAA648C0F6"),
    };

    /// <summary>名前に対応する既知フォルダのパスを取得する。</summary>
    /// <param name="name">フォルダの名前（<c>Downloads</c> など。 大文字小文字は区別しない）。</param>
    /// <returns>フォルダのパス。 名前を知らない場合、または取得できなかった場合は null。</returns>
    public static string? FindPath(string name)
    {
        if (!s_folderIds.TryGetValue(name, out var id))
        {
            return null;
        }

        var result = SHGetKnownFolderPath(ref id, 0, IntPtr.Zero, out var pointer);
        if (result < 0 || pointer == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(pointer);
        }
        finally
        {
            Marshal.FreeCoTaskMem(pointer);
        }
    }

    /// <summary>既知フォルダのパスを取得する。</summary>
    /// <param name="id">フォルダの ID（<c>KNOWNFOLDERID</c>）。</param>
    /// <param name="flags">取得のフラグ（0 は既定）。</param>
    /// <param name="token">ユーザー トークン（0 は現在のユーザー）。</param>
    /// <param name="path">取得したパス（<c>CoTaskMemFree</c> で解放する）。</param>
    /// <returns>0 以上の場合は成功（<c>HRESULT</c>）。</returns>
    /// <remarks>返された文字列は呼び出し側が解放する（<see cref="Marshal.FreeCoTaskMem(IntPtr)"/>）。</remarks>
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);
}
