using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using EsUtil.Platform.Core.Imaging;
using EsUtil.Platform.Core.Native.Win;
using EsUtil.Platform.Core;
using EsUtil.Feature.Thumbnail;
using EsUtil.SaveEvidence.App.AvaloniaUI.Logging;
using EsUtil.SaveEvidence.App.Core.Models;
using EsUtil.SaveEvidence.App.Core.Services;
using EsUtil.SaveEvidence.App.Core.ViewModels;
using EsUtil.Ui.AvaloniaUI.Interop;
using EsUtil.Ui.AvaloniaUI.Interop.Imaging;
using EsUtil.Ui.AvaloniaUI.Thumbnail;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EsUtil.SaveEvidence.App.AvaloniaUI.Views.Pages;

/// <summary>Undo / Redo スタックの画像履歴を一覧表示するページ。</summary>
/// <remarks>
/// Undo / Redo スタック（<see cref="UndoHistory"/>・DI シングルトン）と現在のプレビュー画像
/// （<see cref="MainViewModel.PreviewImage"/>・DI シングルトン）を
/// 時系列順（新しい → 古い）にサムネイル表示する。<br/>
/// 表示順は「Redo（新しい）→ 現在 → Undo（古い）」の固定。<br/>
/// 現在のキャプチャページに表示中の画像は青枠（IsCurrent）で強調する。<br/>
/// 表示モード（特大 / 大 / 中）は <see cref="Settings.UndoViewModeIndex"/> に保存・復元される。<br/>
/// 表示モードの復元・保存、ToggleButton 同期、ページ表示時の再構築は <see cref="ViewModePageBase"/> に共通化する。<br/>
/// <b>表示用の射影（アイコンサイズへの縮小）は背景で生成する</b>（<see cref="IThumbnailGenerationScheduler"/>。
/// ページが表示されている間は並列、隠れている間は 1 件ずつ）。 生成が終わるまでの行は代替画像を表示する。<br/>
/// <b>履歴が変わったら隠れていても再構築する</b>（低負荷で生成し、ページへ切り替えるときに備える）。<br/>
/// サムネイルのダブルクリックで一時ファイルに保存し、OS の既定アプリで開く。
/// </remarks>
public sealed partial class UndoPage : ViewModePageBase
{
    private readonly UndoViewModel _viewModel = null!;

    /// <summary>Undo / Redo スタック（DI から取得するシングルトン。 CapturePage と共有）。</summary>
    private readonly UndoHistory _undoHistory = null!;

    /// <summary>アプリケーションロガー。</summary>
    private static readonly ILogger s_logger = AppLog.CreateLogger("UndoPage");

    /// <summary>背景の表示用の射影の生成（非表示では 1 件ずつ、表示中は並列）。</summary>
    /// <remarks>ページはアプリの生存期間で 1 つ生成されるため、明示的に破棄しない（終了時にプロセスごと解放される）。</remarks>
    private readonly IThumbnailGenerationScheduler _thumbnailScheduler = null!;

    /// <summary>生成中の要求（一覧の位置と対応する）。</summary>
    private readonly List<IThumbnailGenerationScheduler.ThumbnailRequest?> _thumbnailRequests = [];

    /// <summary>一覧へ設定した表示用の射影（アイテムを差し替えたときに解放する）。</summary>
    private readonly List<EsBitmapAdapter> _adapters = [];

    /// <summary>一覧に並べた元画像（一覧の位置と対応する。 コピーに使う）。</summary>
    private readonly List<EsReadOnlyBitmap> _sources = [];

    /// <summary>Ctrl+C を登録したウィンドウ（未添付の間は null）。</summary>
    private TopLevel? _shortcutTopLevel;

    /// <summary>最後に優先度を付けた可視領域の上端（変わっていなければ付け直さない）。</summary>
    private double _lastViewportTop = double.NaN;

    /// <summary>最後に優先度を付けた可視領域の下端。</summary>
    private double _lastViewportBottom = double.NaN;

