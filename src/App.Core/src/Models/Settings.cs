using EsUtil.Feature.TextRecognition;
using CommunityToolkit.Mvvm.ComponentModel;
using EsUtil.Feature.Annotation.Core.Defaults;
using EsUtil.Feature.StyledText;
using EsUtil.Feature.StyledText.Core.Defaults;
using EsUtil.Platform.Core.Geometry;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Platform.Core.Input;
using EsUtil.Platform.Core.Palette;
using EsUtil.Platform.Core.Window;
using EsUtil.SaveEvidence.App.Core.Enums;

namespace EsUtil.SaveEvidence.App.Core.Models;

/// <summary>アプリケーションの設定を表すデータモデル（変更通知対応）。</summary>
/// <remarks>
/// CommunityToolkit.Mvvm の <see cref="ObservableObject"/> を継承し、
/// <c>[ObservableProperty]</c> 属性により自動的に変更通知を発行する。<br/>
/// 永続化ロジックは一切含まず、読み書きは <see cref="Services.SettingsService"/> を介して行う。<br/>
/// <b>依存分離</b>: UI フレームワークの型（<c>Avalonia.PixelRect</c> / <c>WindowState</c>）ではなく、<br/>
/// UI 非依存の <see cref="EsRectInt"/> / <see cref="EsWindowState"/> で保持する。<br/>
/// </remarks>
public sealed partial class Settings : ObservableObject
{
    /// <summary>スクリーン選択キャプチャのホットキー設定を取得または設定する。</summary>
    [ObservableProperty]
    private HotKeySetting _selectScreenHotKey = new(HotKeyModifiers.Control | HotKeyModifiers.Shift, EsKey.Q);

    /// <summary>ウィンドウ選択キャプチャのホットキー設定を取得または設定する。</summary>
    [ObservableProperty]
    private HotKeySetting _windowSelectHotKey = new(HotKeyModifiers.Control | HotKeyModifiers.Shift, EsKey.W);

    /// <summary>範囲選択キャプチャのホットキー設定を取得または設定する。</summary>
    [ObservableProperty]
    private HotKeySetting _areaSelectHotKey = new(HotKeyModifiers.Control | HotKeyModifiers.Shift, EsKey.E);

    /// <summary>ファイル名テンプレート文字列を取得または設定する。 {date}や{time}のプレースホルダを使用可能。</summary>
    [ObservableProperty]
    private string _fileNameTemplate = "screenshot_007_{date}-{time}.png";

    /// <summary>キャプチャ画像の保存先フォルダパスを取得または設定する。</summary>
    /// <remarks>デフォルトは <c>{MyPictures}\SaveEvidence</c>（設定画面の現在値）。<c>{MyPictures}</c> はピクチャフォルダへ展開される。</remarks>
    [ObservableProperty]
    private string _saveFolderPath = "{MyPictures}\\SaveEvidence";

    /// <summary>保存先フォルダのパスで <c>{名前}</c> として使える別名の一覧を取得または設定する。</summary>
    /// <remarks>
    /// 設定ファイルに無い場合は既定（<see cref="FolderAliasDefaults.Entries"/> の 18 件）を使う。<br/>
    /// 設定ページの表と設定ファイルの両方で追加・編集・削除できる。 展開の規則は
    /// <see cref="Services.FolderAliasResolver"/> が単一所有する。
    /// </remarks>
    [ObservableProperty]
    private FolderAliasCollection _folderAliases = FolderAliasDefaults.Create();

    /// <summary>設定ファイルの <c>FolderAliases</c> が null のときに既定の一覧へ戻す。</summary>
    /// <param name="value">設定された値。</param>
    /// <remarks>null をそのまま持つと、別名の一覧を参照する側（保存先の解決・設定ページの表）で失敗する。</remarks>
    partial void OnFolderAliasesChanged(FolderAliasCollection value)
    {
        if (value is null)
        {
            FolderAliases = FolderAliasDefaults.Create();
        }
    }

