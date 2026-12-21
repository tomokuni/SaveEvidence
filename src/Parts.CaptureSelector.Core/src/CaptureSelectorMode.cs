namespace EsUtil.SaveEvidence.Parts.CaptureSelector.Core;

/// <summary>キャプチャと切り出しを扱う 4 値モードの複合コントロール（CaptureSelector）の動作モード。</summary>
/// <remarks>
/// SaveEvidence の操作（プレビュー内の切り出しと 3 種のキャプチャ選択）を 1 つの列挙型で表す。<br/>
/// モードと EsUtil の領域選択コントロールの動作モードの対応は <see cref="CaptureSelectorModes"/> が単一所有する。
/// </remarks>
public enum CaptureSelectorMode
{
    /// <summary>プレビュー内の切り出し（画像の表示 + 領域選択 + ルーペ）。</summary>
    Crop,

    /// <summary>範囲選択（ドラッグによる矩形選択 + ルーペ）。</summary>
    AreaSelect,

    /// <summary>スクリーン選択（カーソル下のモニターのハイライト表示のみ）。</summary>
    ScreenSelect,

    /// <summary>ウィンドウ選択（カーソル下のウィンドウのハイライト表示のみ）。</summary>
    WindowSelect,
}
