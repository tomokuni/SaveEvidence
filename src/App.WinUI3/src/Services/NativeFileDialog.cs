using System.Runtime.InteropServices;

namespace EsUtil.SaveEvidence.App.WinUI3.Services;

/// <summary>エクスプローラー形式のファイルを開くダイアログ（既定のフォルダを指定できる）。</summary>
/// <remarks>
/// <b>WinRT の <c>FileOpenPicker</c> は既定のフォルダを指定できない</b>（<c>SuggestedStartLocation</c> は
/// ライブラリ単位のみ）。 保存フォルダを既定にするため、COM の <c>IFileOpenDialog</c> を直接使う。<br/>
/// <b>オーナー ウィンドウは必須</b>: デスクトップ アプリでは指定しないとダイアログが出ない（実測 2026-11-20）。<br/>
/// <b>COM の相互運用は <c>[ComImport]</c> / RCW を使わず、vtable を直接呼ぶ</b>: WinUI 3 の配布物 (AOT) では
/// <c>[ComImport]</c> インターフェースのキャストが <c>CsWinRT1033</c> / <c>IL2050</c> / <c>IL2072</c> で拒否される
/// （実測 2026-11-30: <c>publish_WinUI3.bat</c> の AOT が失敗した）。 vtable の呼び出しは AOT でも安全である。
/// </remarks>
internal static class NativeFileDialog
{
    /// <summary>取り消しを表す HRESULT（<c>ERROR_CANCELLED</c>）。</summary>
    private const int CancelledHResult = unchecked((int)0x800704C7);

    /// <summary>インプロセス サーバーで COM オブジェクトを作る（<c>CLSCTX_INPROC_SERVER</c>）。</summary>
    private const uint ClsCtxInProcServer = 0x1;

    /// <summary>ファイル システムのパスを表す表示名（<c>SIGDN_FILESYSPATH</c>）。</summary>
    private const uint SigdnFileSysPath = 0x80058000;

    /// <summary>ファイルを開くダイアログの CLSID（<c>CLSID_FileOpenDialog</c>）。</summary>
    private static readonly Guid s_fileOpenDialogClsid = new("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7");

    /// <summary><c>IFileOpenDialog</c> の IID。</summary>
    private static readonly Guid s_iidFileOpenDialog = new("d57c7288-d4ad-4768-be02-9d969532d960");

    /// <summary><c>IShellItem</c> の IID。</summary>
    private static readonly Guid s_iidShellItem = new("43826d1e-e718-42ee-bc55-a1e261c37bfe");

    /// <summary>ファイルを 1 つ選ぶダイアログを表示する。</summary>
    /// <param name="owner">オーナー ウィンドウのハンドル。</param>
    /// <param name="initialFolder">最初に開くフォルダ（存在しない場合は無視する）。</param>
    /// <param name="title">ダイアログの題名。</param>
    /// <param name="filterName">絞り込みの表示名。</param>
    /// <param name="filterPattern">絞り込みのパターン（例: <c>*.annotations.json</c>）。</param>
    /// <returns>選ばれたファイルのパス。 取り消した場合は <see langword="null"/>。</returns>
    public static unsafe string? ShowOpenFile(
        IntPtr owner, string? initialFolder, string title, string filterName, string filterPattern)
    {
        var dialog = CreateFileOpenDialog();
        try
        {
            var setOptions = (delegate* unmanaged<IntPtr, uint, int>)VtableSlot(dialog, IFileDialogSlot.SetOptions);
            _ = setOptions(
                dialog,
                (uint)(FileOpenOptions.ForceFileSystem | FileOpenOptions.FileMustExist | FileOpenOptions.NoChangeDir));

            fixed (char* titleText = title)
            {
                var setTitle = (delegate* unmanaged<IntPtr, char*, int>)VtableSlot(dialog, IFileDialogSlot.SetTitle);
                _ = setTitle(dialog, titleText);
            }

            SetFileTypes(dialog, filterName, filterPattern);

            if (!string.IsNullOrEmpty(initialFolder) && Directory.Exists(initialFolder))
            {
                SetInitialFolder(dialog, initialFolder);
            }

            var show = (delegate* unmanaged<IntPtr, IntPtr, int>)VtableSlot(dialog, IFileDialogSlot.Show);
            var hr = show(dialog, owner);
            if (hr == CancelledHResult)
            {
                return null;
            }

            if (hr != 0)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            var getResult = (delegate* unmanaged<IntPtr, IntPtr*, int>)VtableSlot(dialog, IFileDialogSlot.GetResult);
            var item = IntPtr.Zero;
            hr = getResult(dialog, &item);
            if (hr != 0)
            {
                Marshal.ThrowExceptionForHR(hr);
            }

            if (item == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                return GetDisplayName(item);
            }
            finally
            {
                Release(item);
            }
        }
        finally
        {
            Release(dialog);
        }
    }