    /// <summary>MainWindow のウィンドウ位置・サイズを取得または設定する。</summary>
    /// <remarks>画面物理座標（整数ピクセル）。 UI 実装側で自 UI の型へ変換して使用する。</remarks>
    [ObservableProperty]
    private EsRectInt? _mainWindowBounds;

    /// <summary>MainWindow のウィンドウ状態を取得または設定する。</summary>
    [ObservableProperty]
    private EsWindowState _mainWindowState = EsWindowState.Normal;

    /// <summary>ナビゲーションパネルの展開状態（true = 展開 / false = アイコンのみ収納）を取得または設定する。</summary>
    [ObservableProperty]
    private bool _isNavigationExpanded = true;

    /// <summary>テーマモード（Light / Dark / System）を取得または設定する。</summary>
    /// <remarks>アプリ全体のテーマ（<c>RequestedThemeVariant</c>）に反映される。 既定は OS 追従（System）。</remarks>
    [ObservableProperty]
    private ThemeMode _themeMode = ThemeMode.System;

    /// <summary>ログの出力レベル（このレベル以上の記録だけをファイルへ書く）を取得または設定する。</summary>
    /// <remarks>
    /// 既定は <see cref="Enums.LogOutputLevel.Information"/>（情報以上を出力する）。<br/>
    /// 反映は <c>Logging.AppLogging.ApplySettings</c> が行い、<b>変更は再起動を要さず即時に効く</b>
    /// （Serilog の <c>LoggingLevelSwitch</c> を経由する）。 絞り込みの規則は <c>.github/ログ規約.md</c> §2 が定める。
    /// </remarks>
    [ObservableProperty]
    private LogOutputLevel _logOutputLevel = LogOutputLevel.Information;

    /// <summary>文字認識（OCR）のエンジンを取得または設定する。</summary>
    /// <remarks>
    /// 既定は <see cref="TextRecognitionEngine.Auto"/>（OneOCR → RapidOCR → Windows の OCR の順に、利用できるエンジンを試す）。<br/>
    /// 特定のエンジンを指定した場合も、利用できないときは次のエンジンへ進む（可否は EsUtil の <c>TextRecognizerFactory</c> が解決する）。
    /// </remarks>
    [ObservableProperty]
    private TextRecognitionEngine _textRecognitionEngine = TextRecognitionEngine.Auto;

    /// <summary>文字認識の結果を選択する方式を取得または設定する。</summary>
    /// <remarks>
    /// 既定は行選択方式（<see cref="TextRecognitionSelectionMode.Line"/>）。 マウスのドラッグで選ぶ範囲の決め方を切り替える
    /// （ダブルクリックの語選択・全選択・コピーはどちらの方式でも同じ）。 設定ページの「文字認識設定」と、
    /// 認識結果の文字の上の右クリック メニューで切り替えられる（どちらも同じ設定を編集する）。
    /// </remarks>
    [ObservableProperty]
    private TextRecognitionSelectionMode _textRecognitionSelectionMode = TextRecognitionSelectionMode.Line;

    /// <summary>色選択コントロールの入力欄へ出す表記を取得または設定する。</summary>
    /// <remarks>
    /// 保存値は表記に依らず <c>#AARRGGBB</c> のままである（表記は画面に出す文字列だけを決める）。<br/>
    /// 既定は色名 + 不透明度（<see cref="ColorTextFormat.NameWithAlpha"/>）。<br/>
    /// 反映先は <c>EsUtil.Ui.*.ColorSelector</c> の <c>TextFormat</c> である。
    /// </remarks>
    [ObservableProperty]
    private ColorTextFormat _colorTextFormat = ColorTextFormat.NameWithAlpha;

    /// <summary>注釈の枠線の色を取得または設定する（<c>#AARRGGBB</c>）。</summary>
    /// <remarks>新しく追加する枠線へ適用する（既存の注釈は変わらない）。 既定は赤。</remarks>
    [ObservableProperty]
    private string _annotationFrameBorderColor = AnnotationDefaults.FrameAppearance.Border.ToHexText();