    /// <summary>最後に一覧を構築したときの履歴の状態（同じなら再構築しない）。</summary>
    /// <param name="Size">表示モードから決まる長辺の上限（ピクセル）。</param>
    /// <param name="RedoCount">Redo スタックの段数。</param>
    /// <param name="UndoCount">Undo スタックの段数。</param>
    /// <param name="Current">現在のプレビュー画像（<b>参照で比べる</b>）。</param>
    private readonly record struct BuiltState(int Size, int RedoCount, int UndoCount, EsReadOnlyBitmap? Current);

    /// <summary>最後に一覧を構築したときの履歴の状態（未構築は null）。</summary>
    private BuiltState? _built;

    /// <summary>UndoPage を初期化する。</summary>
    public UndoPage()
    {
        InitializeComponent();

        if (Design.IsDesignMode) return;

        _viewModel = Program.ServiceProvider.GetRequiredService<UndoViewModel>();
        _undoHistory = Program.ServiceProvider.GetRequiredService<UndoHistory>();
        DataContext = _viewModel;

        _thumbnailScheduler = ThumbnailCore.CreateScheduler(OnThumbnailGenerateError);

        // 見え方が変わったら（スクロール・サイズ変更・行数の変化）優先度を付け直す
        UndoListBox.LayoutUpdated += (_, _) => UpdateThumbnailPriorities();
        UndoListBox.ScrollChanged += (_, _) => UpdateThumbnailPriorities();
        UndoListBox.ItemActivated += OnItemActivated;

        // 右クリックのメニュー: 選択中の画像をコピーする（Ctrl+C も同じ処理）
        UndoListBox.ContextMenu = CreateListMenu();

        InitializeViewModePage(
            Program.SettingsService,
            Program.ServiceProvider.GetRequiredService<MainViewModel>(),
            ExtraLargeButton, LargeButton, MediumButton);

        // 履歴が変わったら（キャプチャ・貼り付け・戻す / やり直し）隠れていても一覧を追従させる
        // （表示されていない間は低負荷で生成するため、キャプチャページの動作に影響しない）
        MainViewModel.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(MainViewModel.PreviewImage), StringComparison.Ordinal))
            {
                RebuildList();
            }
        };
    }

    /// <summary>ビジュアル ツリーへ添付されたときに Ctrl+C をウィンドウへ登録する。</summary>
    /// <param name="e">添付の情報。</param>
    /// <remarks>
    /// 一覧にフォーカスが無い場合も効かせるため、ページではなく <see cref="TopLevel"/>（ウィンドウ）へ<br/>
    /// トンネル段階で登録する。 表示されていない間は <see cref="OnKeyDown"/> が何もしない。
    /// </remarks>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        DetachShortcutHandler();
        _shortcutTopLevel = TopLevel.GetTopLevel(this);
        _shortcutTopLevel?.AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    /// <summary>ビジュアル ツリーから外れたときに Ctrl+C の登録を解除する。</summary>
    /// <param name="e">解除の情報。</param>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DetachShortcutHandler();
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>Ctrl+C の登録を解除する。</summary>
    private void DetachShortcutHandler()
    {
        _shortcutTopLevel?.RemoveHandler(KeyDownEvent, OnKeyDown);
        _shortcutTopLevel = null;
    }

    /// <summary>ページの表示状態に合わせて表示用の射影の生成の負荷を切り替える。</summary>
    /// <param name="isVisible">表示された場合は true、隠された場合は false。</param>
    /// <inheritdoc/>
    protected override void OnPageVisibilityChanged(bool isVisible) => _thumbnailScheduler.IsActive = isVisible;

    /// <summary>起動後にページを表示する前に一覧を構築し、サムネイルを低負荷で生成しておく。</summary>
    /// <remarks>
    /// <b>起動を遅くしない</b>: 呼ぶのはウィンドウの表示と最初の描画が終わった後（<see cref="MainWindow"/>）。<br/>
    /// <b>キャプチャページの動作に影響しない</b>: ページは表示されていないため、生成の負荷は 1 件ずつ（低負荷）になる
    /// （負荷の判断は <see cref="OnPageVisibilityChanged"/> が持つ）。<br/>
    /// 起動直後の履歴は空の場合が多いが、以降は履歴の変化を購読して追従するため、最初の切り替えでは
    /// 生成済みのサムネイルがそのまま並ぶ（<see cref="RebuildList"/> の再構築の省略）。
    /// </remarks>
    internal void WarmUp()
    {
        RebuildList();
        s_logger.LogThumbnailWarmUp("履歴", _thumbnailRequests.Count);
    }

    /// <summary>現在の表示モードのインデックス（0=特大, 1=大, 2=中）。</summary>
    protected override int SelectedViewModeIndex
    {
        get => _viewModel.SelectedViewModeIndex;
        set => _viewModel.SelectedViewModeIndex = value;
    }

    /// <summary>保存済みの表示モードを ViewModel へ復元する。</summary>
    /// <remarks>
    /// <see cref="Settings.UndoViewModeIndex"/> を
    /// <see cref="UndoViewModel.SelectedViewModeIndex"/> へ反映する。<br/>
    /// 値の範囲チェックは <see cref="ViewModeDisplay.ClampIndex"/> に委譲する。
    /// </remarks>
    protected override void RestoreViewModeSettings()
    {
        _viewModel.SelectedViewModeIndex = ViewModeDisplay.ClampIndex(SettingsService.Current.UndoViewModeIndex);
    }

    /// <summary>現在の表示モードを設定へ保存する。</summary>
    /// <remarks>表示モード切替のたびに呼び出し、設定ファイルへ反映する。</remarks>
    protected override void SaveViewModeSettings()
    {
        SettingsService.Current.UndoViewModeIndex = _viewModel.SelectedViewModeIndex;
        SettingsService.SaveDeferred();
    }

    /// <summary>Undo / Redo 履歴と現在の画像を読み込んで一覧を再構築する。</summary>
    protected override void ReloadItems() => RebuildList();

    /// <summary>一覧を再構築する（表示モード変更時・ページ表示時・履歴変更時に呼び出し）。</summary>
    /// <remarks>
    /// <b>表示用の射影は背景で生成する</b>: 一覧の構築では縮小せず、全行を代替画像で表示してから
    /// <see cref="IThumbnailGenerationScheduler"/> へ依頼し、生成が終わった 1 行から差し替える<br/>
    /// （一覧の表示を縮小の時間で待たせない。 生成中でも生成済みのサムネイルは表示される）。<br/>
    /// <b>見えている行を先に生成する</b>（その中では上方の行が先。 <see cref="ThumbnailPriority"/>）。<br/>
    /// <b>履歴が変わっていなければ何もしない</b>（前回の構築で作った 1 行をそのまま使う。
    /// ページを表示するたびに生成し直すと、先読みした結果が無駄になる）。
    /// </remarks>
    private void RebuildList()
    {
        if (_undoHistory is null) return;

        var size = GetIconSize();
        var redo = _undoHistory.GetRedoHistory();
        var undo = _undoHistory.GetUndoHistory();
        var current = MainViewModel.PreviewImage;

        // 前回と同じ履歴なら再構築しない（生成済みのサムネイルをそのまま表示する）
        if (_built is { } built
            && built.Size == size
            && built.RedoCount == redo.Count
            && built.UndoCount == undo.Count
            && ReferenceEquals(built.Current, current))
        {
            return;
        }

        _built = new BuiltState(size, redo.Count, undo.Count, current);

        // 前回の生成要求を破棄する（別の寸法・別の一覧向けの生成を残さない）
        _thumbnailScheduler.Clear();
        _thumbnailRequests.Clear();
        _sources.Clear();
        _lastViewportTop = double.NaN;
        _lastViewportBottom = double.NaN;

        // 生成の負荷はページの表示状態に従う（表示中は並列・非表示では 1 件ずつ）
        _thumbnailScheduler.IsActive = IsVisible;

        var placeholder = ThumbnailCore.GetPlaceholder(size);
        var sources = _sources;

        // 新しい一覧を先に組み、旧一覧の射影は表示から外れた後に解放する
        // （表示が旧サムネイルを参照している間に破棄すると、描画が破棄済みバッファへ触れて例外になる）。
        UndoListBox.ClearItems();
        UndoListBox.ImageWidth = size;
        foreach (var adapter in _adapters)
        {
            adapter.Dispose();
        }

        _adapters.Clear();

        void AddItem(EsReadOnlyBitmap source, string label, bool isCurrent)
        {
            // 強調は選択（提示層は「現在項目」を持たない）で表す
            var index = UndoListBox.Add(placeholder, label, tag: source);
            if (isCurrent)
            {
                UndoListBox.SelectedIndex = index;
            }

            sources.Add(source);
        }

        // 1. Redo スタック（新しい順。 _redoStack[0] が現在に最も近い未来）
        // UndoHistory はコアの画像を保持し、表示境界で非所有アダプタ（IImage）へ変換する。
        // 一覧は小さく表示するため、表示用の射影（面積平均の縮小）を作る（等倍のままだと画像 1 枚につき元寸法の複製が
        // 残る）。 射影の生成は背景へ回し、ここでは生成元の画像だけを控える。
        for (var i = 0; i < redo.Count; i++)
        {
            AddItem(redo[i], $"やり直し {i + 1}", isCurrent: false);
        }

        // 2. 現在の画像（青枠で強調）
        if (current is not null)
        {
            AddItem(current, "現在", isCurrent: true);
        }

        // 3. Undo スタック（新しい順。 _stack[^1] が現在の直前）
        for (var i = undo.Count - 1; i >= 0; i--)
        {
            AddItem(undo[i], $"元に戻す {undo.Count - i}", isCurrent: false);
        }

        _viewModel.ItemCount = sources.Count;

        // 生成の負荷はページの表示状態に従う（表示中は並列・非表示では 1 件ずつ）
        for (var i = 0; i < sources.Count; i++)
        {
            _thumbnailRequests.Add(_thumbnailScheduler.Enqueue(
                ThumbnailPriority.Background(i), MakeThumbnailWork(i, sources[i], size)));
        }

        // レイアウト済みなら直ちに、未なら LayoutUpdated が可視領域の確定後に呼ぶ
        UpdateThumbnailPriorities();
    }

    /// <summary>見えている行を先に生成するよう、未実行の要求の優先度を付け直す。</summary>
    /// <remarks>
    /// 可視領域はスクロールの位置と高さから求め、行の位置は一覧のコンテナの配置から取る
    /// （一覧は折り返しパネルで全件を実体化するため、行の配置がそのまま内容の座標になる）。<br/>
    /// <b>見え方が変わっていない場合は何もしない</b>（レイアウトのたびに全件を走査しない）。
    /// </remarks>
    private void UpdateThumbnailPriorities()
    {
        if (_thumbnailRequests.Count == 0) return;

        var top = UndoListBox.Offset.Y;
        var bottom = top + UndoListBox.Viewport.Height;
        if (top == _lastViewportTop && bottom == _lastViewportBottom) return;

        _lastViewportTop = top;
        _lastViewportBottom = bottom;

        for (var i = 0; i < _thumbnailRequests.Count; i++)
        {
            if (_thumbnailRequests[i] is not { } request) continue;

            var bounds = UndoListBox.GetSlotBounds(i);
            if (bounds.IsEmpty) continue;

            _thumbnailScheduler.TryReprioritize(
                request, ThumbnailPriority.FromRange(bounds.Y, bounds.Bottom, top, bottom, i));
        }
    }

    /// <summary>1 行分の表示用の射影（アイコンサイズへの縮小）の生成処理を生成する。</summary>
    /// <param name="index">結果を設定する項目の添字。</param>
    /// <param name="source">生成元の画像（借用。 <see cref="UndoHistory"/> または <see cref="MainViewModel"/> が保持する）。</param>
    /// <param name="size">表示する長辺の上限（ピクセル）。</param>
    /// <returns>生成処理。</returns>
    /// <remarks>
    /// 縮小は背景スレッドで行い、一覧への設定だけを UI スレッドで行う。<br/>
    /// 一覧が差し替わった後（<see cref="IThumbnailGenerationScheduler.Clear"/> の後）の結果は、作った射影を解放して捨てる。
    /// </remarks>
    private Func<CancellationToken, ValueTask> MakeThumbnailWork(int index, EsReadOnlyBitmap source, int size)
        => token =>
        {
            token.ThrowIfCancellationRequested();

            var adapter = new EsBitmapAdapter(source, size);

            // 表示用の射影（面積平均の縮小）をここ（背景）で作る
            // （射影は初回の参照で作るため、描画時に UI スレッドで作ると 1 枚あたり数 ms の描画の停止になる）
            _ = adapter.Size;

            Dispatcher.UIThread.Post(() =>
            {
                if (token.IsCancellationRequested)
                {
                    // 一覧が差し替わった後の結果は捨てる（作った射影を解放する）
                    adapter.Dispose();
                    return;
                }

                _adapters.Add(adapter);
                UndoListBox.SetImage(index, adapter.GetEsBitmap());
            });

            return ValueTask.CompletedTask;
        };

    /// <summary>背景の生成で想定外の例外が発生したときに記録する（一覧は継続する）。</summary>
    /// <param name="ex">発生した例外。</param>
    private static void OnThumbnailGenerateError(Exception ex) => s_logger.LogThumbnailGenerateError(ex);

    /// <summary>サムネイルのダブルクリック時に一時ファイルへ保存し、OS の既定アプリ（外部ツール）で開く。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">2 回押しのイベント引数（対象の画像は <see cref="ThumbnailActivatedEventArgs.Tag"/>）。</param>
    /// <remarks>
    /// Undo / Redo スタックの画像はファイルではなく Bitmap のため、
    /// 一時フォルダに PNG として保存してから <see cref="Process.Start()"/> で開く。
    /// </remarks>
    private void OnItemActivated(object? sender, ThumbnailActivatedEventArgs e)
    {
        // 一覧が保持するのは表示用の射影（縮小済み）であるため、保存には元の画像を使う
        if (e.Tag is not EsReadOnlyBitmap source) return;

        try
        {
            var tempFile = Path.Combine(Path.GetTempPath(), $"SaveEvidence_undo_{Guid.NewGuid():N}.png");

            // 保存形式（拡張子からの判別）とエンコードはコアの画像型が単一所有する。
            source.Save(tempFile);

            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = tempFile,
                UseShellExecute = true
            };
            process.Start();
        }
        catch (Exception ex) when (EsErrors.IsRecoverable(ex))
        {
            // 外部ツールで開けなくてもユーザー操作を妨げない
        }
    }

    /// <summary>一覧の右クリック メニュー（コピー）を作る。</summary>
    /// <returns>右クリックで表示するメニュー。</returns>
    /// <remarks>項目の可否は開くたびに評価する（メニューは 1 度だけ作り、表示のたびに作り直さない）。</remarks>
    private ContextMenu CreateListMenu()
    {
        var copy = new MenuItem { Header = "コピー" };
        copy.Click += (_, _) => CopySelected();

        var menu = new ContextMenu { Items = { copy } };
        menu.Opening += (_, _) => copy.IsEnabled = SelectedSource() is not null;
        return menu;
    }

    /// <summary>選択中の画像をクリップボードへコピーする。</summary>
    /// <remarks>
    /// 一覧は表示用の射影（縮小済み）を保持するため、コピーにはタグの元画像を使う（等倍で貼り付けられる）。<br/>
    /// 書き込みは 4 UI 版で共通の <see cref="WinClipboardImage"/>（<c>CF_DIB</c>）が担う。
    /// </remarks>
    private void CopySelected()
    {
        if (SelectedSource() is not { } source) return;
        var handle = TopLevel.GetTopLevel(this)?.TryGetPlatformHandle().ToEsPlatformHandle().Handle ?? 0;
        if (handle == IntPtr.Zero) return;

        if (!WinClipboardImage.TryWrite(source, handle))
        {
            s_logger.LogClipboardCopyUnavailable();
        }
    }

    /// <summary>選択中の項目の元画像を取得する。</summary>
    /// <returns>選択中の元画像。 未選択の場合は null。</returns>
    private EsReadOnlyBitmap? SelectedSource()
    {
        var index = UndoListBox.SelectedIndex;
        return index >= 0 && index < _sources.Count ? _sources[index] : null;
    }

    /// <summary>Ctrl+C で選択中の画像をコピーする。</summary>
    /// <param name="sender">イベント送信元。</param>
    /// <param name="e">キーイベント。</param>
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (!IsEffectivelyVisible || (e.KeyModifiers & KeyModifiers.Control) == 0 || e.Key != Key.C) return;

        e.Handled = true;
        CopySelected();
    }
}


