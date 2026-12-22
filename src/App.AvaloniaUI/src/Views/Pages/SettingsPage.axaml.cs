using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using EsUtil.Platform.Core;
using EsUtil.Feature.Annotation.Core.Defaults;
using EsUtil.Feature.StyledText.Core.Defaults;
using EsUtil.Platform.Core.Capture;
using EsUtil.Platform.Core.Input;
using EsUtil.SaveEvidence.App.AvaloniaUI.Logging;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.Ui.AvaloniaUI.ColorSelector;
using EsUtil.Ui.AvaloniaUI.Interop;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace EsUtil.SaveEvidence.App.AvaloniaUI.Views.Pages;

/// <summary>アプリケーション設定ページ。</summary>
/// <remarks>
/// キャプチャ設定、保存設定、ルーペ設定、ホットキー設定、画像設定、色設定、ログの表示を
/// 一画面で編集する。<br/>
/// 全設定は変更即座に自動保存される。 ホットキーの有効化はキャプチャページ表示時に行う。<br/>
/// </remarks>
public sealed partial class SettingsPage : UserControl
{
    /// <summary>「撮影中の枠を消す」が使えない理由（ツールチップに出す）。</summary>
    private const string BorderControlUnsupportedReason =
        "この環境では撮影中の枠を消せません（Windows 11 / ビルド 22000 以降が必要です）";

    /// <summary>「撮影中の枠を消す」が他の設定に依存して使えない理由（ツールチップに出す）。</summary>
    private const string BorderRequiresWgcReason =
        "「画面の取得に Windows.Graphics.Capture を使う」がオンのときだけ使えます";

    /// <summary>ロガー（ログ ファイルを開く操作の失敗を記録する）。</summary>
    private static readonly ILogger s_logger = AppLog.CreateLogger(nameof(SettingsPage));

    private readonly MainViewModel _viewModel = null!;
    private readonly SettingsService _settingsService = null!;
    private TextBox? _currentHotkeyTextBox;

    // 各キャプチャタイプに対応する設定プロパティ
    private enum HotkeyTarget { SelectScreen, WindowSelect, AreaSelect }