    /// <summary>注釈の枠線の太さ（元画像ピクセル）を取得または設定する。</summary>
    [ObservableProperty]
    private double _annotationFrameBorderThickness = AnnotationDefaults.BorderThicknessDefault;

    /// <summary>注釈の枠線の内側の色を取得または設定する（<c>#AARRGGBB</c>。 透明なら塗らない）。</summary>
    [ObservableProperty]
    private string _annotationFrameFillColor = AnnotationDefaults.FrameAppearance.Fill.ToHexText();

    /// <summary>注釈の角丸の半径（元画像ピクセル）を取得または設定する。</summary>
    [ObservableProperty]
    private double _annotationFrameCornerRadius = AnnotationDefaults.CornerRadiusDefault;

    /// <summary>注釈の吹き出しの枠線の色を取得または設定する（<c>#AARRGGBB</c>）。</summary>
    /// <remarks>新しく追加する吹き出しへ適用する（既存の注釈は変わらない）。 既定は赤（<c>#FFDC2626</c>）。</remarks>
    [ObservableProperty]
    private string _annotationBubbleBorderColor = "#FFDC2626";

    /// <summary>注釈の吹き出しの内側の色を取得または設定する（<c>#AARRGGBB</c>）。</summary>
    /// <remarks>新しく追加する吹き出しへ適用する（既存の注釈は変わらない）。 既定はクリーム色（<c>#FFFEFCE8</c>）。</remarks>
    [ObservableProperty]
    private string _annotationBubbleFillColor = "#FFFEFCE8";

    /// <summary>注釈の本文の文字色を取得または設定する（<c>#AARRGGBB</c>）。</summary>
    [ObservableProperty]
    private string _annotationTextColor = TextStyle.Default.Color.ToHexText();

    /// <summary>注釈の本文の文字サイズ（元画像ピクセル）を取得または設定する。</summary>
    [ObservableProperty]
    private double _annotationTextFontSize = TextDefaults.FontSizeDefault;

    /// <summary>注釈の本文の余白（元画像ピクセル）を取得または設定する。</summary>
    [ObservableProperty]
    private double _annotationBodyPadding = AnnotationDefaults.BodyPaddingDefault;

    /// <summary>注釈の吹き出しのしっぽの幅（元画像ピクセル）を取得または設定する。</summary>
    [ObservableProperty]
    private double _annotationTailWidth = AnnotationDefaults.TailWidthDefault;

    /// <summary>注釈を選択したときの枠線の色を取得または設定する（<c>#AARRGGBB</c>。 透明なら見えない）。</summary>
    /// <remarks>
    /// <b>他の注釈の設定項目と違い、既存の注釈にも適用する</b>: 新規作成の既定値（枠線・本文など）ではなく、
    /// 選択枠の表示の設定であり、レイヤーが 1 つだけ持つ（解釈は <see cref="Services.AnnotationSelectionColor"/>）。<br/>
    /// 既定は透明（<c>#00000000</c>）で、色を選ぶまで選択枠の線は見えない（ハンドルの色は変えない）。
    /// </remarks>
    [ObservableProperty]
    private string _annotationSelectionBorderColor = Services.AnnotationSelectionColor.Default;

    /// <summary>FolderViewForm の特大アイコンサイズ（ピクセル）。</summary>
    [ObservableProperty]
    private int _folderExtraLargeIconSize = 320;

    /// <summary>FolderViewForm の大アイコンサイズ（ピクセル）。</summary>
    [ObservableProperty]
    private int _folderLargeIconSize = 240;

    /// <summary>FolderViewForm の中アイコンサイズ（ピクセル）。</summary>
    [ObservableProperty]
    private int _folderMediumIconSize = 160;

    /// <summary>FolderViewForm の表示モード（0=特大, 1=大, 2=中）。</summary>
    /// <remarks>保存フォルダの表示モード選択状態。 起動時に復元される。</remarks>
    [ObservableProperty]
    private int _folderViewModeIndex = 1;

