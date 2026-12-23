namespace EsUtil.SaveEvidence.Parts.CapturePreview.Core.Session;

/// <summary>撮影セッションが使う時間の方針値を単一所有する。</summary>
/// <remarks>
/// 「画面キャプチャのタイムアウト」は UI の見た目ではなく<b>運用方針</b>であり、両 UI で同じ値を使う。<br/>
/// オーナーウィンドウの画面外座標は EsUtil Platform Core が所有する。<br/>
/// UI フレームワークに依存しないため、UI 初期化なしで参照できる。
/// </remarks>
public static class CaptureTiming
{
    /// <summary>画面キャプチャ（仮想スクリーン全体の取得）のタイムアウトを取得する。</summary>
    /// <value>タイムアウト時間（既定 5 秒）。</value>
    /// <remarks>
    /// 画面キャプチャは DWM（デスクトップ合成）の応答不能時に長時間ブロックし得る。<br/>
    /// 取得を待ち続けるとオーバーレイが表示されないまま操作不能になるため、上限を定めて打ち切る。
    /// </remarks>
    public static readonly TimeSpan ScreenCaptureTimeout = TimeSpan.FromMilliseconds(5000);

}