    /// <summary>SettingsPage を初期化する。</summary>
    public SettingsPage()
    {
        InitializeComponent();

        if (Design.IsDesignMode) return;

        _viewModel = Program.ServiceProvider.GetRequiredService<MainViewModel>();
        _settingsService = Program.SettingsService;
        DataContext = _viewModel;

        // 注釈の数値の安全域は EsUtil が単一所有する（画面ごとに書き分けない）
        ApplyAnnotationLimits();

        // 色選択のタブと幅は、表示されたとき（ビジュアル ツリーができた後）に揃える
        Loaded += (_, _) => ApplyColorSelectorLayout();

        // 初期表示を閉じているセクションは、開いたときにも揃える
        // （中身がテンプレートの外にあると、表示前の走査では見つからないため）
        foreach (var expander in new[] { AppearanceExpander, AnnotationExpander, ImageSettingsExpander, SelectionLimitExpander, LogExpander })
        {
            expander.PropertyChanged += (_, e) =>
            {
                if (e.Property == Expander.IsExpandedProperty && expander.IsExpanded)
                {
                    ApplyColorSelectorLayout();
                }
            };
        }

        // 保存先フォルダの補足（文言は SettingsMetrics（App.Core）が単一所有する）
        SaveFolderHint.Text = SettingsMetrics.SaveFolderHint;

        // フォルダの別名の補足（文言は SettingsMetrics（App.Core）が単一所有する）
        FolderAliasHint.Text = SettingsMetrics.FolderAliasHint;

        // フォルダの別名の表の編集（追加・削除・セルの書き換え）を保存する。
        // セルの書き換えは Settings のプロパティ変更にならないため、一覧の Changed を購読する
        _settingsService.Current.FolderAliases.Changed += (_, _) => _settingsService.SaveDeferred();

        // ログ ファイルを表示するボタンの補足（文言は SettingsMetrics（App.Core）が単一所有する）
        LogFileHint.Text = SettingsMetrics.LogFileHint;

        // 文字認識のエンジンの補足（文言は SettingsMetrics（App.Core）が単一所有する）
        TextRecognitionEngineHint.Text = SettingsMetrics.TextRecognitionEngineHint;

        // 文字認識の選択方式の補足（文言は TextRecognitionSelectionModeDisplay（App.Core）が単一所有する）
        TextRecognitionSelectionModeHint.Text = TextRecognitionSelectionModeDisplay.Hint;

        // 全設定変更は遅延保存へまとめる
        _settingsService.Current.PropertyChanged += (_, _) => _settingsService.SaveDeferred();

        // 「撮影中の枠を消す」は画面の取得に Windows.Graphics.Capture を使うときだけ効くため、選択に追従させる
        _settingsService.Current.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(Settings.UseWindowsGraphicsCapture), StringComparison.Ordinal))
            {
                ApplyCaptureSourceAvailability();
            }
        };

        // 保存先フォルダの ToolTip（{MyPictures} はマークアップ拡張と衝突するためコード側で構築）
        ToolTip.SetTip(SaveFolderTextBox, BuildSaveFolderToolTip());

        // 実行環境で使えない撮影の設定は無効にする（理由はツールチップで示す）
        ApplyCaptureSourceAvailability();
    }

    /// <summary>色選択のタブと幅を揃える。</summary>
    /// <remarks>
    /// タブは標準の「代表」と「Picker」だけを出す（カスタム・色名・テーマのタブは出さない）。<br/>
    /// 幅は <see cref="SettingsColorSelectorMetrics"/> が決める（入力欄を横幅いっぱいへ広げない）。<br/>
    /// <b>外観設定の数値入力も同じ幅にする</b>: 色選択と数値入力が同じ列に並ぶため、幅が違うと行の右端が
    /// ずれて見える（キャプチャページの外観設定と注釈の外観設定の両方）。<br/>
    /// <b>セクションのグリッドからも辿る理由</b>: 畳んだ <c>Expander</c> の中身はページのビジュアル ツリーへ
    /// 繋がらないため、ページ全体を辿ると注釈の色選択が見つからない（数値入力だけが揃い、色選択が
    /// 既定の幅のまま残る。 実測 2026-12-13）。<br/>
    /// 文字の送り幅は文字整形の実装で決まるため、測るのは UI の仕事である。
    /// </remarks>
    private void ApplyColorSelectorLayout()
    {
        var typeface = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch);
        var width = SettingsColorSelectorMetrics.ResolveWidth(text => MeasureText(typeface, text));

        foreach (var root in new Visual[] { this, AppearanceSection, AnnotationSection })
        {
            foreach (var selector in root.GetVisualDescendants().OfType<ColorSelectorControl>())
            {
                ConfigureColorSelectorTabs(selector);
                selector.HorizontalAlignment = HorizontalAlignment.Left;
                selector.Width = width;
            }

            foreach (var box in root.GetVisualDescendants().OfType<NumericUpDown>())
            {
                box.Width = width;
                box.MinWidth = width;
            }
        }
    }

    /// <summary>設定ページの色選択のタブを標準の「代表」と「Picker」だけにする。</summary>
    /// <param name="selector">構成する色選択。</param>
    private static void ConfigureColorSelectorTabs(ColorSelectorControl selector)
    {
        selector.ShowCustomTabs = false;
        selector.CustomTabs = [];
        selector.ShowRepresentativeTab = true;
        selector.ShowNamedColorTab = false;
        selector.ShowThemeColorTab = false;
        selector.ShowPickerTab = true;
        selector.ShowTabTitles = true;
    }

    /// <summary>色の入力欄の文字の送り幅を測る。</summary>
    /// <param name="typeface">書体。</param>
    /// <param name="text">測る文字列。</param>
    /// <returns>送り幅（DIP）。</returns>
    private static double MeasureText(Typeface typeface, string text)
        => new FormattedText(
            text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface,
            SettingsMetrics.FontSize, Brushes.Black).Width;

    /// <summary>注釈の数値の入力範囲を安全域へ揃える。</summary>
    /// <remarks>
    /// 値の安全域は EsUtil が単一所有する（枠線・角丸・余白・しっぽは <see cref="AnnotationLimits"/>、
    /// 文字の大きさは <see cref="TextLimits"/>）。 XAML へ数値を直書きすると、コアが補正する範囲と
    /// 画面が受け付ける範囲が食い違う（入力した値が黙って補正される）。
    /// </remarks>
    private void ApplyAnnotationLimits()
    {
        AnnotationFrameBorderThicknessInput.Minimum = AnnotationLimits.BorderThicknessMinDecimal;
        AnnotationFrameBorderThicknessInput.Maximum = AnnotationLimits.BorderThicknessMaxDecimal;
        AnnotationFrameCornerRadiusInput.Maximum = AnnotationLimits.CornerRadiusMaxDecimal;
        AnnotationTextFontSizeInput.Minimum = TextLimits.FontSizeMinDecimal;
        AnnotationTextFontSizeInput.Maximum = TextLimits.FontSizeMaxDecimal;
        AnnotationBodyPaddingInput.Maximum = AnnotationLimits.BodyPaddingMaxDecimal;
        AnnotationTailWidthInput.Minimum = AnnotationLimits.TailWidthMinDecimal;
        AnnotationTailWidthInput.Maximum = AnnotationLimits.TailWidthMaxDecimal;
    }
    /// <summary>撮影の設定を使えるかどうかに合わせて、項目の有効・無効と理由を反映する。</summary>
    /// <remarks>
    /// 使えない項目は入力も無効にする（無効に見えるのに保存値が変わると、次の起動で効いているように見える）。
    /// 判定は <see cref="WindowsGraphicsCaptureSupport"/> が単一所有する。<br/>
    /// 枠の制御は Windows.Graphics.Capture のときだけ効くため、取得方式の選択にも依存させる。
    /// </remarks>
    private void ApplyCaptureSourceAvailability()
    {
        // 理由は入力の隣へ淡色で書く（無効にした要素はポインター入力を受けないため、ツールチップは出ない）
        UseWindowsGraphicsCaptureCheck.IsEnabled = WindowsGraphicsCaptureSupport.IsSupported;
        ShowUnsupportedReason(
            UseWindowsGraphicsCaptureHint,
            WindowsGraphicsCaptureSupport.IsSupported,
            WindowsGraphicsCaptureSupport.DescribeUnsupportedReason());

        var canControlBorder = WindowsGraphicsCaptureSupport.IsBorderControlSupported;
        var isBorderAvailable = canControlBorder && _settingsService.Current.UseWindowsGraphicsCapture;
        HideCaptureBorderCheck.IsEnabled = isBorderAvailable;
        ShowUnsupportedReason(
            HideCaptureBorderHint,
            isBorderAvailable,
            canControlBorder ? BorderRequiresWgcReason : BorderControlUnsupportedReason);
    }

    /// <summary>使えない理由の表示を切り替える。</summary>
    /// <param name="hint">理由を表示する要素。</param>
    /// <param name="isSupported">この環境で設定できるか。</param>
    /// <param name="reason">使えない理由。</param>
    private static void ShowUnsupportedReason(TextBlock hint, bool isSupported, string reason)
    {
        hint.FontSize = SettingsMetrics.HintFontSize;
        hint.Text = reason;
        hint.IsVisible = !isSupported;
    }

    /// <summary>保存先フォルダの ToolTip（プレースホルダの説明）を構築する。</summary>
    /// <returns>ToolTip として表示するパネル。</returns>
    /// <remarks>
    /// <c>{MyPictures}</c> は XAML のマークアップ拡張（<c>{...}</c>）と解釈されるため、<br/>
    /// コードビハインドで構築する（AXAML の属性/要素構文では表現できない）。<br/>
    /// <c>{MyPictures}</c> はピクチャフォルダ（<see cref="Environment.SpecialFolder.MyPictures"/>）へ展開される。
    /// </remarks>
    private static object BuildSaveFolderToolTip()
    {
        var panel = new StackPanel { MaxWidth = 380 };

        // 見出し
        panel.Children.Add(new TextBlock
        {
            Text = "保存先フォルダ",
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 0, 0, 4),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "保存先フォルダのパスを入力します。",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 0, 0, 6),
        });

        // プレースホルダ
        panel.Children.Add(new TextBlock
        {
            Text = "プレースホルダ",
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 0, 0, 2),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "{MyPictures} → ピクチャフォルダ",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 0, 0, 1),
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"（{Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)}）",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 0, 0, 1),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "別名は「フォルダの別名」の表で増やせます（{名前} または {別名} で書けます）。",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 0, 0, 6),
        });

        // 例
        panel.Children.Add(new TextBlock
        {
            Text = "例",
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 0, 0, 2),
        });
        panel.Children.Add(new TextBlock
        {
            Text = $@"{{MyPictures}}\SaveEvidence →",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 0, 0, 1),
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"{Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)}\\\\SaveEvidence",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 0, 0, 6),
        });

        // バリデーション
        panel.Children.Add(new TextBlock
        {
            Text = "バリデーション",
            FontWeight = FontWeight.Bold,
            Margin = new Thickness(0, 0, 0, 2),
        });
        panel.Children.Add(new TextBlock
        {
            Text = "存在しないパスは枠が赤くなります。",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(8, 0, 0, 0),
        });

        return panel;
    }

    /// <summary>フォルダの別名を 1 件追加する（表の「追加」ボタン）。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">イベント引数。</param>
    /// <remarks>空の行を足す（名前と展開先は利用者が入力する）。 保存は一覧の <c>Changed</c> の購読が行う。</remarks>
    private void OnAddFolderAliasClick(object? sender, RoutedEventArgs e)
        => _settingsService.Current.FolderAliases.Add(new FolderAlias("", ""));

    /// <summary>フォルダの別名を 1 件削除する（表の行の「削除」ボタン）。</summary>
    /// <param name="sender">イベント送信元（行の <see cref="FolderAlias"/> を <c>DataContext</c> に持つ）。</param>
    /// <param name="e">イベント引数。</param>
    private void OnRemoveFolderAliasClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: FolderAlias alias })
        {
            _settingsService.Current.FolderAliases.Remove(alias);
        }
    }

    /// <summary>フォルダ選択ダイアログを開く。</summary>
    private async void OnBrowseFolderClick(object? sender, RoutedEventArgs e)
    {
        // TopLevel を取得して StorageProvider を使用
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null) return;

        var folders = await topLevel.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "保存先フォルダを選択",
            AllowMultiple = false,
        });

        if (folders.Count > 0)
        {
            _viewModel.SaveFolderPath = folders[0].Path.LocalPath;
        }
    }

    /// <summary>当日のログ ファイルを既定のアプリで開く（設定ページの「ログファイルを表示」）。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">イベント引数。</param>
    /// <remarks>
    /// 手順（当日分が無いときにフォルダを開く）は <see cref="LogFileActions.ShowCurrentLogFile"/> が単一所有する。<br/>
    /// 失敗はログへ記録して続行する（ボタンの操作で他の設定を壊さない）。
    /// </remarks>
    private void OnShowLogFileClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            LogFileActions.ShowCurrentLogFile(AppLog.AssemblyName);
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            s_logger.LogOpenLogFileError(ex);
        }
    }

    /// <summary>ログ フォルダをエクスプローラーで開く（設定ページの「ログフォルダを表示」）。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">イベント引数。</param>
    /// <remarks>
    /// 手順は <see cref="LogFileActions.ShowLogFolder"/> が単一所有する。<br/>
    /// 失敗はログへ記録して続行する（ボタンの操作で他の設定を壊さない）。
    /// </remarks>
    private void OnShowLogFolderClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            LogFileActions.ShowLogFolder();
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            s_logger.LogOpenFolderError(ex, AppIdentity.LogsFolder);
        }
    }

    /// <summary>外観設定をデフォルト値へ戻す。</summary>
    /// <remarks>
    /// <see cref="Settings.ResetAppearanceToDefaults"/> で外観設定（選択枠・暗転・ハンドル・マーカー・
    /// ルーペ・ラベル）をデフォルト値へ戻す。<br/>
    /// コンストラクタで <see cref="SettingsService.Current"/> の <c>PropertyChanged</c> を購読しているため、
    /// 変更は自動保存される。
    /// </remarks>
    private void OnResetAppearanceToDefaultsClick(object? sender, RoutedEventArgs e)
    {
        _settingsService.Current.ResetAppearanceToDefaults();
    }

    /// <summary>ホットキー設定用テキストボックスがクリックされた時の処理。</summary>
    private void OnHotkeyTextBoxPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is TextBox tb)
        {
            EnterHotkeyCaptureMode(tb);
        }
    }

    /// <summary>指定されたテキストボックスをホットキー入力受付状態にする。</summary>
    private void EnterHotkeyCaptureMode(TextBox tb)
    {
        // 以前のテキストボックスのハイライトを解除
        if (_currentHotkeyTextBox is not null && _currentHotkeyTextBox != tb)
        {
            _currentHotkeyTextBox.ClearValue(TextBlock.BackgroundProperty);
        }

        _currentHotkeyTextBox = tb;
        _currentHotkeyTextBox.Background = Brushes.LightYellow;
        _currentHotkeyTextBox.Focus();
    }

    /// <summary>ホットキーキャプチャ状態を解除する（ハイライト解除 + 状態リセット）。</summary>
    /// <param name="tb">解除対象のテキストボックス。</param>
    private void ExitHotkeyCaptureMode(TextBox tb)
    {
        tb.ClearValue(TextBlock.BackgroundProperty);
        if (_currentHotkeyTextBox == tb)
        {
            _currentHotkeyTextBox = null;
        }
    }

    /// <summary>キー押下をキャプチャしてホットキーとして設定する（各 TextBox の KeyDown）。</summary>
    private void OnHotkeyTextBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox tb) return;

        // 修飾キーのみの入力を無視
        if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin)
        {
            e.Handled = true;
            return;
        }

        // 修飾キーを取得
        var modifiers = HotKeyModifiers.None;
        if ((e.KeyModifiers & KeyModifiers.Control) != 0) modifiers |= HotKeyModifiers.Control;
        if ((e.KeyModifiers & KeyModifiers.Shift) != 0) modifiers |= HotKeyModifiers.Shift;
        if ((e.KeyModifiers & KeyModifiers.Alt) != 0) modifiers |= HotKeyModifiers.Alt;
        if ((e.KeyModifiers & KeyModifiers.Meta) != 0) modifiers |= HotKeyModifiers.Windows;

        // 修飾キーなし → 通常のテキスト入力として扱う
        if (modifiers == HotKeyModifiers.None) return;

        // 修飾キーあり → ホットキーとして設定
        var target = GetHotkeyTarget(tb);
        if (!target.HasValue) return;

        var setting = EsInput.CreateHotKey(modifiers, e.Key.ToEsKey());
        SetHotkey(target.Value, setting);
        tb.Text = setting.ToString();
        e.Handled = true;

        // キャプチャ状態を解除
        ExitHotkeyCaptureMode(tb);
    }

    /// <summary>テキストボックスからフォーカスが外れた時にテキスト入力をホットキーとして解釈する。</summary>
    private void OnHotkeyTextBoxLostFocus(object? sender, RoutedEventArgs e)
    {
        if (sender is not TextBox tb) return;

        var target = GetHotkeyTarget(tb);
        var text = tb.Text;
        if (string.IsNullOrWhiteSpace(text) || string.Equals(text, "(未設定)", StringComparison.Ordinal))
        {
            if (target.HasValue && GetCurrentHotkey(target.Value).Key != EsKey.None)
            {
                ClearHotkey(target.Value, tb);
            }
            return;
        }

        if (EsInput.TryParseHotKey(text, out var setting))
        {
            if (target.HasValue)
            {
                SetHotkey(target.Value, setting);
                // 表示を正規化
                tb.Text = setting.ToString();
            }
        }
        else
        {
            // 解釈できない場合は現在の設定値に戻す
            if (target.HasValue)
            {
                var current = GetCurrentHotkey(target.Value);
                tb.Text = current.Key == EsKey.None ? "(未設定)" : current.ToString();
            }
        }

        // キャプチャ状態を解除
        ExitHotkeyCaptureMode(tb);
    }

    /// <summary>TextBox に対応するホットキーターゲットを取得する。</summary>
    private HotkeyTarget? GetHotkeyTarget(TextBox tb)
    {
        if (tb == SelectScreenTextBox) return HotkeyTarget.SelectScreen;
        if (tb == WindowSelectTextBox) return HotkeyTarget.WindowSelect;
        if (tb == AreaSelectTextBox) return HotkeyTarget.AreaSelect;
        return null;
    }

    /// <summary>指定されたターゲットにホットキーを設定する。</summary>
    private void SetHotkey(HotkeyTarget target, HotKeySetting setting)
    {
        switch (target)
        {
            case HotkeyTarget.SelectScreen: _viewModel.Settings.SelectScreenHotKey = setting; break;
            case HotkeyTarget.WindowSelect: _viewModel.Settings.WindowSelectHotKey = setting; break;
            case HotkeyTarget.AreaSelect: _viewModel.Settings.AreaSelectHotKey = setting; break;
        }
    }

    /// <summary>指定されたターゲットの現在のホットキーを取得する。</summary>
    private HotKeySetting GetCurrentHotkey(HotkeyTarget target) => target switch
    {
        HotkeyTarget.SelectScreen => _viewModel.Settings.SelectScreenHotKey,
        HotkeyTarget.WindowSelect => _viewModel.Settings.WindowSelectHotKey,
        HotkeyTarget.AreaSelect => _viewModel.Settings.AreaSelectHotKey,
        _ => EsInput.NoHotKey
    };

    private void OnClearSelectScreenClick(object? sender, RoutedEventArgs e)
        => ClearHotkey(HotkeyTarget.SelectScreen, SelectScreenTextBox);

    private void OnClearWindowSelectClick(object? sender, RoutedEventArgs e)
        => ClearHotkey(HotkeyTarget.WindowSelect, WindowSelectTextBox);

    private void OnClearAreaSelectClick(object? sender, RoutedEventArgs e)
        => ClearHotkey(HotkeyTarget.AreaSelect, AreaSelectTextBox);

    /// <summary>指定されたホットキーをクリアして表示を更新する。</summary>
    private void ClearHotkey(HotkeyTarget target, TextBox textBox)
    {
        SetHotkey(target, EsInput.NoHotKey);
        textBox.Text = "(未設定)";
    }

}