    /// <summary>FolderViewForm のソート順（true=昇順, false=降順）。</summary>
    /// <remarks>保存フォルダのソート順選択状態。 起動時に復元される。</remarks>
    [ObservableProperty]
    private bool _folderViewSortAscending = true;

    /// <summary>履歴の表示モード（0=特大, 1=大, 2=中）。</summary>
    /// <remarks>履歴ページの表示モード選択状態。 起動時に復元される。</remarks>
    [ObservableProperty]
    private int _undoViewModeIndex = 1;

    /// <summary>プレビュー画像の中央寄せ（true）／左上寄せ（false）を取得または設定する。</summary>
    /// <remarks>デフォルトは false（左上寄せ。 設定画面の現在値）。</remarks>
    [ObservableProperty]
    private bool _centerAlign;

    /// <summary>起動直後のキャプチャ ページに置く画像（プレースホルダ）の種類を取得または設定する。</summary>
    /// <remarks>
    /// デフォルトは <see cref="StartupPreviewMode.Gradient"/>（撮影前に機能の動作確認ができる）。<br/>
    /// <see cref="StartupPreviewMode.Blank"/> を選ぶと画像を置かない（プレビューは画像領域の背景色だけになる）。
    /// </remarks>
    [ObservableProperty]
    private StartupPreviewMode _startupPreview = StartupPreviewMode.Gradient;

    /// <summary>自動保存が有効かどうかを取得または設定する。</summary>
    /// <remarks>
    /// 有効な場合、画像が変わると自動で保存する（4 つの UI 版で共有する）。<br/>
    /// 初期画像（起動直後のプレースホルダ）と保存できない状態では保存しない。
    /// </remarks>
    [ObservableProperty]
    private bool _autoSave;


    /// <summary>キャプチャ時（SnipOverlayWindow）の選択枠境界線色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: Silver = <c>#FFC0C0C0</c>）。</remarks>
    [ObservableProperty]
    private string _captureBorderColor = "#FFC0C0C0";

    /// <summary>キャプチャ時（SnipOverlayWindow）のテキスト色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 白 100% = <c>#FFFFFFFF</c>）。</remarks>
    [ObservableProperty]
    private string _captureTextColor = "#FFFFFFFF";

    /// <summary>キャプチャ時の選択枠の太さ（DIP）を取得または設定する。</summary>
    /// <remarks>デフォルトはコントロール既定（MarqueeControl / MarqueeOuterDecoAppearance）と一致させる。</remarks>
    [ObservableProperty]
    private double _captureBorderThickness = 2.0;

    /// <summary>キャプチャ時の暗転オーバーレイの色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 黒 20% = <c>#33000000</c>）。</remarks>
    [ObservableProperty]
    private string _captureOverlayColor = "#33000000";

    /// <summary>選択矩形の最小サイズ（AreaSelect: 物理 px / Crop: 論理 px）を取得または設定する。</summary>
    /// <remarks>デフォルトは 6（設定画面の現在値）。</remarks>
    [ObservableProperty]
    private int _minSelectionSize = 6;

    /// <summary>ドラッグハンドルの色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 白 100% = <c>#FFFFFFFF</c>）。</remarks>
    [ObservableProperty]
    private string _handleColor = "#FFFFFFFF";

    /// <summary>ドラッグハンドルの一辺サイズ（DIP）を取得または設定する。</summary>
    [ObservableProperty]
    private double _handleSize = 10.0;

    /// <summary>ハンドルヒットテスト半径（DIP）を取得または設定する。</summary>
    [ObservableProperty]
    private double _handleHitRadius = 12.0;

    /// <summary>画像外の選択を禁止するかどうか（クリップ）を取得または設定する。</summary>
    /// <remarks>デフォルトは true（設定画面の現在値）。</remarks>
    [ObservableProperty]
    private bool _clampToSourceBounds = true;

    /// <summary>nudge 中の十字マーカーの色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 白 100% = <c>#FFFFFFFF</c>）。</remarks>
    [ObservableProperty]
    private string _markerColor = "#FFFFFFFF";

