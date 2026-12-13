namespace EsUtil.SaveEvidence.App.Core.Services;

/// <summary>設定ページの寸法と共通の文言（4 つの UI 版で揃えるための単一所有者）。</summary>
/// <remarks>
/// 見た目を UI 版ごとに書き分けると、文字の大きさや補足の有無がずれる。<br/>
/// 文字サイズは AvaloniaUI 版（Fluent テーマの既定 14 DIP）を基準にし、他 UI 版が同じ値を使う。<br/>
/// <br/>
/// <b>注意</b>: 文字サイズは DIP で保持する。 WinForms の <c>Font</c> はポイント単位のため、<br/>
/// 使う側で <c>DIP × 72 ÷ 96</c> に換算する。
/// </remarks>
public static class SettingsMetrics
{
    /// <summary>設定ページの文字サイズ（DIP）。 AvaloniaUI 版の既定と同じ。</summary>
    public const double FontSize = 14;

    /// <summary>補足（例・説明）の文字サイズ（DIP）。</summary>
    public const double HintFontSize = 11;

    /// <summary>保存先フォルダの入力欄の下へ出す補足の文言。</summary>
    /// <remarks>
    /// プレースホルダの説明であり、解決規則は <c>MainViewModel.ResolveSaveFolderPath</c> が単一所有する。<br/>
    /// 文言は 4 つの UI 版で共通にする（UI ごとに書き分けない）。
    /// </remarks>
    public const string SaveFolderHint =
        "例: {MyPictures}\\SaveEvidence（{MyPictures} はピクチャフォルダへ展開されます）";

    /// <summary>フォルダの別名の表の下へ出す補足の文言。</summary>
    /// <remarks>
    /// 別名の使い方と展開先の書き方を説明する。 展開の規則は <see cref="FolderAliasResolver"/> が単一所有する。<br/>
    /// 文言は 4 つの UI 版で共通にする（UI ごとに書き分けない）。
    /// </remarks>
    public const string FolderAliasHint =
        "保存先フォルダでは {名前} または {別名} を書けます（例: {Downloads}\\SaveEvidence）。 "
        + "shell コマンド（shell:My Pictures など）が有効なときは「既定パスの目安」は入力できません。 "
        + "shell コマンドが無効・空のときだけ既定パスの目安（%USERPROFILE%\\Downloads など）を展開に使います。";

    /// <summary>ログ ファイルを表示するボタンの補足の文言。</summary>
    /// <remarks>
    /// ボタンの動作（当日分を既定のアプリで開く・無ければフォルダを開く）の説明であり、手順は
    /// <see cref="LogFileActions.ShowCurrentLogFile"/> が単一所有する。<br/>
    /// 文言は 4 つの UI 版で共通にする（動作の説明が版ごとにずれないようにする）。
    /// </remarks>
    public const string LogFileHint =
        "当日のログ ファイルを既定のアプリで開きます（無い場合はログ フォルダを開きます）。";

    /// <summary>文字認識（OCR）のエンジンの選択に添える補足の文言。</summary>
    /// <remarks>
    /// 選べるエンジンの一覧は <c>MainViewModel.TextRecognitionEngineOptions</c> が単一所有する。<br/>
    /// 文言は 4 つの UI 版で共通にする（版ごとに条件の説明がずれないようにする）。
    /// </remarks>
    public const string TextRecognitionEngineHint =
        "「自動」は OneOCR → RapidOCR → Windows の OCR の順に、利用できるものを試します。 利用できないエンジンを選んだ場合も、利用できるエンジンで認識します。 変更はすぐに反映されます";
}