    /// <summary>絞り込みの選択肢を設定する（「すべてのファイル」も選べるようにする）。</summary>
    /// <param name="dialog">ダイアログの COM オブジェクト。</param>
    /// <param name="filterName">絞り込みの表示名。</param>
    /// <param name="filterPattern">絞り込みのパターン。</param>
    private static unsafe void SetFileTypes(IntPtr dialog, string filterName, string filterPattern)
    {
        string[] names = [filterName, "すべてのファイル (*.*)"];
        string[] patterns = [filterPattern, "*.*"];
        var specs = stackalloc FilterSpec[names.Length];
        var allocated = new List<IntPtr>(names.Length * 2);
        try
        {
            for (var i = 0; i < names.Length; i++)
            {
                var name = Marshal.StringToCoTaskMemUni(names[i]);
                var pattern = Marshal.StringToCoTaskMemUni(patterns[i]);
                allocated.Add(name);
                allocated.Add(pattern);
                specs[i] = new FilterSpec { Name = name, Pattern = pattern };
            }

            var setFileTypes = (delegate* unmanaged<IntPtr, uint, FilterSpec*, int>)VtableSlot(
                dialog, IFileDialogSlot.SetFileTypes);
            _ = setFileTypes(dialog, (uint)names.Length, specs);
        }
        finally
        {
            foreach (var pointer in allocated)
            {
                Marshal.FreeCoTaskMem(pointer);
            }
        }
    }

    /// <summary>最初に開くフォルダを設定する。</summary>
    /// <param name="dialog">ダイアログの COM オブジェクト。</param>
    /// <param name="folder">フォルダのパス。</param>
    /// <remarks>シェル項目を作れない場合は設定しない（既定の場所で開く）。</remarks>
    private static unsafe void SetInitialFolder(IntPtr dialog, string folder)
    {
        var iid = s_iidShellItem;
        if (SHCreateItemFromParsingName(folder, IntPtr.Zero, ref iid, out var item) != 0 || item == IntPtr.Zero)
        {
            return;
        }

        try
        {
            var setFolder = (delegate* unmanaged<IntPtr, IntPtr, int>)VtableSlot(dialog, IFileDialogSlot.SetFolder);
            _ = setFolder(dialog, item);
        }
        finally
        {
            Release(item);
        }
    }

    /// <summary>シェル項目のファイル システムのパスを取得する。</summary>
    /// <param name="item">シェル項目の COM オブジェクト。</param>
    /// <returns>ファイル システムのパス。 取得できない場合は <see langword="null"/>。</returns>
    private static unsafe string? GetDisplayName(IntPtr item)
    {
        var getDisplayName = (delegate* unmanaged<IntPtr, uint, IntPtr*, int>)VtableSlot(
            item, IShellItemSlot.GetDisplayName);
        var text = IntPtr.Zero;
        if (getDisplayName(item, SigdnFileSysPath, &text) != 0 || text == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(text);
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }
    }

    /// <summary>ファイルを開くダイアログの COM オブジェクトを作る。</summary>
    /// <returns>COM オブジェクトのポインター（<c>IFileOpenDialog</c>）。</returns>
    /// <exception cref="InvalidOperationException">作れなかった場合。</exception>
    private static IntPtr CreateFileOpenDialog()
    {
        var clsid = s_fileOpenDialogClsid;
        var iid = s_iidFileOpenDialog;
        var hr = CoCreateInstance(ref clsid, IntPtr.Zero, ClsCtxInProcServer, ref iid, out var dialog);
        if (hr != 0 || dialog == IntPtr.Zero)
        {
            Marshal.ThrowExceptionForHR(hr);
            throw new InvalidOperationException("ファイル ダイアログの COM クラスを作成できませんでした。");
        }

        return dialog;
    }