    /// <summary>nudge 中の十字マーカーの長さ（全長・DIP）を取得または設定する。</summary>
    [ObservableProperty]
    private double _markerLength = 16.0;

    /// <summary>カーソルの右側にカーソルの対象座標ラベル（"xy (x, y)"）を表示するか（Marquee）。</summary>
    [ObservableProperty]
    private bool _showCoordLabel;

    /// <summary>カーソル座標ラベルの文字色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 白 100% = <c>#FFFFFFFF</c>）。</remarks>
    [ObservableProperty]
    private string _coordLabelColor = "#FFFFFFFF";

    /// <summary>カーソル座標ラベルの背景色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 黒 60%）。</remarks>
    [ObservableProperty]
    private string _coordLabelBackgroundColor = "#99000000";

    /// <summary>カーソル座標ラベルのフォントサイズ（DIP）を取得または設定する。</summary>
    [ObservableProperty]
    private double _coordLabelFontSize = 12.0;

    /// <summary>ルーペ十字線の色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 赤 40% = <c>#66DC2626</c>）。</remarks>
    [ObservableProperty]
    private string _loupeCrossColor = "#66DC2626";

    /// <summary>ルーペ外枠の色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: Silver = <c>#FFC0C0C0</c>）。</remarks>
    [ObservableProperty]
    private string _loupeFrameColor = "#FFC0C0C0";

    /// <summary>ルーペ外枠の太さ（ピクセル）を取得または設定する。</summary>
    [ObservableProperty]
    private int _loupeFrameWidth = 2;

    /// <summary>ルーペの拡大率（4〜32、偶数推奨）を取得または設定する。</summary>
    [ObservableProperty]
    private int _loupeZoomLevel = 4;

    /// <summary>ルーペの一辺のサイズ（ピクセル、64〜512）を取得または設定する。</summary>
    [ObservableProperty]
    private int _loupeSize = 160;

    /// <summary>ルーペのカーソルからのオフセット（DIP）を取得または設定する。</summary>
    [ObservableProperty]
    private double _loupeOffset = 20.0;

    /// <summary>ルーペの画像外（ペーストボード）の色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: Silver = <c>#FFC0C0C0</c>。 透明にすると背後の要素が見える）。</remarks>
    [ObservableProperty]
    private string _loupePasteboardColor = "#FFC0C0C0";

    /// <summary>ルーペ画像上の選択矩形破線の色 A（明色）を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 明るい灰色 = <c>#FFF2F2F2</c>）。</remarks>
    [ObservableProperty]
    private string _loupeSelectionRectColorA = "#FFF2F2F2";

    /// <summary>ルーペ画像上の選択矩形破線の色 B（暗色）を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 暗い灰色 = <c>#FF404040</c>）。</remarks>
    [ObservableProperty]
    private string _loupeSelectionRectColorB = "#FF404040";

    /// <summary>ルーペの上側に中心座標ラベル（"xy (x, y)"）を表示するか。</summary>
    /// <remarks>デフォルトは true（設定画面の現在値）。</remarks>
    [ObservableProperty]
    private bool _loupeShowCoordLabel = true;

    /// <summary>ルーペ座標ラベルの文字色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 白 100% = <c>#FFFFFFFF</c>）。</remarks>
    [ObservableProperty]
    private string _loupeCoordLabelColor = "#FFFFFFFF";

    /// <summary>ルーペ座標ラベルの背景色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 黒 60%）。</remarks>
    [ObservableProperty]
    private string _loupeCoordLabelBackgroundColor = "#99000000";

    /// <summary>ルーペ座標ラベルのフォントサイズ（DIP）を取得または設定する。</summary>
    [ObservableProperty]
    private double _loupeCoordLabelFontSize = 12.0;

    /// <summary>サイズラベルの表示状態を取得または設定する。</summary>
    [ObservableProperty]
    private bool _sizeLabelVisible = true;

    /// <summary>サイズラベル（1 行目）の背景色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 黒 60% = <c>#99000000</c>）。</remarks>
    [ObservableProperty]
    private string _sizeLabelBackgroundColor = "#99000000";

