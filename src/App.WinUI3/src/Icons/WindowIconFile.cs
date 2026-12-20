using EsUtil.Platform.Core.Svg;
using EsUtil.Platform.Core;
using EsUtil.SaveEvidence.App.Core.Icons;
using EsUtil.SaveEvidence.App.Core.Services;

namespace EsUtil.SaveEvidence.App.WinUI3.Icons;

/// <summary>ウィンドウ（タスク バー）アイコンを ICO として書き出す。</summary>
/// <remarks>
/// <b>書き出す理由</b>: WinUI 3 の <c>AppWindow.SetIcon</c> は<b>アイコン ファイルのパス</b>しか受け付けず、<br/>
/// 実行時に作った画素を直接渡せない。 他の UI 版と同じ SVG（共有の Fluent アイコン）から<br/>
/// <b>複数サイズの ICO</b> を組み立てて一時ファイルへ書き、そのパスを渡す。<br/>
/// <br/>
/// <b>画素の作り方</b>: 表示ツリーに依存しない <see cref="SvgPathRasterizer"/> が形状から作る<br/>
/// （表示要素を画面外で描画して読み戻す方法は、要素が表示ツリーに載っていることを要求し、起動直後の<br/>
/// タイミングに依存する）。<br/>
/// <br/>
/// <b>ICO の形式</b>: 各エントリの画像データを PNG で持つ形式（Windows Vista 以降が対応）。<br/>
/// 32bpp の DIB を自前で組み立てるより単純で、透過もそのまま保持できる。 PNG の符号化は <see cref="EsImageCodec.Encode"/>（WIC）が担う。<br/>
/// <br/>
/// <b>失敗時</b>: 書き出せない場合は空文字を返す（アイコンが既定のままでもアプリは動作する）。
/// </remarks>
internal static class WindowIconFile
{
    /// <summary>ICO に含めるサイズ（ピクセル）。</summary>
    /// <remarks>タスク バー・Alt+Tab・大きいアイコン表示のそれぞれで必要になるサイズを揃える。</remarks>
    private static readonly int[] s_sizes = [16, 20, 24, 32, 40, 48, 64, 256];

    /// <summary>アイコンの色（<c>0xAARRGGBB</c>）。</summary>
    private const uint IconArgb = 0xFF000000;

    /// <summary>一度だけ書き出した結果（パス。 失敗した場合は空文字）。</summary>
    private static string? s_path;

    /// <summary>ウィンドウ アイコンのファイルを用意し、そのパスを取得する。</summary>
    /// <returns>ICO ファイルの絶対パス。 書き出せない場合は空文字。</returns>
    /// <remarks>
    /// 2 回目以降は同じパスを返す（起動時に 1 回だけ書き出す）。<br/>
    /// WIC の API は非同期だが、呼び出し元は起動時の UI スレッドであるため、本メソッドは<br/>
    /// 専用のスレッドへ隔離して待つ（UI の同期コンテキストで待つとデッドロックする）。
    /// </remarks>
    public static string Ensure()
    {
        if (s_path is not null)
        {
            return s_path;
        }

        try
        {
            var directory = AppIdentity.TempFolder;
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, "app-icon.ico");
            File.WriteAllBytes(path, Task.Run(Build).GetAwaiter().GetResult());
            s_path = path;
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // 書き出せなくてもアプリは動作する（アイコンが既定のままになるだけ）
            s_path = string.Empty;
        }

        return s_path;
    }

    /// <summary>複数サイズの ICO を組み立てる。</summary>
    /// <returns>ICO のバイト列。</returns>
    /// <remarks>画素の展開と PNG の符号化・ICO の組み立ては EsUtil の <see cref="SvgIconFile.CreateIco"/> が単一所有する。</remarks>
    private static byte[] Build()
    {
        var figures = SvgPathParser.Parse(AppIcons.Source.Load(AppIdentity.IconFileName).PathData[0]);
        return SvgIconFile.CreateIco(figures, s_sizes, IconArgb);
    }
}