# App.Core API リファレンス

`App.Core` は UI フレームワーク非依存のモデル・ユーティリティ・ViewModel を提供します。 名前空間は `App.AvaloniaUI` と同一の `EsUtil.SaveEvidence.*` です。

## 目次 <!-- omit from toc -->

- [1. 公開 API の可視性](#1-公開-api-の可視性)
- [2. `Enums.AppPage`（列挙型）](#2-enumsapppage列挙型)
- [3. `Enums.ThemeMode`（列挙型）](#3-enumsthememode列挙型)
- [4. `Models.Settings`（クラス）](#4-modelssettingsクラス)
- [5. `Services.ISettingsService` / `Services.SettingsService`（クラス）](#5-servicesisettingsservice--servicessettingsserviceクラス)
- [6. `EsRectInt` の JSON コンバーター（EsUtil.Platform.Core へ移設）](#6-esrectint-の-json-コンバーターesutilplatformcore-へ移設)
- [7. `Services.IImageWriter`（インターフェース）](#7-servicesiimagewriterインターフェース)
- [8. `Models.FileNameTemplate`（静的クラス）](#8-modelsfilenametemplate静的クラス)
  - [8.1 テンプレートの書式](#81-テンプレートの書式)
- [9. `Models.UndoHistory`（クラス）](#9-modelsundohistoryクラス)
- [10. ホットキー文字列の解釈（EsUtil.Platform.Core へ移設）](#10-ホットキー文字列の解釈esutilplatformcore-へ移設)
- [11. `Models.ThumbnailScheduler`（内部・クラス）](#11-modelsthumbnailscheduler内部クラス)
- [12. `Models.ThumbnailPriority`（内部・構造体）](#12-modelsthumbnailpriority内部構造体)
- [13. `ViewModels.ViewModeDisplay`（内部・静的クラス）](#13-viewmodelsviewmodedisplay内部静的クラス)
- [14. `ViewModels.FolderViewViewModel`（クラス）](#14-viewmodelsfolderviewviewmodelクラス)
- [15. `ViewModels.UndoViewModel`（クラス）](#15-viewmodelsundoviewmodelクラス)
- [16. `ViewModels.MainViewModel`（クラス）](#16-viewmodelsmainviewmodelクラス)
  - [16.1 コンストラクター](#161-コンストラクター)
  - [16.2 主なプロパティ](#162-主なプロパティ)
  - [16.3 主な操作](#163-主な操作)
  - [16.4 UI 依存の注入点](#164-ui-依存の注入点)
- [17. `Services.StatusMessages`（静的クラス）](#17-servicesstatusmessages静的クラス)
  - [17.1 通知と画像の差し替えの順序](#171-通知と画像の差し替えの順序)
- [18. `Services.AppPalette`（静的クラス）](#18-servicesapppalette静的クラス)
- [19. `Services.NavPanelMetrics`（静的クラス）](#19-servicesnavpanelmetrics静的クラス)
- [20. `Services.StartupPreviewImage`（静的クラス）](#20-servicesstartuppreviewimage静的クラス)
- [21. `Services.EnumDisplayNames`（静的クラス）](#21-servicesenumdisplaynames静的クラス)
- [22. `Services.ColorTextFormatDisplay`（静的クラス）](#22-servicescolortextformatdisplay静的クラス)
- [23. `Services.StatusBarMetrics`（静的クラス）](#23-servicesstatusbarmetrics静的クラス)
- [24. `Services.SettingsMetrics`（静的クラス）](#24-servicessettingsmetrics静的クラス)
- [25. `Services.ThumbnailTileMetrics`（静的クラス）](#25-servicesthumbnailtilemetrics静的クラス)
- [26. `Services.AppIdentity`（静的クラス）](#26-servicesappidentity静的クラス)
- [27. `Services.WindowMetrics` / `Services.WindowLayout`（静的クラス）](#27-serviceswindowmetrics--serviceswindowlayout静的クラス)
- [28. `Services.WindowMenu`](#28-serviceswindowmenu)
- [29. `Icons.AppIcons`（内部・静的クラス）](#29-iconsappicons内部静的クラス)
- [30. `Services.ZoomMenuLevels`（静的クラス）](#30-serviceszoommenulevels静的クラス)
- [31. 依存関係](#31-依存関係)
- [32. `Services.ToolbarMetrics`（静的クラス）](#32-servicestoolbarmetrics静的クラス)
- [33. ウィンドウ配置の復元規則（EsUtil.Platform.Core へ移設）](#33-ウィンドウ配置の復元規則esutilplatformcore-へ移設)
- [34. `Icons.CaptureIconFiles`（静的クラス）](#34-iconscaptureiconfiles静的クラス)
- [35. `Services.LogLevelText`（内部・静的クラス）](#35-serviceslogleveltext内部静的クラス)
- [36. `Services.FileSystemActions`（静的クラス）](#36-servicesfilesystemactions静的クラス)
- [37. `Services.ClipboardImage`（静的クラス）](#37-servicesclipboardimage静的クラス)
- [38. `Services.StatusBarTexts`（静的クラス）](#38-servicesstatusbartexts静的クラス)
- [39. `Services.LogFileActions`（静的クラス）](#39-serviceslogfileactions静的クラス)
- [40. `Enums.LogOutputLevel`（列挙型）](#40-enumslogoutputlevel列挙型)
- [41. `Models.FolderAlias` / `Models.FolderAliasCollection` / `Models.FolderAliasDefaults`（クラス）](#41-modelsfolderalias--modelsfolderaliascollection--modelsfolderaliasdefaultsクラス)
- [42. `Services.FolderAliasResolver`（静的クラス）](#42-servicesfolderaliasresolver静的クラス)
- [43. `Services.ColorSelectorTabSettingsGroup`（静的クラス）](#43-servicescolorselectortabsettingsgroup静的クラス)
- [44. `Services.TextRecognitionSelectionModeDisplay`（静的クラス）](#44-servicestextrecognitionselectionmodedisplay静的クラス)

## 1. 公開 API の可視性

| 型 | 可視性 | 参照可能なアセンブリ |
| --- | --- | --- |
| `Enums.AppPage` / `Enums.ThemeMode` / `Enums.LogOutputLevel` | `public` | 任意 |
| `Models.Settings` / `Models.FileNameTemplate` / `Models.UndoHistory` | `public` | 任意 |
| `Models.FolderAlias` / `Models.FolderAliasCollection` / `Models.FolderAliasDefaults` | `public` | 任意 |
| `Services.FolderAliasResolver` | `public` | 任意 |
| `Services.ISettingsService` / `Services.SettingsService` | `public` | 任意 |
| `Services.StatusMessages` / `Services.AppPalette` / `Services.NavPanelMetrics` / `Services.StartupPreviewImage` / `Services.EnumDisplayNames` / `Services.ColorTextFormatDisplay` / `Services.SettingsMetrics` / `Services.ToolbarMetrics` / `Services.ZoomMenuLevels` / `Icons.CaptureIconFiles` | `public` | 任意 |
| `Services.IImageWriter` | `public` | 任意 |
| `Services.FileSystemActions` | `public` | 任意 |
| `Services.LogFileActions` | `public` | 任意 |
| `Services.ColorSelectorTabSettingsGroup` | `public` | 任意 |
| `Services.TextRecognitionSelectionModeDisplay` | `public` | 任意 |
| `Services.ClipboardImage` | `public` | 任意（MewUI 版が使う。 画像クリップボードの API を持たない UI のため） |
| `Models.ThumbnailScheduler` | `internal` | 同上 |
| `Models.ThumbnailPriority` | `internal` | 同上 |
| `Icons.AppIcons` | `internal` | 同上 |
| `ViewModels.ViewModeDisplay` | `internal` | 同上 |
| `Services.LogLevelText` | `internal` | 同上（4 つの UI 版の `AppLog` が使う） |
| `Native.WinRecycleBin` | `internal` | 同上（`Services.FileSystemActions` だけが使う） |
| `Native.WinClipboardDib` | `internal` | 同上（`Services.ClipboardImage` とテストが使う） |
| `Native.WinKnownFolder` | `internal` | 同上（`Services.FolderAliasResolver` だけが使う。 既知フォルダのパスを `SHGetKnownFolderPath` で取得する） |
| `ViewModels.FolderViewViewModel` / `ViewModels.UndoViewModel` / `ViewModels.MainViewModel` | `public` | 任意 |

## 2. `Enums.AppPage`（列挙型）

ナビゲーションページの識別子（`Capture` / `FolderView` / `Undo` / `Settings`）。

## 3. `Enums.ThemeMode`（列挙型）

テーマモード。 各メンバーは `System.ComponentModel.DescriptionAttribute` で表示名を保持します。

## 4. `Models.Settings`（クラス）

アプリケーションの設定を表すデータモデルです（`ObservableObject` を継承し、`[ObservableProperty]` で変更通知を発行）。

UI フレームワークの型ではなく、UI 非依存の型（`EsRectInt` / `EsWindowState`）で保持します。 永続化ロジックは含まず、読み書きは `Services.SettingsService` を介します。

| プロパティ（抜粋） | 型 | 説明 |
| --- | --- | --- |
| `MainWindowBounds` | `EsRectInt?` | MainWindow の位置とウィンドウ枠を含む外寸（画面物理ピクセル。 4 UI 版で共通） |
| `MainWindowState` | `EsWindowState` | MainWindow のウィンドウ状態 |
| `SelectScreenHotKey` / `WindowSelectHotKey` / `AreaSelectHotKey` | `HotKeySetting` | グローバルホットキー |
| `FileNameTemplate` / `SaveFolderPath` | `string` | ファイル名テンプレート・保存先フォルダ |
| `FolderAliases` | `FolderAliasCollection` | 保存先フォルダのパスで `{名前}` / `{別名}` として使える別名の一覧（設定ファイルに無い場合は既定の 18 件。 §41） |
| `ThemeMode` | `ThemeMode` | テーマモード |
| `LogOutputLevel` | `LogOutputLevel` | ログの出力レベル（このレベル以上の記録だけをファイルへ書く。 `Trace` = すべて（既定）〜 `Critical` = 重大。 変更は再起動なしで反映） |
| `ColorTextFormat` | `ColorTextFormat`（EsUtil.Platform.Core.Palette） | 色選択コントロールの入力欄へ出す表記（`NameWithAlpha` = 色名 + 不透明度 / `HexCode` = `#AARRGGBB`）。 保存値は変わらない |
| `TextRecognitionEngine` | `TextRecognitionEngine`（EsUtil.Feature.TextRecognition） | 文字認識（OCR）のエンジン（`Auto` = 利用できるものを優先順に試す（既定）/ `OneOcr` / `RapidOcr` / `WindowsOcr`） |
| `TextRecognitionSelectionMode` | `TextRecognitionSelectionMode`（EsUtil.Feature.TextRecognition） | 文字認識の結果をドラッグで選択する方式（`Line` = 行選択方式（既定）/ `Rectangle` = 矩形選択方式）。 設定ページの「文字認識設定」と、認識結果の文字の上の右クリック メニューで切り替える |
| `IsNavigationExpanded` | `bool` | ナビゲーションパネルの展開状態 |
| `StartupPreview` | `StartupPreviewMode` | 起動直後のキャプチャ ページに置く画像（`Gradient` = グラデーション画像 / `Blank` = 空白。 既定は `Gradient`） |
| `AutoSave` | `bool` | 自動保存（有効な間は画像が変わるたびに保存する。 4 UI 版で共有。 既定は無効） |
| `HideTaskbarOnCapture` | `bool` | キャプチャ時にタスク バーを隠す（撮影画像に写さない。 4 UI 版で共有。 既定は無効） |
| `UseWindowsGraphicsCapture` | `bool` | 画面の取得に Windows.Graphics.Capture を使う（既定は無効 = GDI。 4 UI 版で共有） |
| `HideCaptureBorder` | `bool` | 撮影中の枠を消す（既定は無効。 **`UseWindowsGraphicsCapture` がオンのときだけ効く**。 Windows 11 / ビルド 22000 未満では無視される） |
| `FolderExtraLargeIconSize` / `FolderLargeIconSize` / `FolderMediumIconSize` | `int` | 保存フォルダのアイコンサイズ |

## 5. `Services.ISettingsService` / `Services.SettingsService`（クラス）

設定の読み書きを提供します。 保存先は `%LOCALAPPDATA%\SaveEvidence\settings.json` です。

| メンバー | 説明 |
| --- | --- |
| `SettingsService(JsonSerializerContext)` | JSON ソース生成コンテキストを指定して初期化する（必須。 既定の引数は持たない） |
| `Current` | 現在の設定オブジェクト（`Settings`） |
| `SaveFailed` | 設定の保存に失敗したときに発生するイベント（引数は `SaveFailedEventArgs`。 例外は投げない） |
| `Save()` | 設定をファイルへ保存する（前回保存時と同一の JSON なら書き込まない） |

- 排他制御（`Lock`）によりスレッドセーフな読み書きを保証します。
- **設定ファイルが無い場合は起動時に既定値で作成します**（初回起動から全項目がファイルに揃う）。 読めない既存ファイルは上書きしません（一時的な読み取り失敗で利用者の設定を失わないため）。
- 別名の展開先が旧表記（`MyPictures` などの名前）なら、読み込み時に `shell:` 表記へ読み替えます。 shell コマンドでない指定（独自のパス）は「既定パスの目安」へ移します（§41）。
- 読み込みの失敗は握りつぶし、既定値で続行します（設定ファイル破損で起動できなくならないようにするため）。
- **書き込みの失敗は `SaveFailed` で通知します**（例外にしない）。 記録（ログ）はホスト（アプリ）が行います（[`.github/例外処理規約.md`](../../../.github/例外処理規約.md) §4）。 イベントは排他制御の外で発火するため、ハンドラーから `Save()` を呼んでもデッドロックしません。
- `SaveFailedEventArgs` は `Error`（例外）と `FilePath`（保存しようとしたパス）を持ちます。 設定と画像の保存が同じ型を使います。
- enum は名前で保存します（例: `"ThemeMode": "Dark"`）。 enum の変換器は AOT 対応のジェネリック版（型ごとに指定）を使用します。
- **ソース生成コンテキストは必須です**（反射ベースのシリアル化はトリミング / Native AOT で公開プロパティが削除され、設定が空 `{}` になるため、本体は反射経路を持ちません）。
- 書式（インデント・コメント許容・末尾カンマ許容・矩形の 4 項目保存）は、ソース生成の有無にかかわらず共通です。

> **トリミング / Native AOT**: コンテキストを注入しないと設定が空（`{}`）になります。 コンテキストは `Settings` を参照する側のアセンブリに置いてください（同一コンパイル内では MVVM のソース生成結果を JSON のソース生成が見られないため）。

## 6. `EsRectInt` の JSON コンバーター（EsUtil.Platform.Core へ移設）

`EsRectInt` の JSON の保存形式（`X` / `Y` / `Width` / `Height` のみを読み書きし、未知のプロパティは無視、欠落は 0）は **`EsUtil.Platform.Core.Geometry.EsRectIntJsonConverter` が単一所有**します（2026-10-23 に本プロジェクトから移設）。

- 保存形式は型の形（読み取り専用プロパティを持つこと）から決まるため、アプリごとに実装すると**保存形式が食い違う**。
- `SettingsService.CreateJsonOptions` はこの型を登録する（既存の `settings.json` はそのまま読み込める）。

## 7. `Services.IImageWriter`（インターフェース）

画像（`EsReadOnlyBitmap`）をファイルへ書き込むサービスの抽象です。

| メソッド | 説明 |
| --- | --- |
| `Save(EsReadOnlyBitmap image, string filePath)` | 画像を指定パスへ書き込む（**拡張子が形式を決める**。 実体はコアの `EsReadOnlyBitmap.Save` へ委譲し、未対応の拡張子は `NotSupportedException`） |

- UI フレームワーク非依存（コアの画像のみに依存）です。 本番の実装は **`EsBitmapImageWriter`（本プロジェクトの 1 型）だけ**で、コアの保存へ委譲します（UI ごとの実装を持たないため、保存結果が UI で食い違わない）。
- テストではモックに差し替え、ヘッドレス不要で検証できます。

**`EsBitmapImageWriter`（sealed class : `IImageWriter`。 唯一の本番実装）**:

| メンバー | シグネチャ | 説明 |
| --- | --- | --- |
| `Save` | `void Save(EsReadOnlyBitmap image, string filePath)` | 画像を指定パスへ書き込む（コアの `EsReadOnlyBitmap.Save` へ委譲） |

- **Windows 専用です**（`SupportedOSPlatform("windows")`）。 保存の実体（コアの WIC = `windowscodecs.dll`）が Windows 専用のためです。 利用側の両アプリは `net11.0-windows10.0.17763.0` です。
- **1 型に集約する理由**: 実装を UI ごとに分けると保存結果が食い違いうるため、`IImageWriter` の実装は 1 型（`EsBitmapImageWriter`）が担い、保存はコアへ委譲する。

## 8. `Models.FileNameTemplate`（静的クラス）

| メソッド | 説明 |
| --- | --- |
| `Generate(string template, DateTime? now = null)` | テンプレートから実際のファイル名を生成する（`{ }` 内の日時トークンを置換する。 `now` を省略すると現在日時を使う） |
| `IncrementRightmostNumber(string text)` | 右端の数値連続を +1 する（桁数を維持。 `decimal` で扱えない桁数は `BigInteger`） |
| `BuildHelpText(DateTime? now = null)` | ツールチップへ出す説明文（プレースホルダ・オートインクリメントの規則・例）を生成する（4 UI 版で共通の文言） |
| `IsValidTemplate(string template, out string? errorMessage)` | ファイル名として使用可能かを検証する（使用不可文字を検出） |

日時を引数（`now`）で受け取るのは、呼び出し側が時刻を固定して結果を再現できるようにするためです（本番の呼び出しは現在日時を使います）。

### 8.1 テンプレートの書式

| 記法 | 意味 |
| --- | --- |
| `{date}` / `{time}` | `yyyyMMdd` / `HHmmss` の省略形 |
| `{yyyy}` `{MM}` `{dd}` `{HH}` `{mm}` `{ss}` | 個別の日時トークン |
| `{{` / `}}` | リテラルの `{` / `}` |

## 9. `Models.UndoHistory`（クラス）

| メンバー | 説明 |
| --- | --- |
| `MaxCount` | Undo の最大保存段数（5） |
| `Count` / `RedoCount` | 現在の Undo / Redo スタック深度 |
| `IsRestoring` | Undo 復元中かどうか（復元中の `Push` を無視するために使用） |
| `GetUndoHistory()` / `GetRedoHistory()` | スタック内の画像を古い順に取得する（読み取り専用。 変更・破棄してはならない） |
| `Push(EsReadOnlyBitmap? currentImage)` | 現在の画像を Undo スタックへプッシュする（**複製**（`Copy`）して保持。 Redo 履歴はクリア） |
| `Undo(EsReadOnlyBitmap? currentImage)` | 現在の画像を Redo スタックへ退避し、Undo スタックの最新画像を返す（所有権は呼び出し側） |
| `Redo()` | Redo スタックから最新の画像を返す（所有権は呼び出し側） |
| `Clear()` | 全画像を破棄して両スタックを空にする |

- スレッドセーフではありません（UI スレッドからのみ操作します）。

## 10. ホットキー文字列の解釈（EsUtil.Platform.Core へ移設）

"Ctrl + Shift + Q" 形式の解釈は **`EsUtil.Platform.Core.Input.HotKeyParser` が単一所有**します（2026-10-23 に本プロジェクトから移設。 4 つの UI 版の設定画面が共有する）。

- 形式・修飾キーの名前・失敗条件（修飾キー 1 つ以上）は移設先の仕様が単一所有します。
- **数値文字列を受理しない**（`Enum.TryParse` は `"999"` を通すため、列挙に無い値を弾く判断は移設先の `EnumCanonical` が持つ）。

## 11. `Models.ThumbnailScheduler`（内部・クラス）

背景の処理（サムネイルの生成）を、ページの表示状態に応じた負荷で実行するスケジューラ。 UI フレームワークに依存しません。

| メンバー | 説明 |
| --- | --- |
| `ThumbnailScheduler(Action<Exception> onError, int maxParallelism = 0, TimeSpan? idleInterval = null)` | 生成する。 `maxParallelism` が 0 以下なら `Environment.ProcessorCount`、`idleInterval` を省略すると 100 ms |
| `IsActive` | 表示中かどうか。 true = 同時実行の上限まで並列、false = 1 件ずつ + 待機（`idleInterval` 分を分割して待つ） |
| `PendingCount` | 引き受け済みでまだ実行を開始していない要求の数（実行中は数えない） |
| `Enqueue(Func<CancellationToken, ValueTask> work)` | 要求を追加する（見えていない項目として積む。 結果の反映（UI スレッドへの転送）は呼び出し側が行う） |
| `Enqueue(ThumbnailPriority priority, Func<CancellationToken, ValueTask> work)` | 優先度を指定して要求を追加する |
| `Reprioritize(ThumbnailRequest request, ThumbnailPriority priority)` | 未実行の要求の優先度を変える（実行が始まった要求・同じ優先度の場合は何もしない） |
| `Clear()` | 未実行の要求を捨て、実行中の要求へ中断を伝える（世代番号を進める）。 古い世代の要求は実行しない |
| `Dispose()` | 要求の受付を終了し、待機中のループを止める（冪等） |

- **優先度の小さい順に実行します**（見えている項目が先、その中では上方の項目が先。 `ThumbnailPriority`）。
- **非表示では 1 件ずつ、表示中は並列**に実行します。 非表示の待機は 100 ms を 10 ms ずつに分けて待つため、表示へ切り替わると待機の残りを待たずに次の要求を開始します。
- **表示中は同時実行の空きを先に確保してから取り出します**（取り出してから空きを待つと、待っている間の要求は実行前にもかかわらず `Reprioritize` を受け付けない）。
- **起動時は仕事をしません**: 生成は要求（`Enqueue`）が積まれて初めて動きます。 生成ループは要求が無い間は信号待ちであり、ページを表示するまで負荷をかけません（起動を遅くしない）。
- **失敗は `onError` へ渡して次の要求へ進みます**（1 件の失敗でループを止めません）。
- **`Clear()` は実行中の要求のトークンをキャンセルしますが、CTS を破棄しません**（実行側がトークンを参照しているため。 世代番号で古い結果を無効化する）。 `Dispose()` も同様です。
- 用途は保存フォルダ / 履歴のサムネイル生成（両 UI で共用）です。 表示中の全力生成と、**起動後の先読み**（ウィンドウを表示した後に低負荷で生成しておき、ページの切り替えを待たせない）の両方に使います。 `Enqueue` が返す `ThumbnailRequest`（入れ子型）は `Reprioritize` の識別子として呼び出し側が保持します。

## 12. `Models.ThumbnailPriority`（内部・構造体）

サムネイル生成の優先度（値が小さいほど先に実行する）。

| メンバー | 説明 |
| --- | --- |
| `VisibleBand` / `BackgroundBand` | 見えている項目の帯（0）/ 見えていない項目の帯（1） |
| `Visible(int index)` / `Background(int index)` | 優先度を生成する（`index` は一覧内の位置。 0 が最上部） |
| `FromRange(itemTop, itemBottom, viewportTop, viewportBottom, index)` | 項目の表示範囲と可視領域から優先度を求める（一部でも重なれば見えている扱い） |
| `Compare(left, right)` | 2 つの優先度を比べる（`PriorityQueue` へ渡す） |

- **2 つの帯で並べます**: 見えている項目を先に、見えていない項目を後に実行し、**同じ帯では位置の小さい順（上方優先）**です。
- **可視判定は純粋関数**（表示範囲の重なりだけ）のため、画面なしで境界まで検証できます。 端が一致するだけの場合は重なりとみなしません。
- `IComparable<T>` は実装しません（比較演算子の実装を避け、`Compare` へ一本化する）。

## 13. `ViewModels.ViewModeDisplay`（内部・静的クラス）

| メンバー | 説明 |
| --- | --- |
| `Count` | 表示モードの数（有効なインデックスは `0` 〜 `Count - 1`） |
| `GetText(int index)` | 表示モード（特大 / 大 / 中）の表示文字列を返す |
| `ClampIndex(int index)` | 表示モードのインデックスを有効範囲へクランプする |
| `GetItemCountText(int count)` | 件数の表示文字列を返す |

## 14. `ViewModels.FolderViewViewModel`（クラス）

保存フォルダの表示モード・ソート順の状態を保持し、変更を通知します（`ObservableObject`）。

| メンバー | 説明 |
| --- | --- |
| `ItemCount` / `ItemCountText` | 項目数と表示文字列 |
| `SelectedViewModeIndex` / `ViewModeText` | 表示モードのインデックスと表示文字列 |
| `IsSortAscending` / `SortStatusText` | ソート順（昇順 / 降順）と表示文字列 |
| `FolderPathText` | フォルダパスの表示文字列 |

## 15. `ViewModels.UndoViewModel`（クラス）

履歴の表示モード状態を保持し、変更を通知します（`ObservableObject`）。

| メンバー | 説明 |
| --- | --- |
| `ItemCount` / `ItemCountText` | 項目数と表示文字列 |
| `SelectedViewModeIndex` / `ViewModeText` | 表示モードのインデックスと表示文字列 |

## 16. `ViewModels.MainViewModel`（クラス）

メイン画面の状態を保持し、コマンドと変更通知を提供します（`ObservableObject` + `[RelayCommand]` / `[ObservableProperty]`）。

### 16.1 コンストラクター

```csharp
public MainViewModel(ISettingsService settingsService, IImageWriter imageWriter)
```

`IImageWriter` には本番の実装（本プロジェクトの `EsBitmapImageWriter`）を注入します（Avalonia 版は `Program.cs` の DI で登録、MewUI 版は `Program.cs` で直接生成）。 **保存形式の判別とエンコードはコアの `EsReadOnlyBitmap.Save` が単一所有します**（本プロジェクトの実装は委譲するだけの薄い適合で、保存形式は両 UI で同じ ）。

### 16.2 主なプロパティ

| メンバー | 型 | 説明 |
| --- | --- | --- |
| `PreviewImage` | `EsReadOnlyBitmap?` | プレビュー画像（所有権は本 ViewModel。 差し替え時に旧画像を破棄。 表示・保存・切り出し・検出は**読むだけ**であり、編集は新しい画像を作るため読み取り専用の型で保持する） |
| `Settings` | `Settings` | 設定オブジェクト（`ISettingsService.Current`） |
| `HasPreviewImage` / `CanCopy` / `CanSave` / `CanPaste` | `bool` | 各操作の可否（コマンドの `CanExecute`） |
| `HoveredRect` | `EsRectInt?` | ホバー中の矩形（面積最小） |
| `StatusMessage` / `ZoomDisplayText` / `PointerDisplayText` | `string` | 画面表示用テキスト |
| `IsSaved` / `SavedFileName` | `bool` / `string` | 保存済み状態と保存したファイル名（保存状態の専用ラベルは持たない。 保存のたびに通知する） |
| `HasPendingAnnotationSave` | `bool` | 保存していない注釈の変更があるか（true の間は保存済みでも `CanSave` が true。 注釈を持つ UI が更新する） |
| `IsStartupImage` | `bool` | 起動直後の初期画像（プレースホルダ）を表示しているか（true の間は保存できない） |
| `HasTemplateChangedSinceSave` | `bool` | 保存後にファイル名テンプレートが変わったか（保存時の自動インクリメントで +1 されただけの状態は「変わっていない」とみなす。 `CanSave` の判定に使う） |
| `AutoSave` | `bool` | 自動保存（`Settings.AutoSave` を読み書きし、設定へ保存する） |
| `HideTaskbarOnCapture` | `bool` | キャプチャ時にタスク バーを隠す（`Settings.HideTaskbarOnCapture` を読み書きし、設定へ保存する。 キャプチャ ページのツールバーと設定ページが共有する） |
| `FileNameTemplateText` | `string` | ファイル名テンプレート（変更時に検証と保存） |
| `SaveFolderPath` / `SaveFolderPathResolved` / `HasInvalidSaveFolder` | `string` / `bool` | 保存先フォルダ（`SaveFolderPathResolved` は別名を展開した実パス。 §42） |
| `ValidationMessage` / `HasValidTemplate` / `HasInvalidTemplate` | `string?` / `bool` | テンプレート検証結果 |
| `CenterAlign` | `bool` | Fit 時の画像配置（設定へ委譲） |
| `NavPanelWidth` / `IsNavigationExpanded` | `double` / `bool` | ナビパネル（幅の根拠は `NavPanelMetrics`（App.Core）が単一所有。 展開 136 / 収納 40 DIP） |
| `ThemeModes` | `IReadOnlyList<ThemeMode>` | テーマモードの選択肢 |
| `ColorTextFormats` | `IReadOnlyList<ColorTextFormat>` | 色の表記の選択肢（表示名は `Services.ColorTextFormatDisplay` が単一所有する） |

### 16.3 主な操作

| メンバー | 説明 |
| --- | --- |
| `SetPreviewImage(EsReadOnlyBitmap)` / `SetPreviewImage(EsBitmap)` | プレビュー画像を設定する（所有権が本 ViewModel へ移る）。 書き換え可能な画像を渡す版は、渡した実体を**凍結**して 0 コピーで共有する |
| `SetStartupPreviewImage(EsBitmap)` | 起動直後の初期画像を設定する（`IsStartupImage` を立て、**保存できない**状態にする） |
| `CopyResultToClipboardAsync()` | 撮影・切り出しの直後に呼ぶ。 現在の画像をクリップボードへコピーする（設定に依らず常にコピーする。 撮影の完了通知は変えない） |
| `SaveImageAsync()` | プレビュー画像を保存する（テンプレートからファイル名を生成。 同名時は `ConfirmOverwriteAsync`）。 失敗時は `StatusMessage` と `SaveFailed` へ通知する。 **画像が保存済みで注釈だけが変わった場合は、画像を書き直さず付随ファイルだけを書く** |
| `CropPreviewCommand` | 矩形で切り出す（画像座標 `EsRectInt`）。 成功時に `切り出しました（W x H）` を通知する |
| `CopyToClipboardAsync` / `PasteFromClipboardAsync` | クリップボード操作（実体はコールバックへ委譲）。 貼り付けの成否は `PasteFromClipboardAsync` が通知する |
| `ResolveSaveFolderPath(string, IEnumerable<FolderAlias>?)`（静的） | 保存先フォルダの別名（`{名前}`）を展開する（規則は `Services.FolderAliasResolver` が単一所有する） |
| `RefreshSaveFolderResolution()` | 別名の一覧が変わったときに解決結果を作り直して通知する（別名の一覧の変更は本 ViewModel が購読するため、UI 版が呼ぶ必要はない） |

### 16.4 UI 依存の注入点

| メンバー | 型 | 既定 |
| --- | --- | --- |
| `CopyToClipboardAsync` | `Func<EsReadOnlyBitmap, Task<bool>>?` | null（未設定時は何もしない） |
| `PasteFromClipboardAsync` | `Func<Task<EsBitmap?>>?` | null（貼り付けは画像を**作る**操作であるため、書き換え可能な型を返すコールバックを受ける） |
| `ConfirmOverwriteAsync` | `Func<string, Task<bool>>?` | null（未設定時は上書きしない） |
| `BeforeEditAction` | `Action?` | null |
| `SaveCompanionFilesAsync` | `Func<string, Task>?` | null（注釈の付随ファイル（`*.annotations.json` / `*.annotated.*`）を保存するコールバック。 引数は保存した画像のパス。 未設定時は付随ファイルを書かない） |
| `StartSelectionMode` | `Action<CaptureType>?` | null |

## 17. `Services.StatusMessages`（静的クラス）

ステータスバーへ出す通知メッセージ（操作の結果）の文言を単一所有します。 UI 版ごとに文言・有無がずれないよう、**実際の設定もコア（`MainViewModel`）が行い**、UI 層は結果の表示だけを担います。

| メソッド | 通知する場面 | 文言（例） |
| --- | --- | --- |
| `CaptureCompleted(int width, int height)` | 撮影の確定（各 UI の撮影完了ハンドラーが使う） | `キャプチャしました（640 x 480）` |
| `CropCompleted(int width, int height)` | 切り出しの確定（手動・自動の両方） | `切り出しました（120 x 90）` |
| `PasteCompleted()` / `PasteUnavailable()` | クリップボードからの貼り付けの成否 | `クリップボードの画像を貼り付けました。` / `クリップボードに画像がありません。` |
| `SaveCompleted()` | 保存の成功（`MainViewModel` が撮影の通知を置き換える） | `保存しました` |
| `AutoSaveSkipped(string fileName)` | 自動保存の中止（同名のファイルがある。 確認せずに上書きしない） | `自動保存しませんでした（同名のファイルがあります: …）。` |
| `SaveFailed()` | 保存の失敗（例外） | `保存できませんでした（保存先フォルダを確認してください）。` |
| `SaveUnavailable(bool hasInvalidTemplate, string? validationMessage)` | 保存を実行できない状態（UI がボタンを無効にする代わりに出す） | `保存できる状態ではありません（…）` |

### 17.1 通知と画像の差し替えの順序

`MainViewModel` はプレビュー画像が変わると `StatusMessage` を空にします（古い通知を残さないため）。 したがって通知は**画像の差し替えより後**に設定します。

- `CropPreview` は `ApplyPixelEdit`（画像の差し替え）が成功した後に `CropCompleted` を設定する
- 撮影完了は UI 側のハンドラーが `SetPreviewImage` の後に `CaptureCompleted` を設定する
- `StatusMessages` のサイズ表記はカルチャに依存させない（桁区切り・全角数字を出さない）

## 18. `Services.AppPalette`（静的クラス）

4 つの UI 版で共通に使う配色を単一所有します（色は UI 非依存の `0xAARRGGBB` で保持し、各 UI 版が自分の色型へ変換する）。 **明色で指定された色を暗色でも使うと画面がまぶしく暗色テーマの意味が無くなる**ため、テーマ別に値を持ちます。

| 面 | 明色 | 暗色 | 取得 |
| --- | --- | --- | --- |
| 画像領域（プレビューの下地） | `#F7F7F7` | `#202020` | `ImageArea(bool isDark)` / `ImageAreaDrawingColor(bool isDark)` |
| ナビゲーション パネル | `#F0F0F0` | `#2B2B2B` | `NavPanel(bool isDark)` |
| ページ（ウィンドウ）の下地 | `#FFFFFF` | `#202020` | `Page(bool isDark)` |
| ナビゲーション項目の選択中の背景（薄いグレー） | `#DEDEDE` | `#373737` | `NavItemSelected(bool isDark)` |
| ナビゲーション項目の選択マーク（左端の青） | `#0067C0` | `#4CC2FF` | `NavItemSelectionAccent(bool isDark)` |
| 一覧（保存フォルダ / 履歴）の背景 | `#F2F2F2` | `#2B2B2B` | `ListBackground(bool isDark)` |
| リンク（青字 + 下線）の文字 | `#0067C0` | `#4CC2FF` | `Link(bool isDark)` |
| ボタンの面（通常時） | `#FFFFFF` | `#2D2D2D` | `ButtonFace(bool isDark)` |
| ボタンの枠線 | `#D6D6D6` | `#303030` | `ButtonBorder(bool isDark)` |
| 選択中のトグル ボタンの面 | `#0067C0` | `#4CC2FF` | `ButtonCheckedFace(bool isDark)` |
| 選択中のトグル ボタンの枠線 | `#003E73` | `#42A7DC` | `ButtonCheckedBorder(bool isDark)` |
| 選択中のトグル ボタンの文字 | `#FFFFFF` | `#000000` | `ButtonCheckedForeground(bool isDark)` |
| ボタンの面（ホバー） | `#E9E9E9` | `#3A3A3A` | `ToolbarButtonBackground(bool isDark, bool isPressed)` |
| ボタンの面（押下） | `#DBDBDB` | `#4E4E4E` | `ToolbarButtonBackground(bool isDark, bool isPressed)` |
| 通知（「保存しました」など）の文字 | `#007ACC` | `#007ACC` | `Announce(bool isDark)` |
| 無効な操作（保存できない間）のアイコン | `#A0A0A0` | `#6A6A6A` | `DisabledForeground(bool isDark)` |

`ToolbarButtonCornerRadius`（4 DIP）はボタンの角丸です。 ボタンは **WinUI 3 の既定のボタンと同じ外観**（面・1 DIP の枠線・選択中はアクセント色）にし、マウスを重ねると薄いグレー、押している間はさらに濃くします（暗色では「濃く」を「明るく」で表す）。 面・枠線・アクセント色は WinUI 3 の実測値です（半透明の面を下地と重ねた結果を opaque な値として保持する。 半透明のまま配ると下地が変わったときに UI 版でずれる）。

`ImageAreaDrawingColor` はプレビューの下地（`ZoomViewAppearance.BackgroundColor`、UI 非依存の `System.Drawing.Color`）向けです。 変換を各 UI 版へ書き分けないよう本クラスが担います。 選択中の 2 色は WinUI 3 の `NavigationViewItem` の実測値です（AvaloniaUI / MewUI が同じ表示にする）。

## 19. `Services.NavPanelMetrics`（静的クラス）

ナビゲーション パネルの幅と項目の寸法を単一所有します（UI 版ごとに幅・大きさがずれないようにするため）。

| 定数 | 値（DIP） | 意味 |
| --- | --- | --- |
| `ItemFontSize` | 14 | 項目の文字サイズ（AvaloniaUI 版の項目と同じ大きさ） |
| `ItemHorizontalPadding` | 12 | 項目の左右の余白 |
| `ItemHeight` | 40 | 項目の高さ（開閉・文字の有無で変わらない） |
| `ItemsMarginTop` | 8 | 項目の一覧の上下の余白 |
| `SelectionMarkWidth` / `SelectionMarkLeft` | 3 / 4 | 選択中のマークの幅と左端 |
| `IconSize` | 16 | 項目のアイコンの一辺（開閉ボタン・左上のアプリ アイコン・ツールバーも同じ値） |
| `IconSpacing` | 8 | アイコンと文字の間隔 |
| `LabelWidth` | 68 | 最も長い項目名（「保存フォルダ」）の実測幅 |
| `TrailingSlack` | 20 | UI ごとの内部余白の差を吸収する α |
| `CompactWidth` | 40 | 収納時の幅（左右の余白 + アイコン） |
| `ExpandedWidth` | 136 | 展開時の幅（左右の余白 + アイコン + 間隔 + 文字 + α） |

`Width(bool isExpanded)` が展開・収納を切り替えます。 `MainViewModel.NavPanelWidth` は本クラスへ委譲します。

項目の高さを `ItemHeight` に固定するのは、**文字の有無で高さが変わると開閉で項目の位置がずれる**ためです（AvaloniaUI 版の実測で 33.6 → 36.8 DIP と変わっていました）。

## 20. `Services.StartupPreviewImage`（静的クラス）

起動直後のキャプチャ ページに置くプレースホルダ画像（グラデーション）を生成します。 **4 つの UI 版が同じ画像を使います**（UI ごとに別の画像を作らない）。

| メンバー | 説明 |
| --- | --- |
| `Width` / `Height` | 画像の大きさ（640 × 400 ピクセル） |
| `CreateGradient()` | 左上（`#1E90FF`）から右下（`#FF8C00`）への線形グラデーションを生成する（画素は BGRA8888 を直接書くため Skia / GDI+ に依存しない） |
| `Apply(MainViewModel, StartupPreviewMode)` | 設定に従って画像を設定する（`Blank` の場合は何もしない）。 4 UI の起動時に 1 回だけ呼ぶ |

設定 `StartupPreview`（`Enums.StartupPreviewMode`）は「グラデーション画像」と「空白」の 2 択で、設定画面（初期画像設定）で選びます。 **切り替えは次回起動から反映**します（撮影中の画像を勝手に差し替えないため）。

## 21. `Services.EnumDisplayNames`（静的クラス）

列挙値の表示名（`DescriptionAttribute`）を取得します。 表示名は列挙の定義側が単一所有し、UI ごとに文言を書き分けません。

| メンバー | 説明 |
| --- | --- |
| `Get<T>(T value)` / `Get(Enum value)` | 表示名を返す（属性が無い場合は列挙の名前） |

## 22. `Services.ColorTextFormatDisplay`（静的クラス）

色選択コントロールの入力欄の表記（`EsUtil.Platform.Core.Palette.ColorTextFormat`）の**表示名と選択肢**を単一所有します。 `ColorTextFormat` は UI 非依存のライブラリ（EsUtil）の型で表示名を持たないため、アプリ側の文言はここへ集約します。

| メンバー | 説明 |
| --- | --- |
| `All` | 設定画面へ並べる表記（`NameWithAlpha` → `HexCode` の順） |
| `Get(ColorTextFormat)` | 表示名（`DarkGray（色名 + 不透明度）` / `#FFFFFFFF（カラーコード）`） |

設定画面（AvaloniaUI / MewUI / WinUI 3）は `Settings.ColorTextFormat` を ComboBox で選ばせ、色選択コントロールの `TextFormat` へ反映します（保存値は変わりません）。

## 23. `Services.StatusBarMetrics`（静的クラス）

ステータス バーの文字サイズと、固定幅の項目（マウスポインタ位置・画像サイズ）の幅の規則を単一所有します（UI 版ごとに文字の大きさ・列の位置がずれないようにするため）。

| 定数 | 値 | 意味 |
| --- | --- | --- |
| FontSize | 12 DIP | ステータス バーの文字サイズ（4 つの UI 版で共通） |
| NameMessageGapWidth | 12 DIP | 保存したファイル名と通知メッセージの間隔（全角 1 文字分。 全角スペースの送り幅 = 文字サイズ） |
| PositionWidthReferenceText | `pt: 8888, 8888` | マウスポインタ位置の幅の基準（最も長い値） |
| ImageSizeWidthReferenceText | `size: 8888 x 8888` | 画像サイズの幅の基準（最も長い値） |
| RightPaddingReferenceText | `W` | 固定幅の項目の右側に置く空きの基準（1 文字分） |

**`ResolveFieldWidths(measureAdvance)` の規則**: **幅 = 基準の文字列の送り幅 + 「W」の送り幅**。 文字は**左寄せ**で表示するため、基準と同じ長さの値なら右側の空きがちょうど「W」になります（基準より短い値では、その余りが右側に出ます）。 幅は基準の文字列で決まるため、値が変わっても右側の項目は動きません。

- **文字数で幅を決めません**。 文字はプロポーショナル フォントで描くため、`measureAdvance` で実際の文字列を測ります（測るのは UI の仕事。 送り幅はフォントと描画の実装で決まるため）。
- **内部余白は足しません**。 コントロールの測定値（内部余白込みの推奨幅）を使うと、余白の分だけ右の空きが「W」より広くなります（実測 2026-11-13: WinForms 版で 19 px = 「W」11 px + 内部余白 8 px。 WinForms 版は `TextRenderer` を `NoPadding` で測ります）。
- 使う側は、幅に `Position` / `ImageSize` を設定し、**余白（`Margin`・`Padding`）を 0** にします（足すと空きが「W」より広くなります）。

**文字サイズは 4 UI 版とも同じ値を使います**（テーマの既定は UI 版ごとに異なり、AvaloniaUI の既定は 14 DIP。 既定に任せると同じ行の文字の大きさが揃いません）。

**間隔を空白文字で表さない理由**: 空白文字を置くと、UI 版ごとの余白（ラベルの Margin・Spacing）が加わり、全角 1 文字より広くなります。 幅を明示した空き要素を置きます。

WinForms の Font はポイント単位のため、使う側で DIP × 72 ÷ 96 に換算します（`AppStyles.StatusBarFont` が換算済みのフォントを 1 つだけ生成して共用する）。

## 24. `Services.SettingsMetrics`（静的クラス）

設定ページの文字サイズと共通の文言を単一所有します（UI 版ごとに見た目がずれないようにするため）。 文字サイズは **AvaloniaUI 版（Fluent テーマの既定 14 DIP）を基準**にします。

| 定数 | 値 | 意味 |
| --- | --- | --- |
| FontSize | 14 DIP | 設定ページの文字サイズ（見出し・項目名・チェック ボックス・コンボ ボックス） |
| HintFontSize | 11 DIP | 補足（例・説明）の文字サイズ |
| SaveFolderHint | 文字列 | 保存先フォルダの入力欄の下へ出す補足（例: {MyPictures}\SaveEvidence（…）） |
| FolderAliasHint | 文字列 | フォルダの別名の表の下へ出す補足（{名前} / {別名} の書き方と展開先の指定方法） |
| LogFileHint | 文字列 | 「ログファイルを表示」ボタンの下へ出す補足（当日のログ ファイルを既定のアプリで開く。 無い場合はログ フォルダを開く） |

WinForms の Font はポイント単位のため、使う側で DIP × 72 ÷ 96 に換算します。

## 25. `Services.ThumbnailTileMetrics`（静的クラス）

一覧（保存フォルダ / 履歴）のサムネイル 1 件の見た目の寸法を単一所有します（UI 版ごとに影の濃さ・名前の位置がずれないようにするため）。 **画像の周りに枠線・下地は置きません**（影だけを付けます）。

| 定数 | 値 | 意味 |
| --- | --- | --- |
| `LabelFontSize` | 11 DIP | 名前の文字サイズ |
| `LabelHeight` | 30 DIP | 名前の行の高さ（2 行分を固定し、行内の名前の位置を揃える） |
| `LabelHorizontalPadding` | 1 DIP | 名前の左右の余白 |
| `ItemMargin` / `ItemPadding` | 2 / 12 DIP | 画像の外側の余白 / 一覧が確保する余白（AvaloniaUI 版の `ListBoxItem` と同じ） |
| `ItemGap` | 28 DIP | 隣り合う画像の間隔（`(ItemPadding + ItemMargin) × 2`） |
| `HoverBackground(bool isDark)` | `#DADADA` / `#303030` | マウスを重ねたときの帯の色（AvaloniaUI 版の一覧の項目と同じ） |

幅を固定したときの表示高さ（縦横比を保つ）は EsUtil の `ThumbnailLayout.ResolveImageHeight` が単一所有します。 一覧のアイテムはこの高さを持ち、行の高さは「その行の最大アイテム高さ」、アイテムは行内で下端揃えになります（AvaloniaUI 版の `BottomAlignWrapPanel` と同じ並べ方）。

**影は `Services.ShadowPlan` が単一所有します**（下記「`Services.ShadowPlan`」）。 履歴も同じ寸法を使い、現在表示中の画像は**枠を変えずに名前を太字にする**ため、影・ホバーが保存フォルダと一致します。

**`Services.ShadowPlan`（静的クラス）と影の計画**

画像の 4 辺と 4 隅へ落とす影の**唯一の定義**です（キャプチャページの画像・保存フォルダ・履歴のサムネイルが同じ影になる）。 値は AvaloniaUI 版の `BoxShadow`（ぼかし 10 DIP・黒 54%）を実測して写したものです。

| メンバー | 値 | 意味 |
| --- | --- | --- |
| `BlurRadius` | 10 DIP | 影の広がり（画像の端からこの距離まで落とす） |
| `ColorArgb` | `#8A000000` | 影の色（黒 54%） |
| `Insets` | 4 辺とも 10 DIP | 画像の外側へ確保する影の余白 |
| `Edges` / `Edge(ShadowSide)` | 4 辺 | 辺ごとの計画（幅・濃さの停止点・グラデーションの向き） |
| `CornerStops` | 11 件 | 隅の放射グラデーションの停止点（中心が最も濃い。 隅を 1 つの要素で塗る WinUI 3 の一覧だけが使う） |
| `AlphaAtDistance(double)` | 端 0.245 → 10 DIP で 0.005 | 画像の端から指定距離の不透明度（実測プロファイル） |
| `ColorAtDistance(double)` | 黒 + 上記の透過度 | 指定距離の色（`0xAARRGGBB`） |
| `BuildDeviceBands(x, y, w, h, scaling)` | 4 × 画素数 + 4 + 隅の行数 | 4 辺と 4 隅を**1 画素の帯**（`ShadowBand`）へ落とした計画。 各 UI 版は単色で塗るだけ（隅の濃さは画像の隅の頂点からの斜めの距離で決める） |

**型（1 型 1 ファイル）**: `ShadowSide`（辺）・`ShadowStop`（停止点 = 位置と色）・`ShadowInsets`（余白）・`ShadowEdgePlan`（辺の計画）・`ShadowBand`（1 画素の帯）・`ShadowPlan`（上表）。

**4 辺を同じ濃さにする理由**: 影を下方向へずらすと上辺だけが薄くなり、画像と影の間に白っぽい隙間が見えます。 4 辺とも画像の端で最も濃く、外側へ向けて同じ割合で薄くします。

**描き方**は 1 通りです。 `BuildDeviceBands` の帯（1 画素）を**単色で塗るだけ**です（4 辺も 4 隅も同じ帯。 隅の帯は行ごとに同じ濃さの画素をまとめて 1 本にしてあります）。 各 UI 版は自分の描画 API へ写します（AvaloniaUI は `DrawRectangle` と `BoxShadow`（一覧のサムネイル）、WinUI 3 は `Border` / Skia の `DrawRect` と `RadialGradientBrush`（一覧の隅だけ）、WinForms と MewUI は GDI+ / Skia の `FillRectangle`）。

**隅に放射グラデーションを使わない理由**: 放射グラデーションは描画 API ごとに半径・中心の解釈が揺れ、隅だけ濃い点や薄い筋として見えました（実測）。 隅の画素の濃さは**画像の隅の頂点からの距離**（斜めの距離 `√(dx²+dy²)`）で決めます。 辺と同じ濃さの変化が斜めにもそのまま続くため、四角い塊や濃い点になりません（辺の帯と隅の帯は重ねません。 重ねると隅だけ濃くなります）。

**重ねない**: 辺の帯どうし・辺と隅の帯・画像の端を覆う帯は重なりません（重なるとその画素だけ濃くなります。 実測: 隅の 1 画素が濃い点になった）。

**画像と影の間**には枠線・余白を置きません（辺と隅の矩形は画像の境界から外側へ連続します）。 画像の外側に影の余地が無い場合（画像が領域の端まで達している場合）は、その辺の影は見えません。

**画素の格子へ揃える**（キャプチャページの画像）: 画像は端数のある位置へ描かれるため、影の矩形を端数のまま描くと端の画素が半透明になり、画像との間に「白い線」または「黒い線」として見えます。 `BuildDeviceBands` が**物理ピクセルの整数矩形**を返すため、各 UI 版は丸めを持ちません（DIP へ戻すときだけ倍率で割ります）。 アンチエイリアスは切って画像の端と隙間なく接させます。 さらに**画像の端の画素（切り捨てた行・列）も帯で覆い**ます: 画像の描画側は端の画素を切り捨てたり切り上げたりするため、`floor` の行・列が画像でも影でも塗られず**背景（白）が残る**ことがあります（実測: 拡大率によって画像の上辺に 1 画素の白い線）。 覆った分は画像が塗る場合は画像に隠れます。

## 26. `Services.AppIdentity`（静的クラス）

アプリの**名前・タスク バーの識別子・アイコン・保存先**の唯一の定義です（4 つの UI 版が同じ値を使う）。 UI 版ごとに文字列を書くと、綴りの違いで設定・ログ・タスク バーのグループ分けがずれます。

| メンバー | 値 | 用途 |
| --- | --- | --- |
| `ProductName` | `SaveEvidence` | ウィンドウ タイトル・フォルダ名・ログ ファイル名 |
| `AppUserModelId` | `EsUtil.SaveEvidence` | タスク バーのグループ分け（逆ドメイン形式） |
| `IconFileName` | `ic_fluent_scan_table_24_regular.svg` | ウィンドウ（タスク バー）アイコン（4 UI 版が共有） |
| `LocalAppDataFolder` | `%LOCALAPPDATA%\SaveEvidence` | 設定・ログの置き場 |
| `LogsFolder` / `GetLogFilePath` | `…\logs` / `…\logs\<アセンブリ名>..log`（実際のファイル名は `<アセンブリ名>.<yyyyMMdd>.log`） | ログ出力（Serilog） |
| `GetDailyLogFilePath` | `…\logs\<アセンブリ名>.<yyyyMMdd>.log` | 当日のログ ファイルの解決（設定ページの「ログファイルを表示」） |
| `SettingsFilePath` | `…\settings.json` | 設定ファイル |
| `TempFolder` | `%TEMP%\SaveEvidence` | 実行時に組み立てるファイル（ICO 等） |

`TaskbarIdentity.Apply()` は **`SetCurrentProcessExplicitAppUserModelID`** でプロセスの AUMID を設定します（4 UI 版が同じ値を使うため、タスク バーでは 1 つのアプリにまとまります）。 **ウィンドウを作る前**に各 UI 版のエントリ ポイントが 1 回呼びます。 失敗（API 不在等）しても例外にせず、起動を妨げません（タスク バーのグループ分けが既定のままになるだけです）。

## 27. `Services.WindowMetrics` / `Services.WindowLayout`（静的クラス）

メイン ウィンドウの寸法と配置の**唯一の定義**です（4 つの UI 版で同じ値を使う）。

| メンバー | 値 | 意味 |
| --- | --- | --- |
| `WindowMetrics.MinimumWidth` / `MinimumHeight` | 640 / 400 DIP | ウィンドウ枠を含む外寸の最小サイズ（WinUI 3 / WinForms は物理ピクセルへ換算し、Avalonia / MewUI は枠を差し引いたクライアント領域の最小サイズを指定する） |
| `WindowMetrics.DefaultWidth` / `DefaultHeight` | 1200 / 800 DIP | 復元する配置が無いときの既定外寸 |
| `WindowLayout.ToolbarRowTop` / `ToolbarButtonHeight` | 6 / 32 DIP | ページのツールバーの行の上端とボタンの高さ（アプリ アイコンの縦位置の基準） |
| `WindowLayout.AppIconRowHeight` | 44 DIP | 左上のアプリ アイコンを置く行の高さ（中心がツールバーのアイコンと一致する 6 + 32 + 6） |
| `WindowLayout.AppIconSize` | 16 DIP | 左上のアプリ アイコン（タスク バーと同じアイコン）の一辺。 **ナビゲーションのアイコンと同じ大きさ** |
| `WindowLayout.AppIconColumnWidth` | 40 DIP | 左上のアプリ アイコンの列の幅（開閉アイコンと同じ列に置く） |
| `WindowLayout.NavToggleHeight` / `NavToggleWidth` | 40 / 40 DIP | ナビ領域の一番上に置く開閉ボタンの大きさ（**Windows Forms 版だけが使う**。 他の 3 つの UI 版は左上のアプリ アイコンのクリックで開閉する） |
| `WindowLayout.TitleBarHeight` | 32 DIP | 上端のドラッグ領域の高さ（タイトル バーの帯は作りません） |

**ナビゲーション パネルの配置**: 展開しても**ページ領域は動きません**（収納時の幅の位置に留まります）。 展開したパネルはページ領域の上へ重なり、上端はページ領域の先頭、下端はステータス バーに被ります。 パネルの一番上にアプリ アイコン、その下に開閉ボタン（アイコンのみ）を置き、**展開時は開閉ボタンの右にアプリ名を表示**します。 アプリ アイコンは**ナビゲーションのアイコンと同じ大きさ**にし、**縦位置をツールバーのアイコンと揃え**（`AppIconRowHeight` の中で中央）、**横位置を開閉アイコンと同じ列**（`AppIconColumnWidth` の中で中央）に置きます。 展開中にナビ領域の外を操作すると収納へ戻ります。

## 28. `Services.WindowMenu`

ウィンドウ左上のアイコンの押下で出す標準メニューの**項目・並び・有効/無効**の唯一の定義です（4 つの UI 版で同じメニューになる）。

| メンバー | 内容 |
| --- | --- |
| `Items(bool isMaximized, ...)` | 元のサイズに戻す / 移動 / サイズ変更 / 最小化 / 最大化 / 閉じる（閉じるの前だけ区切り線） |
| `WindowMenuAction` | 実行する操作（`Restore` / `Move` / `Size` / `Minimize` / `Maximize` / `Close`） |
| `WindowMenuEntry` | 1 項目（操作・表示名・有効かどうか・区切りの有無） |

**移動とサイズ変更**は `EsUtil.Platform.Core` の `SystemWindowCommands` が OS のモード（`WM_SYSCOMMAND`）へ入ります（アプリ側で追従を実装しない）。

## 29. `Icons.AppIcons`（内部・静的クラス）

アイコンの SVG の**読み込み元**の唯一の定義です（4 つの UI 版が同じファイルを使います）。

| メンバー | 内容 |
| --- | --- |
| `Source` | `SvgIconSource`（`EsUtil.Platform.Core.Svg`）。 埋め込みリソースを読み、解析結果を共有する |

**アイコンのファイルは `src/App.Core/src/Icons/` に置きます**（埋め込みリソース。 論理名は `EsUtil.SaveEvidence.App.Core.Icons.<ファイル名>`）。 **SVG の解析は行いません**: コアの `SvgIconSource` が `XDocument` で読み、`SvgPathParser` がパス データを解釈します。 各 UI 版はパス データを自分の描画 API へ変換して描くだけです（UI 版ごとに SVG を複製すると、片方だけ直したときに見た目がずれます）。

アイコンの SVG の**読み込みと解析**の唯一の定義です（4 つの UI 版が同じファイルを使う）。

| メンバー | 内容 |
| --- | --- |
| `Load(string fileName)` | `SvgIcon`（viewBox・パス データ・塗りの色）を返す。 見つからない場合は空のアイコン |
| `Enumerate()` | 埋め込みリソースのファイル名の一覧 |
| `SvgIcon` | viewBox の大きさ・パス データ（`d` 属性）・塗りの色（`0xAARRGGBB`） |

**アイコンのファイルは `src/App.Core/src/Icons/` に置きます**（埋め込みリソース。 論理名は `EsUtil.SaveEvidence.App.Core.Icons.<ファイル名>`）。 各 UI 版はパス データを自分の描画 API へ変換して描くだけです（UI 版ごとに SVG を複製すると、片方だけ直したときに見た目がずれます）。

## 30. `Services.ZoomMenuLevels`（静的クラス）

ステータス バーの**拡大率の押下で出す選択肢**（%）の唯一の定義です（4 つの UI 版で同じ選択肢になる）。 メニューの先頭には「自動」（Fit 表示へ戻す）を別途置きます。

| メンバー | 内容 |
| --- | --- |
| `All` | 10 / 15 / 25 / 35 / 50 / 75 / 100 / 150 / 200 / 250 / 350 / 500（%・昇順） |

⊖⊕ ボタンの段階（`ZoomTransition.DefaultButtonZoomLevels`・23 段階）とは目的が異なるため別に持ちます。

## 31. 依存関係

| 依存 | 用途 |
| --- | --- |
| `EsUtil.Platform.Core`（`EsUtil.Platform.Core.*`） | コアの画像（保持・切出し）・`EsRectInt` / `EsPoint`（座標）・`HotKeySetting` / `HotKeyModifiers` / `EsKey`（ホットキー解析）・`EsWindowState`（設定モデル）・`CaptureType`（キャプチャ種別） |
| `CommunityToolkit.Mvvm` | `ObservableObject` / `[RelayCommand]` / `[ObservableProperty]` |

UI フレームワーク（Avalonia / MewUI）への依存はありません。

## 32. `Services.ToolbarMetrics`（静的クラス）

ツールバーの共通寸法・文字サイズを単一所有します（4 UI 版は同じサイズを使い、各フレームワークの標準スタイルで描画します）。

| 定数 | 値 | 意味 |
| --- | --- | --- |
| `ButtonHeight` | 32 DIP | ツールバー ボタンとテンプレート入力欄の高さ |
| `IconSize` | 16 DIP | ツールバー アイコンの一辺 |
| `PaddingX` / `PaddingY` | 8 / 4 DIP | 文字付きツールバー ボタンの内側余白 |
| `CornerRadius` | 4 DIP | アイコン ボタンの角丸（`AppPalette.ToolbarButtonCornerRadius` を参照） |
| `FontSize` | 12 DIP | ツールバーのボタンとファイル名テンプレート入力欄の文字サイズ |
| `AutoSaveHeight` | 22.4 DIP | 自動保存のトグルの高さ（4 UI 版で共通。 各 UI の既定の最小高は 16〜32 DIP とばらつくため明示する） |

MewUI の既定値 12 DIP に揃えます。 AvaloniaUI と WinUI 3 のテーマ既定は 14 DIP です。 WinForms の `Font` はポイント単位のため、使う側で DIP × 72 ÷ 96 に換算します。 アイコン単独のボタンは 32 × 32 DIP・16 DIP アイコン・内側余白 0 とし、文字付きボタンには表の余白を使います。

**`AutoSaveHeight` を明示する理由**: 自動保存のトグルの高さは、既定の最小高（MewUI の `ThemeMetrics.BaseControlHeight` = 28 DIP、AvaloniaUI・WinUI 3 = 32 DIP、WinForms = 指定なし）に左右され、UI 版ごとにばらつきました（実測 2026-11-12: MewUI 28 DIP / 他 16 DIP）。 4 UI 版とも同じ値を明示し、既定の最小高に負けないよう最小高も同じ値にします。 値は MewUI で表示されていた 28 DIP の 80% です。

## 33. ウィンドウ配置の復元規則（EsUtil.Platform.Core へ移設）

ウィンドウ配置の復元判定・可視領域への補正・外寸とクライアント寸法の換算は
**`EsUtil.Platform.Core.Window.EsWindowPlacementMath` が単一所有**します（2026-10-23 に本プロジェクトの `WindowPlacementRule` から移設）。

- 「画面外で復元しない」「最小化は通常表示にする」の判断も移設先が持つ（4 つの UI 版で同じ規則になる）。
- 仮想スクリーンの照会は `EsUtil.Platform.Core.Native.Win.WinVirtualScreen` が担う。

## 34. `Icons.CaptureIconFiles`（静的クラス）

キャプチャ ページのツールバーとメニューで共用するアイコン ファイル名です。 アイコン画像は `AppIcons` が扱う埋め込み SVG から各 UI 版が描画します。

| 定数 | 用途 |
| --- | --- |
| `Save` | 保存 |
| `ScreenSelect` | スクリーン選択キャプチャ |
| `WindowSelect` | ウィンドウ選択キャプチャ |
| `AreaSelect` | 領域選択キャプチャ |
| `Crop` | 切り出し |
| `Menu` | メニュー（三本線。 フォントのグリフではなくこの SVG を使う） |

## 35. `Services.LogLevelText`（内部・静的クラス）

ログのレベルを **3 文字の表記**（`TRC` / `DBG` / `INF` / `WRN` / `ERR` / `CRT`）へ写します。 表記の規則は [`../../../.github/ログ規約.md`](../../../.github/ログ規約.md) §4.1 が所有します。

| メンバー | 説明 |
| --- | --- |
| `PropertyName` | ログ イベントのプロパティ名（`LogLevelText`）。 各 UI 版の出力テンプレート `[{LogLevelText}]` が読む |
| `Abbreviate(string)` | レベル名を 3 文字へ写す（`Trace` / `Verbose` → `TRC`、`Critical` / `Fatal` → `CRT`） |

- **Serilog の `{Level:u3}` を使いません**（`Verbose` を `VRB` と表し、`TRC` にならないため）。
- **コアは Serilog に依存しません**（レベル名の文字列だけを受け取る）。 各 UI 版の `AppLog` が Serilog のレベル名を渡すエンリッチャーを持ちます。
- `Trace` / `Verbose` と `Critical` / `Fatal` の両方を受け付けるのは、`Microsoft.Extensions.Logging` と Serilog で名前が違うためです。
- 未知のレベル名は先頭 3 文字を大文字にします（空の場合は `???`）。

## 36. `Services.FileSystemActions`（静的クラス）

フォルダ ビューから行う OS の操作（エクスプローラーの起動・ごみ箱への移動）を単一所有します。 4 つの UI 版が同じ手順を使います（UI ごとに起動引数を書くと片方だけ設定がずれるため）。 **失敗は例外で表し、記録は呼び出し側（各 UI 版のロガー）が行います**（コアはロガーを持ちません）。

| メソッド | 説明 |
| --- | --- |
| `OpenInExplorer(string folderPath)` | フォルダをエクスプローラーで開く（`explorer.exe` を明示する。 パスは 1 つの引数として引用符で囲む） |
| `DeleteToRecycleBin(string filePath)` | ファイルをごみ箱へ移動する（**完全削除しない**。 確認は UI のダイアログが行う）。 移動できなかった場合は `IOException` |

- ごみ箱への移動は `SHFileOperationW`（`Native.WinRecycleBin`）が行います。 **シェル側の確認・進行・エラーのダイアログは出しません**（`FOF_NOCONFIRMATION` / `FOF_SILENT` / `FOF_NOERRORUI`。 確認はアプリのダイアログが担う）。
- エクスプローラーの起動は `InvalidOperationException`（プロセスを起動できなかった場合）を投げます。

## 37. `Services.ClipboardImage`（静的クラス）

クリップボードとの画像の受け渡しを単一所有します。 **画像クリップボードの API を持たない UI（MewUI 版）のために共通基盤が担います**（Windows の `CF_DIB` を使います）。 失敗は例外にせず戻り値で表します（他アプリがクリップボードを使用中の場合があるため）。 記録は呼び出し側（UI 版のロガー）が行います。

| メソッド | 説明 |
| --- | --- |
| `TryCopy(EsReadOnlyBitmap image, IntPtr ownerWindow)` | 画像をクリップボードへ書き込む（32bpp・**下から上**・圧縮なしの DIB。 書き込みは `WinClipboard.TryWriteDib`）。 `ownerWindow` はクリップボードの所有者にする自ウィンドウのハンドル（`0` の場合は所有者を指定しない） |
| `TryCopyFile(string filePath, IntPtr ownerWindow)` | 画像ファイルを**等倍**で読み込んでクリップボードへ書き込む（一覧から選んだ画像のコピー用。 復号できない場合は false） |
| `TryGet()` | クリップボードの画像を読み取る（書き換え可能な型で返す。 貼り付けでそのまま扱える）。 画像が無い・他アプリが使用中の場合は null |

- 実装は `Native.WinClipboardDib` が単一所有します（解析・DIB の組み立ての手順を UI 側へ漏らさない）。 クリップボードの開閉・移動可能メモリ・所有権の移動は `EsUtil.Platform.Core` の `WinClipboard`（`TryReadDib` / `TryWriteDib`）が担います。
- 読み取りの対象は 32 / 24 / 16 / 8 bpp（上下反転の有無を含む）です。 圧縮 DIB（JPEG / PNG）は対象外です。
- **書き込みは下から上（`biHeight` が正値）にします**。 上から下（負値）は規格上は正しいものの、受け取る側が対応していないことがあるためです（実測 2026-11-12: 上から下だと `System.Windows.Forms.Clipboard.GetImage` が null を返し、Avalonia の `TryGetBitmapAsync` も読めませんでした）。

## 38. `Services.StatusBarTexts`（静的クラス）

ステータス バーの「マウスポインタ位置」「画像サイズ」の文言を単一所有します（接頭辞を UI 版ごとに組み立てると、幅の基準（§23）と実際の表示がずれるため）。

| メンバー | 値・説明 |
| --- | --- |
| `PointerPrefix` | マウスポインタ位置の接頭辞（`pt:` + 半角スペース） |
| `ImageSizePrefix` | 画像サイズの接頭辞（`size:` + 半角スペース） |
| `NoValueText` | 値が無いときの表示（`-`） |
| `PointerReferenceValueText` | 幅の基準にする最も長い値（`8888, 8888`） |
| `ImageSizeReferenceValueText` | 幅の基準にする最も長い値（`8888 x 8888`） |
| `PointerUnavailableText` | 画像外のときの表示（`pt: -`） |
| `ImageSizeUnavailableText` | 画像が無いときの表示（空欄） |
| `FormatPointer(int x, int y)` | ポインタ位置の表示テキスト（例: `pt: 1920, 1080`） |
| `FormatImageSize(int width, int height)` | 画像サイズの表示テキスト（例: `size: 1920 x 1080`） |

- 数値は**現在のカルチャに依存させません**（桁区切りが入ると幅の基準を超えるため）。
- 幅の基準（§23 の `PositionWidthReferenceText` / `ImageSizeWidthReferenceText`）は、この接頭辞と最も長い値から組み立てます（接頭辞を変えたときに基準が追随します）。

## 39. `Services.LogFileActions`（静的クラス）

設定ページの「ログファイルを表示」「ログフォルダを表示」が行う手順（**当日のログ ファイルを既定のアプリで開く・無ければログ フォルダを開く・ログ フォルダをエクスプローラーで開く**）を単一所有します。 4 つの UI 版が同じ手順を使います（UI 版ごとに書くと、当日分が無いときに何を開くかが版ごとにずれるため）。 **失敗は例外で表し、記録は呼び出し側（各 UI 版のロガー）が行います**（コアはロガーを持ちません）。

| メソッド | 説明 |
| --- | --- |
| `ShowCurrentLogFile(string assemblyName)` | 当日のログ ファイル（`AppIdentity.GetDailyLogFilePath` が解決する `<アセンブリ名>.<yyyyMMdd>.log`）を既定の関連付けのアプリで開く。 **当日分が無いときはログ フォルダ**（`AppIdentity.LogsFolder`）をエクスプローラーで開く |
| `ShowLogFolder()` | ログ フォルダ（`AppIdentity.LogsFolder`）をエクスプローラーで開く |

- 表示は**既定の関連付けに任せます**（`.log` の関連付け（メモ帳等）が利用者の環境の見方に合う。 アプリ内に読み込み専用のビューアを持たない）。
- **当日分が無いときにフォルダを開く理由**: ボタンが無反応に見えるのを避けるためです（日次ローテーションの直後や、書き込みに失敗している環境でも置き場所へ辿れます）。
- 起動に失敗した場合は `InvalidOperationException`、ログ ファイルもログ フォルダも無い場合は `DirectoryNotFoundException` を投げます（`ShowLogFolder` はログ フォルダが無い場合に `DirectoryNotFoundException` を投げます）。

## 40. `Enums.LogOutputLevel`（列挙型）

ログの出力レベル（**このレベル以上の記録だけをファイルへ書く**）です。 値は重大度の順で、`Microsoft.Extensions.Logging.LogLevel` と同じ並びにします（Serilog の `LogEventLevel` へ 1 対 1 で写すため）。 表示名は `DescriptionAttribute` が単一所有します（設定ページの選択肢は `Services.EnumDisplayNames` で読みます）。

| 値 | 表示名 | 書き出される記録 |
| --- | --- | --- |
| `Trace`（0） | すべて（トレース） | すべて（`TRC` 以上） |
| `Debug`（1） | デバッグ | `DBG` 以上 |
| `Information`（2・既定） | 情報 | `INF` 以上 |
| `Warning`（3） | 警告 | `WRN` 以上 |
| `Error`（4） | エラー | `ERR` 以上 |
| `Critical`（5） | 重大 | `CRT` だけ |

- **切り替えは `Logging.AppLogging` が単一所有します**（Serilog の `LoggingLevelSwitch` を経由し、**ロガーを作り直さずに実行中でも反映**します）。 各 UI 版の合成ルートが起動時に `AppLogging.ApplySettings` を 1 回呼び、以後は `Settings.LogOutputLevel` の変更通知で追従します（設定ページは値を書き換えるだけです）。
- **Serilog のレベルへの写像は `AppLogging.ToLogEventLevel`** です（`Trace` → `Verbose` / `Critical` → `Fatal` の 2 つだけ名前が違う）。
- 設定ファイルへは**名前で保存**します（例: `"LogOutputLevel": "Warning"`。 数値で保存すると enum の並びを変えたときに別の重大度になるため）。
- 既定は `Information`（情報以上）であり、操作の記録は既定のまま残ります（`Debug` / `Trace` は設定ページで選んだときにだけ書かれます）。 絞り込みの規則は [`.github/ログ規約.md`](../../../.github/ログ規約.md) §2 が定めます。

## 41. `Models.FolderAlias` / `Models.FolderAliasCollection` / `Models.FolderAliasDefaults`（クラス）

**保存先フォルダのパスで `{名前}` として使う別名**を表します（例: `{MyPictures}\SaveEvidence`）。 名前と別名（併記できる表記）のどれも `{...}` で囲んで書け、**shell コマンド（`Target`）を優先し、無効・空のときだけ既定パスの目安（`Path`）**を使います。

| メンバー | 型 | 説明 |
| --- | --- | --- |
| `FolderAlias.Name` / `FolderAlias.Target` | `string` | 名前と shell コマンド（`shell:My Pictures` など。 §42） |
| `FolderAlias.Path` | `string?` | 既定パスの目安（shell コマンドが無効・空のときに展開へ使うパス）。 **shell コマンドが有効なときは `null`** で、設定ファイルへ記録しない（`WhenWritingNull`） |
| `FolderAlias.IsPathEditable` / `IsPathReadOnly` / `PathDisplayText` | `bool` / `bool` / `string` | 表の「既定パスの目安」の状態（shell コマンドが有効なときは入力不可・解決結果を環境変数表記で表示）。 JSON へは保存しない |
| `FolderAlias.Aliases` | `IList<string>` | 別名（`Name` 以外に `{...}` で使える表記）。 設定ファイルでは配列として保存する |
| `FolderAlias.AliasesText` | `string` | 別名を 1 行（カンマ区切り）で読み書きする表記（JSON へは保存しない） |
| `FolderAlias.NamesText` | `string` | 名前と別名を 1 行（カンマ区切り。 **先頭が名前**）で読み書きする表記（設定ページの表のセル用。 JSON へは保存しない） |
| `FolderAliasCollection.Changed` | `event` | 項目の追加・削除と**項目の内容の変更**を 1 つにまとめた通知（表のセルの書き換えは `ObservableCollection` の変更通知に出ないため） |
| `FolderAliasDefaults.Entries` | `IReadOnlyList<FolderAlias>` | 既定の 18 件（共有。 変更しないこと） |
| `FolderAliasDefaults.Create()` | `FolderAliasCollection` | 既定の 18 件を複製した新しい一覧（設定の初期値） |

既定の 18 件（設定ファイルにキーが無い場合に使う）:

| 名前（別名はカンマ区切り） | 展開先（`shell:`） | 既定パスの目安（環境変数表記） |
| --- | --- | --- |
| Desktop | `shell:Desktop` | `%USERPROFILE%\Desktop`（OneDrive へ移動していれば `%OneDrive%\Desktop`） |
| Documents, Personal | `shell:Personal` | `%USERPROFILE%\Documents` |
| Downloads | `shell:Downloads` | `%USERPROFILE%\Downloads` |
| Pictures, My Pictures, MyPictures | `shell:My Pictures` | `%USERPROFILE%\Pictures` |
| Screenshots | `shell:My Pictures\Screenshots` | `%USERPROFILE%\Pictures\Screenshots` |
| Camera Roll | `shell:My Pictures\Camera Roll` | `%USERPROFILE%\Pictures\Camera Roll` |
| SavedPictures, Saved Pictures | `shell:My Pictures\Saved Pictures` | `%USERPROFILE%\Pictures\Saved Pictures` |
| Music, My Music, MyMusic | `shell:My Music` | `%USERPROFILE%\Music` |
| Video, My Video, MyVideo | `shell:My Video` | `%USERPROFILE%\Videos` |
| Captures | `shell:My Video\Captures` | `%USERPROFILE%\Videos\Captures` |
| OneDrive | `shell:OneDrive` | `%OneDrive%` |
| Public | `shell:Public` | `%PUBLIC%` |
| PublicDesktop, Public Desktop, Common Desktop, CommonDesktop | `shell:Common Desktop` | `%PUBLIC%\Desktop` |
| PublicDocuments, Public Documents, Common Documents, CommonDocuments | `shell:Common Documents` | `%PUBLIC%\Documents` |
| PublicDownloads, Public Downloads, Common Downloads, CommonDownloads | `shell:Public\Downloads` | `%PUBLIC%\Downloads` |
| PublicPictures, Public Pictures, Common Pictures, CommonPictures | `shell:CommonPictures` | `%PUBLIC%\Pictures` |
| PublicMusic, Public Music, Common Music, CommonMusic | `shell:CommonMusic` | `%PUBLIC%\Music` |
| PublicVideos, Public Videos, Common Video, CommonVideo | `shell:CommonVideo` | `%PUBLIC%\Videos` |

- **shell コマンドを優先します**（`shell:My Pictures` など）。 プロファイル直下のフォルダは OneDrive などへ移動できるため、`%USERPROFILE%\Pictures` のようなパスの組み立てでは実際の場所にならない（存在しないキーになる）。 シェル フォルダの名前は移動を吸収し、**エクスプローラーのアドレス欄へそのまま書いても同じ場所が開きます**。
- **設定ページは 3 列**（名前 / shell コマンド / 既定パスの目安）。 **shell コマンドが有効なとき**、既定パスの目安は入力できず（解決結果を環境変数表記へ短くして表示）、設定ファイルにも記録しません。 **無効・空のとき**だけ入力でき、その値を `{...}` の展開に使います。 短縮は `FolderAliasResolver.ShortenPath` が単一所有します。
- **旧表記の読み替え**: 名前だけの表記（`MyPictures` など）と `%USERPROFILE%\…` のパスは、読み込み時に `shell:` 表記へ読み替えます（`FolderAliasDefaults.TryUpgradeOldTarget`。 解決結果は変わりません）。 **shell コマンドでない指定**（利用者が入れた独自のパス）は既定パスの目安へ移します。
- **一覧は設定ファイル（`Settings.FolderAliases`）と設定ページの表の両方で編集できます**（追加・編集・削除）。 空の一覧にすると、`{...}` はすべて展開されません（`{MyPictures}` もそのまま残ります）。
- **設定ファイルに別名を書く例**:

```json
"FolderAliases": [
  { "Name": "Pictures", "Target": "shell:My Pictures", "Aliases": ["My Pictures", "MyPictures"] },
  { "Name": "Works", "Target": "shell:No Such Folder", "Path": "D:\\Work\\Images", "Aliases": ["WorkImages"] }
]
```

## 42. `Services.FolderAliasResolver`（静的クラス）

保存先フォルダのパスに含まれる別名（`{名前}`）を実際のパスへ展開します。 **展開の規則は本クラスだけが所有します**（各 UI 版に書き分けない）。

| メンバー | 説明 |
| --- | --- |
| `Resolve(string path, IEnumerable<FolderAlias>? aliases)` | パス中の `{名前}` / `{別名}` を展開先へ置き換える（大文字小文字は区別しない。 知らない名前はそのまま残す） |
| `ResolveAlias(FolderAlias alias)` | 別名の展開先を解決する（shell コマンドを優先し、無効・空なら既定パスの目安） |
| `IsValidShellCommand(string? command)` | shell コマンドが有効かどうか（名前が分かり、実在のフォルダへ解決できる） |
| `ResolveShell(string? command)` | shell コマンド（`shell:My Pictures` など）をパスへ解決する（無効なら空） |
| `ResolveTarget(string? target)` | パスの指定（環境変数入り・`SpecialFolder` 名・`shell:`）をパスへ解決する（末尾の区切りは除く） |
| `ShortenPath(string path)` | パスを環境変数表記へ短くする（画面に出す目安用。 解決には使わない） |

- **別名の解決**: shell コマンド（`shell:My Pictures` など）が有効ならその結果、無効・空なら**既定パスの目安**（`%USERPROFILE%\Downloads` など）を使います。 どちらも解決できなければ `{名前}` は展開されません。
- **パスの解決の順序**: 環境変数の展開 → 既知フォルダ名（`Downloads` / `OneDrive`）→ `Environment.SpecialFolder` の名前（`MyPictures` など）→ プロファイル直下の名前を実際の場所へ寄せる。 いずれも名前の後ろへサブフォルダを続けられる。
- **`shell:` を使う理由**: プロファイル直下のフォルダは OneDrive などへ移動でき、`%USERPROFILE%\Pictures` の組み立てでは実際の場所にならない。 シェル フォルダの名前（Windows のシェル フォルダ名に一致。 `shell:Common Desktop` など）は移動を吸収し、エクスプローラーのアドレス欄でも同じ場所を開ける。
- **プロファイル直下の名前を寄せる理由**: `%USERPROFILE%\Pictures` は OneDrive などへ移動すると実在しない（実際のピクチャは `%USERPROFILE%\OneDrive\Pictures` にある）。 名前（Desktop / Documents / Pictures / Music / Videos）を見て `Environment.GetFolderPath` から実際の場所を引き直す。
- **既知フォルダを使う理由**: ダウンロードと OneDrive は**別のドライブへ移動できます**（`%USERPROFILE%\Downloads` の組み立てでは誤ったパスになる）。 パスは `Native.WinKnownFolder`（`SHGetKnownFolderPath`）が取得します。
- **未定義の環境変数**: 展開できない変数が残る場合は未解決（空）にします（`%OneDrive%` が無い環境など）。 別名は展開されず、存在しない保存先として設定ページの枠が赤くなります。
- **知らない名前・解決できない展開先**: 展開先が空の項目は飛ばし、知らない名前は `{名前}` のまま残します（誤りに気付ける）。
- **設定に `/` を書いた場合**: 区切りは `\` へ揃えます（解決結果の表記を 1 つにする）。

## 43. `Services.ColorSelectorTabSettingsGroup`（静的クラス）

SaveEvidence の色選択（`ColorSelector`）がタブ設定を共有するための `TabSettingsGroup` の値を保持します。 設定ページの色選択とキャプチャ ページの注釈の色選択（右クリックの外観と書式バー）はすべてこの値を `TabSettingsGroup` に設定し、**どの色選択から変更しても同じタブ設定を使います**。 共有の仕組みは EsUtil の `ColorSelectorTabSettingsStore` が単一所有します（プロセス内で共有し、永続化しない）。

| メンバー | 値・説明 |
| --- | --- |
| `Value` | `SaveEvidenceCommon`（タブ設定を共有するための `TabSettingsGroup` の値） |

## 44. `Services.TextRecognitionSelectionModeDisplay`（静的クラス）

文字認識の結果を選択する方式の表示名と、設定ページ・右クリック メニューの文言を単一所有します（4 つの UI 版で共通）。 選択方式は EsUtil（UI 非依存のライブラリ）の列挙型であり表示名を持たないため、アプリ側の文言を本クラスが持ちます。

| メンバー | 値・説明 |
| --- | --- |
| `LineName` / `RectangleName` | 選択方式の表示名（`行選択方式` / `矩形選択方式`） |
| `LineMenuText` / `RectangleMenuText` | 認識結果の文字の上の右クリック メニューの項目（`行選択方式で選択` / `矩形選択方式で選択`） |
| `Hint` | 設定ページの「選択方式」に添える説明 |
| `Options` | 選択肢（`Line` / `Rectangle` の順。 先頭が既定） |
| `Get(mode)` | 選択方式の表示名を取得する |