    /// <summary>サイズラベルのフォントサイズを取得または設定する。</summary>
    [ObservableProperty]
    private double _sizeLabelFontSize = 14.0;

    /// <summary>情報ラベルの表示状態を取得または設定する。</summary>
    [ObservableProperty]
    private bool _infoLabelVisible = true;

    /// <summary>情報ラベルの文字色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 白 100% = <c>#FFFFFFFF</c>）。</remarks>
    [ObservableProperty]
    private string _infoLabelColor = "#FFFFFFFF";

    /// <summary>情報ラベル（3 行目）の背景色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 黒 60% = <c>#99000000</c>）。</remarks>
    [ObservableProperty]
    private string _infoLabelBackgroundColor = "#99000000";

    /// <summary>情報ラベルのフォントサイズを取得または設定する。</summary>
    [ObservableProperty]
    private double _infoLabelFontSize = 14.0;

    /// <summary>サブライン（サイズラベルの下の 2 行目以降）の表示状態を取得または設定する。</summary>
    [ObservableProperty]
    private bool _showSubLines = true;

    /// <summary>サブラインのフォントサイズを取得または設定する。</summary>
    /// <remarks>デフォルトは 12（設定画面の現在値）。</remarks>
    [ObservableProperty]
    private double _subLineFontSize = 12.0;

    /// <summary>サブラインの文字色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 明るい灰色 = <c>#FFE0E0E0</c>）。</remarks>
    [ObservableProperty]
    private string _subLineColor = "#FFE0E0E0";

    /// <summary>サブライン（2 行目）の背景色を取得または設定する。</summary>
    /// <remarks>色と不透明度を統合した <c>#AARRGGBB</c> 形式（デフォルト: 黒 60% = <c>#99000000</c>）。</remarks>
    [ObservableProperty]
    private string _subLineBackgroundColor = "#99000000";

    /// <summary>キャプチャ時にメインウィンドウを非表示にするかどうかを取得または設定する。</summary>
    /// <remarks>デフォルトは true（設定画面の現在値）。</remarks>
    [ObservableProperty]
    private bool _hideMainWindowOnCapture = true;

    /// <summary>キャプチャ時にタスク バーを写さない（隠す）かどうかを取得または設定する。</summary>
    /// <remarks>
    /// デフォルトは false（タスク バーを写す）。 true にすると撮影画像からタスク バーが消える。<br/>
    /// false の場合はタスク バーを写したまま、オーバーレイの領域からタスク バーの矩形を除いて覆わない<br/>
    /// （覆うと半透明のタスク バーが暗転マスクを透かして明滅して見えるため）。
    /// </remarks>
    [ObservableProperty]
    private bool _hideTaskbarOnCapture;

    /// <summary>画面の取得に Windows.Graphics.Capture を使うかどうかを取得または設定する。</summary>
    /// <remarks>
    /// デフォルトは false（GDI の <c>BitBlt</c>）。 true にすると隠れた領域も写る。 撮影はカーソルを含めて行う。<br/>
    /// **使えるかは実行環境に依存する**（Windows 10 バージョン 1809 / ビルド 17763 以降）。 設定画面は
    /// <c>WindowsGraphicsCaptureSupport.IsSupported</c> が false のときこの項目を無効にする。
    /// </remarks>
    [ObservableProperty]
    private bool _useWindowsGraphicsCapture;

    /// <summary>Windows.Graphics.Capture の撮影中に枠（OS が描く枠）を消すかどうかを取得または設定する。</summary>
    /// <remarks>
    /// デフォルトは false（枠を描く）。 **<c>UseWindowsGraphicsCapture</c> がオンのときだけ効く**（GDI は枠を描かない）。
    /// 設定できるかは OS が決める（<c>IsBorderRequired</c> は Windows 11 / ビルド 22000 以降）。 設定画面は
    /// <c>WindowsGraphicsCaptureSupport.IsBorderControlSupported</c> が false のとき、または
    /// <c>UseWindowsGraphicsCapture</c> が false のときこの項目を無効にする。
    /// </remarks>
    [ObservableProperty]
    private bool _hideCaptureBorder;