    /// <summary>COM オブジェクトの vtable の指定した位置の関数ポインターを取得する。</summary>
    /// <param name="instance">COM オブジェクトのポインター。</param>
    /// <param name="slot">vtable の位置（<c>IUnknown</c> の 3 つを含めた通し番号）。</param>
    /// <returns>関数ポインター。</returns>
    private static unsafe void* VtableSlot(IntPtr instance, int slot)
        => (*(void***)instance)[slot];

    /// <summary>COM オブジェクトの参照カウントを減らす（<c>IUnknown::Release</c>）。</summary>
    /// <param name="instance">COM オブジェクトのポインター。</param>
    private static unsafe void Release(IntPtr instance)
    {
        var release = (delegate* unmanaged<IntPtr, uint>)VtableSlot(instance, 2);
        _ = release(instance);
    }

    /// <summary>ファイル ダイアログのオプション。</summary>
    [Flags]
    private enum FileOpenOptions : uint
    {
        /// <summary>ファイル システムの項目だけを対象にする。</summary>
        ForceFileSystem = 0x00000040,

        /// <summary>存在するファイルだけを選べるようにする。</summary>
        FileMustExist = 0x00001000,

        /// <summary>現在のフォルダをダイアログの結果で変えない。</summary>
        NoChangeDir = 0x00000008,
    }

    /// <summary>絞り込みの 1 件（<c>COMDLG_FILTERSPEC</c>）。</summary>
    /// <remarks>
    /// <b>文字列は自分で確保する</b>: <c>[MarshalAs]</c> で文字列を持つ構造体は vtable 呼び出しでは変換されない
    /// （変換のコードが AOT で使えることも保証されない）。
    /// </remarks>
    private struct FilterSpec
    {
        /// <summary>表示名（<c>PCWSTR</c>）。</summary>
        public IntPtr Name;

        /// <summary>パターン（<c>PCWSTR</c>）。</summary>
        public IntPtr Pattern;
    }

    /// <summary><c>IFileDialog</c> の vtable の位置（<c>IUnknown</c> の 3 つを含めた通し番号）。</summary>
    private static class IFileDialogSlot
    {
        /// <summary>ダイアログを表示する（<c>Show</c>）。</summary>
        public const int Show = 3;

        /// <summary>絞り込みを設定する（<c>SetFileTypes</c>）。</summary>
        public const int SetFileTypes = 4;

        /// <summary>オプションを設定する（<c>SetOptions</c>）。</summary>
        public const int SetOptions = 9;

        /// <summary>フォルダを設定する（<c>SetFolder</c>）。</summary>
        public const int SetFolder = 12;

        /// <summary>題名を設定する（<c>SetTitle</c>）。</summary>
        public const int SetTitle = 17;

        /// <summary>選ばれた項目を取得する（<c>GetResult</c>）。</summary>
        public const int GetResult = 20;
    }

    /// <summary><c>IShellItem</c> の vtable の位置（<c>IUnknown</c> の 3 つを含めた通し番号）。</summary>
    private static class IShellItemSlot
    {
        /// <summary>表示名を取得する（<c>GetDisplayName</c>）。</summary>
        public const int GetDisplayName = 5;
    }

    /// <summary>COM オブジェクトを作る。</summary>
    /// <param name="clsid">作成するクラスの CLSID。</param>
    /// <param name="outer">集約するオブジェクト（通常は 0）。</param>
    /// <param name="context">実行のコンテキスト。</param>
    /// <param name="iid">要求するインターフェース。</param>
    /// <param name="instance">作られたオブジェクト。</param>
    /// <returns>HRESULT。</returns>
    [DllImport("ole32.dll", PreserveSig = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int CoCreateInstance(
        ref Guid clsid, IntPtr outer, uint context, ref Guid iid, out IntPtr instance);

    /// <summary>シェル項目をパスから作る。</summary>
    /// <param name="path">ファイル システムのパス。</param>
    /// <param name="bindContext">バインド コンテキスト（通常は 0）。</param>
    /// <param name="riid">要求するインターフェース。</param>
    /// <param name="item">作られたシェル項目。</param>
    /// <returns>HRESULT。</returns>
    /// <remarks>
    /// <b>インターフェースを受け取らず <see cref="IntPtr"/> で受ける</b>: <c>[ComImport]</c> の型を
    /// P/Invoke の引数にすると <c>IL2050</c>（COM のマーシャリング）で AOT の公開が失敗する。
    /// </remarks>
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int SHCreateItemFromParsingName(
        string path, IntPtr bindContext, ref Guid riid, out IntPtr item);
}