    /// <summary>外観設定（選択枠・暗転・ハンドル・マーカー・ルーペ・ラベル）をデフォルト値へ戻す。</summary>
    /// <remarks>
    /// 設定画面の外観設定にある「デフォルト値に戻す」ボタンから呼び出される。<br/>
    /// デフォルト値は本クラスのフィールド初期化子（各 <c>[ObservableProperty]</c> フィールドの初期値）を真のソースとし、
    /// 新規インスタンスからコピーする（DRY 原則・二重管理を避ける）。<br/>
    /// 設定変更は <see cref="Services.SettingsService"/> の <c>PropertyChanged</c> 購読により自動保存される。
    /// </remarks>
    public void ResetAppearanceToDefaults()
    {
        // フィールド初期化子（= デフォルト値）を持つ新規インスタンスから外観プロパティをコピーする
        var d = new Settings();

        // 選択枠・暗転
        CaptureBorderColor = d.CaptureBorderColor;
        CaptureBorderThickness = d.CaptureBorderThickness;
        MinSelectionSize = d.MinSelectionSize;
        CaptureOverlayColor = d.CaptureOverlayColor;
        // ドラッグハンドル・マーカー
        HandleColor = d.HandleColor;
        HandleSize = d.HandleSize;
        HandleHitRadius = d.HandleHitRadius;
        MarkerColor = d.MarkerColor;
        MarkerLength = d.MarkerLength;
        // ルーペ
        LoupeFrameColor = d.LoupeFrameColor;
        LoupeFrameWidth = d.LoupeFrameWidth;
        LoupeCrossColor = d.LoupeCrossColor;
        LoupePasteboardColor = d.LoupePasteboardColor;
        LoupeSelectionRectColorA = d.LoupeSelectionRectColorA;
        LoupeSelectionRectColorB = d.LoupeSelectionRectColorB;
        LoupeZoomLevel = d.LoupeZoomLevel;
        LoupeSize = d.LoupeSize;
        LoupeOffset = d.LoupeOffset;

        // 選択矩形内のラベル（1〜3 行目）
        CaptureTextColor = d.CaptureTextColor;
        SizeLabelBackgroundColor = d.SizeLabelBackgroundColor;
        SizeLabelFontSize = d.SizeLabelFontSize;
        SubLineColor = d.SubLineColor;
        SubLineBackgroundColor = d.SubLineBackgroundColor;
        SubLineFontSize = d.SubLineFontSize;
        InfoLabelColor = d.InfoLabelColor;
        InfoLabelBackgroundColor = d.InfoLabelBackgroundColor;
        InfoLabelFontSize = d.InfoLabelFontSize;
        // カーソル位置の座標ラベル（Marquee）
        CoordLabelColor = d.CoordLabelColor;
        CoordLabelBackgroundColor = d.CoordLabelBackgroundColor;
        CoordLabelFontSize = d.CoordLabelFontSize;
        // ルーペの中心座標ラベル
        LoupeCoordLabelColor = d.LoupeCoordLabelColor;
        LoupeCoordLabelBackgroundColor = d.LoupeCoordLabelBackgroundColor;
        LoupeCoordLabelFontSize = d.LoupeCoordLabelFontSize;
    }

    /// <summary>表示モードインデックスに対応するアイコンサイズを取得する。</summary>
    /// <param name="viewModeIndex">表示モード（0=特大, 1=大, 2=中）。 範囲外は中アイコン。</param>
    /// <returns>アイコンサイズ（ピクセル）。</returns>
    /// <remarks>保存フォルダと 履歴のサムネイルサイズで共用する（単一所有・DRY）。</remarks>
    public int GetIconSize(int viewModeIndex) => viewModeIndex switch
    {
        0 => FolderExtraLargeIconSize,
        1 => FolderLargeIconSize,
        _ => FolderMediumIconSize,
    };
}

