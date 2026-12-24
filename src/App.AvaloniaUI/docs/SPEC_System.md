# App.AvaloniaUI システム仕様書

## 目次 <!-- omit from toc -->

- [1. システム概要](#1-システム概要)
- [2. 技術スタック](#2-技術スタック)
- [3. アーキテクチャ](#3-アーキテクチャ)
  - [3.1 レイヤー構造](#31-レイヤー構造)
  - [3.2 依存方向](#32-依存方向)
- [4. 例外処理ポリシー](#4-例外処理ポリシー)
  - [4.1 基本方針](#41-基本方針)
  - [4.2 本プロジェクト固有の例外処理](#42-本プロジェクト固有の例外処理)
- [5. コンポーネント図](#5-コンポーネント図)
- [6. コンポーネント一覧](#6-コンポーネント一覧)
  - [6.1 MainWindow](#61-mainwindow)
  - [6.2 CapturePage](#62-capturepage)
  - [6.3 FolderViewPage](#63-folderviewpage)
  - [6.4 UndoPage](#64-undopage)
  - [6.5 SettingsPage](#65-settingspage)
  - [6.6 CaptureSelectorControl（ズーム・パン表示と領域選択）](#66-captureselectorcontrolズームパン表示と領域選択)
  - [6.7 ViewModel 群](#67-viewmodel-群)
  - [6.8 SettingsService](#68-settingsservice)
  - [6.9 その他のコントロール](#69-その他のコントロール)
  - [6.10 App（テーマ適用）](#610-appテーマ適用)
- [7. 依存ルール](#7-依存ルール)
- [8. ログ](#8-ログ)
- [9. ライフサイクル](#9-ライフサイクル)

---

## 1. システム概要

SaveEvidence は、Windows デスクトップ上の画面をキャプチャし、プレビュー・編集・保存するための Avalonia UI アプリケーションです（.NET 11.0 / C# 14 / MVVM）。

本プロジェクト（app）は、このシステムの**実行可能アプリケーション本体**です。 UI（ウィンドウ・ページ・コントロール）・ViewModel・設定サービスを統括し、キャプチャ・切出し・保存・ズーム・保存フォルダ・設定画面をユーザーに提供します。 キャプチャ・切出しのセッションは Parts.CaptureSelector.ControlAvaloniaUI、色選択は EsUtil.Ui.AvaloniaUI.ColorSelector、プラットフォーム抽象は EsUtil.Ui.AvaloniaUI.Interop を利用します。

## 2. 技術スタック

| 項目 | 内容 |
| --- | --- |
| **プロジェクト** | `App.AvaloniaUI` |
| **ルート名前空間** | `App.AvaloniaUI` |
| **言語** | C# 14（.NET 11.0） |
| **UI フレームワーク** | Avalonia UI 12.1（Avalonia.Desktop / Avalonia.Themes.Fluent / FluentAvaloniaUI） |
| **MVVM フレームワーク** | CommunityToolkit.Mvvm 8.x（ソースジェネレーター） |
| **ターゲットフレームワーク** | net11.0-windows10.0.17763.0 |
| **ビルドツール** | MSBuild / .NET SDK 10.0 |
| **DI** | Microsoft.Extensions.DependencyInjection |
| **ログ** | Serilog 4.x + Serilog.Sinks.File（ファイル出力 `%LOCALAPPDATA%\SaveEvidence\logs\SaveEvidence.AvaloniaUI.<yyyyMMdd>.log`）+ Microsoft.Extensions.Logging（LoggerMessage ソース生成） |
| **シリアル化** | System.Text.Json（設定ファイル） |
| **テスト** | xUnit v3 の 4 系 / Microsoft Testing Platform / Avalonia.Headless |
| **依存プロジェクト** | Parts.CaptureSelector.ControlAvaloniaUI / EsUtil.Ui.AvaloniaUI.ColorSelector / EsUtil.Ui.AvaloniaUI.Interop |

## 3. アーキテクチャ

### 3.1 レイヤー構造

```text
View Layer（MainWindow / CapturePage / FolderViewPage / UndoPage / SettingsPage）
  → ViewModel Layer（MainViewModel / FolderViewViewModel / UndoViewModel）
    → Model / Service Layer（UndoHistory / SettingsService 等）
      → 外部ライブラリ（Parts.CaptureSelector.ControlAvaloniaUI / EsUtil.Ui.AvaloniaUI.ColorSelector / EsUtil.Ui.AvaloniaUI.Interop）
```

### 3.2 依存方向

- 依存は**一方向の階層構造**（View → ViewModel → Service / Model → 外部ライブラリ）。
- ViewModel は View の詳細（コントロール型）に依存せず、公開プロパティ・コールバックで連携する。
- サービスはインターフェース（`ISettingsService`）を介して注入される（DIP）。
- ズーム計算・表示は `CaptureSelectorControl`（`ZoomViewControl` を内包。 Parts.CaptureSelector.ControlAvaloniaUI 経由の推移的依存）に委譲し、app は `CaptureSelectorControl` の `Source` 設定・`ZoomChanged` 購読で操作を指示する（一方向依存）。

## 4. 例外処理ポリシー

### 4.1 基本方針

- ユーザー操作起因の例外は各イベントハンドラ内で catch し、UI の応答性を維持する。
- ファイル保存・画像処理の例外は catch し、`false` または空値を返す。
- 設定ファイル読み書きの例外は catch し、デフォルト値で続行する。
- グローバル例外は Avalonia の標準例外処理に委ねる（デバッグビルドでは Avalonia.Diagnostics が未処理例外を表示）。
- ログは LoggerMessage ソース生成（`src/App.AvaloniaUI/src/Logging/AppLog.cs`）で出力する。 操作イベントは Information、障害は Error / Warning で記録する。

### 4.2 本プロジェクト固有の例外処理

- キャプチャセッションの例外は Parts.CaptureSelector.ControlAvaloniaUI がオーバーレイを閉じて通常状態に復帰する（app は結果を Task で受ける）。
- クリップボードからの画像取得に失敗した場合は無視し、既存のプレビューを維持する。
- サムネイル読み込み（FolderViewPage）の失敗は null を返し、アイテム一覧に影響させない（代替画像のまま表示する）。
- 背景のサムネイル生成で想定外の例外が発生した場合は Warning で記録して次の生成へ進む（1 件の失敗で一覧の生成を止めない。 `IThumbnailGenerationScheduler` の `onError`）。
- 起動後の先読み（`MainWindow.WarmUpThumbnails`）の失敗も Warning で記録して続行する（ページを開いたときに改めて構築される）。

## 5. コンポーネント図

```mermaid
flowchart TB
    subgraph APP["app プロジェクト (app)"]
        direction TB
        Main["MainWindow<br/>公開ウィンドウ（ナビゲーション統括）"]
        CV["CaptureSelectorControl<br/>公開複合コントロール<br/>（ズーム + 領域選択 + ルーペ）"]
    end
    subgraph Dep["外部依存プロジェクト（主要コンポーネント）"]
        SN["CaptureSessionControl<br/>公開 Facade（キャプチャ・切出し）"]
        CPK["EsUtil.Ui.AvaloniaUI.ColorSelector<br/>公開コントロール（色選択）"]
    end
    subgraph Infra["外部基盤"]
        direction TB
        Serilog["Serilog 4.x<br/>ログ出力"]
    end

    Main --> CV
    Main --> SN
    CV --> SN
    Main --> CPK
```

## 6. コンポーネント一覧

### 6.1 MainWindow

- **分類**: 公開ウィンドウ（`public sealed partial class : Window`）
- **責務**:
  - ナビゲーション（キャプチャ / 保存フォルダ / 履歴 / 設定）の統括
  - キャプチャ（ScreenSelect / WindowSelect / AreaSelect）の開始と結果の反映
  - グローバルホットキーの登録・WM_HOTKEY 受信（`IGlobalHotKeyService` 経由）。 **登録はウィンドウの生成時に 1 度だけ行い、ウィンドウが開いている間は常に有効**（ページの切り替えで解除しない。 解除すると設定・保存フォルダ・履歴のページを開いている間だけキャプチャのホットキーが効かなくなる）
  - 設定変更の CaptureSessionControl への即時反映（`ApplyCaptureSessionSettings`）
  - ウィンドウ位置・サイズの復元 / 保存
- **公開メンバー**: `StartSelectionMode(CaptureType)` / `ApplyCaptureSessionSettings()` 等
- **依存**: CapturePage / FolderViewPage / UndoPage / SettingsPage / MainViewModel / SettingsService / CaptureSessionControl / IGlobalHotKeyService / ConfirmDialog

### 6.2 CapturePage

- **分類**: 公開ページ（`public sealed partial class : UserControl`）
- **責務**:
  - 画像プレビュー（`CaptureSelectorControl`（ズーム + 領域選択 + ルーペを内包））の統括
  - 注釈（`AnnotationEditorPanel`。 枠線・吹き出しの編集・元に戻す / やり直す）の統括と、保存時の `*.annotations.json` / `*.annotated.*` の書き出し
  - 切出し（Crop）セッションの開始・確定・キャンセル（非切り出しモードではプレビュー画像のダブルクリックと画像の右クリック メニューの「切り出し」からも開始）
  - キャプチャメニュー（全画面 / ウィンドウ / 範囲選択）の受付
  - ステータスバーへのポインタ座標・画像サイズ表示
  - Ctrl ショートカット（保存 / コピー / 貼り付け / Undo / Redo / 切り出し / ズーム）の一括処理（`OnGlobalKeyDown`）
- **公開メンバー**: `Initialize(...)` / `ExitCropMode()` / `CleanupCaptureResources()` 等
- **依存**: MainViewModel / CaptureSelectorControl（Parts.CaptureSelector.ControlAvaloniaUI 経由の推移的依存）/ `AnnotationEditorPanel`（EsUtil.Ui.AvaloniaUI.Annotation）/ CaptureSessionControl / UndoHistory / AppLog

### 6.3 FolderViewPage

- **分類**: 公開ページ（`public sealed partial class : ViewModePageBase`）
- **責務**:
  - 保存先フォルダの画像一覧表示（サムネイル + ファイル名）
  - 表示モード（特大 / 大 / 中）・ソート（昇順 / 降順）の切替
  - 表示モード・ソート順の設定保存（`Settings.FolderViewModeIndex` / `Settings.FolderViewSortAscending`）とページ表示時復元
  - ダブルクリックで既定アプリによりファイルを開く
- **保持する画像**: **表示用のサムネイル（`Bitmap`）だけ**を保持する。 原寸の画像は保持せず、原寸が必要な操作（ダブルクリックで開く）は `FilePath` からファイルを読み込む
- **サムネイルの生成**: 背景で行う（`IThumbnailGenerationScheduler`）。 一覧の構築では生成せず、**生成済み（キャッシュ済み）の分だけをその場で表示**し、未生成の行は代替画像（`ThumbnailCore.GetPlaceholder`）を表示して生成が終わった 1 件から差し替える。 生成はページの表示状態に従い、**表示中は並列（全力）・非表示では 1 件ずつ**（`ViewModePageBase.OnPageVisibilityChanged` が `IsActive` を切り替える）。 一覧の差し 替え時は `Clear()` で未実行の要求を捨て、古い結果を反映しない
- **生成の順序**: **見えている行を先に、その中では上方の行を先**に生成する（`ThumbnailPriority`）。 一覧のスクロール位置と高さから可視領域を求め、行の配置（コンテナの Bounds）が重なるかを判定して未実行の要求の優先度を付け直す（`LayoutUpdated` と `ScrollChanged`）。 見え方が変わっていなければ何もしない。 スクロールが未解決の間は全件を見えている扱いにし、上方から順に生成する
- **キャッシュ**: キーはパス・要求サイズ・更新日時（内容が変われば再生成）。 上限は**表示件数以上**を渡す（上限超過時に保持中の値が破棄され、描画が破棄済みバッファへ触れるのを防ぐ）
- **特徴**: 一覧は EsUtil の `ThumbnailControl` を使い、配置と見た目は EsUtil の `ThumbnailLayout` / `ThumbnailPresenter` が単一所有する
- **テーマ対応**: リスト背景・ファイル名ラベル・サムネイル枠線/影はテーマ（ライト/ダーク）に応じて切り替わる。 背景・枠線・文字色は Fluent テーマの標準リソース（`DynamicResource`）を参照し、影のみ App リソース（`ThumbnailShadow`）で定義する
- **復元タイミング**: `IsVisible` 変更時（ナビゲーション再表示）に保存済み設定を復元し、ToggleButton の選択状態へ同期して一覧を再構築する（`ViewModePageBase` に共通化）
- **起動への影響**: ページの生成時に用意するのはスケジューラ（`IThumbnailGenerationScheduler`）だけである。 一覧の構築と生成要求は
  **（1）起動直後**（`MainWindow` がウィンドウの `Opened` の後に `WarmUp` を呼ぶ）と **（2）ページを表示したとき**に行い、
  起動（ウィンドウ表示まで）はサムネイルの作業を待たない。 先読みの生成は表示されていないページの負荷（1 件ずつ）で進むため、
  表示中のキャプチャページの操作を妨げない。 先読みの件数と時刻はログ（`サムネイルの先読みを開始`）で確認できる
- **依存**: FolderViewViewModel / MainViewModel / SettingsService / `IThumbnailGenerationScheduler`（EsUtil の `EsUtil.Feature.Thumbnail`）/ `ThumbnailCore.GetPlaceholder`

### 6.4 UndoPage

- **分類**: 公開ページ（`public sealed partial class : ViewModePageBase`）
- **責務**:
  - Undo / Redo スタックと現在のプレビュー画像を時系列順（新しい → 古い）にサムネイル一覧表示
  - 現在のキャプチャページに表示中の画像を青枠（`BorderBrush #0078D4`・`BorderThickness 3`）で強調
  - 表示モード（特大 / 大 / 中）の切替と設定保存（`Settings.UndoViewModeIndex`）・ページ表示時復元
  - サムネイルのダブルクリックで一時ファイル（PNG）に保存し、OS の既定アプリ（外部ツール）で開く
- **表示順**: Redo（新しい）→ 現在 → Undo（古い）の固定（時系列順で新しい → 古い）
- **サムネイルの生成**: 縮小（表示用の射影）を背景で行う（`IThumbnailGenerationScheduler`）。 一覧の構築では全行を代替画像（`ThumbnailCore.GetPlaceholder`）で表示し、生成が終わった 1 行から差し替える。 生成はページの表示状態に従い、**表示中は並列（全力）・非表示では 1 件ずつ**。 一覧の差し替え時は `Clear()` で未実行の要求を捨て、古い結果は作った射影を解放して捨てる
- **生成の順序**: **見えている行を先に、その中では上方の行を先**に生成する（`ThumbnailPriority`）。 可視領域と行の配置から未実行の要求の優先度を付け直す（`LayoutUpdated` と `ScrollChanged`）。 見え方が変わっていなければ何もしない
- **履歴の変化への追従**: プレビュー画像の変更（キャプチャ・貼り付け・戻す / やり直し）を購読し、**ページを表示していなくても**
  一覧を再構築する（低負荷で生成するため、キャプチャページの操作を妨げない）。 これにより、ページへ切り替えた時点で生成済みのサムネイルが並ぶ
- **再構築の省略**: 履歴の状態（表示モードのサイズ・Redo 段数・Undo 段数・現在の画像の参照）が前回と同じ場合は再構築しない
  （先読みした縮小画像をそのまま使い、表示のたびに縮小し直さない）
- **更新タイミング**: `IsVisible` 変更時（ナビゲーション再表示）に自身で最新の履歴を読み込む（保存済み設定の復元と一覧の再構築。 `ViewModePageBase` に共通化）
- **依存**: UndoViewModel / MainViewModel（PreviewImage・DI シングルトン）/ UndoHistory（DI シングルトン・CapturePage と共有）/ `IThumbnailGenerationScheduler`（EsUtil の `EsUtil.Feature.Thumbnail`）/ `ThumbnailCore.GetPlaceholder`

### 6.5 SettingsPage

- **分類**: 公開ページ（`public sealed partial class : UserControl`）
- **責務**: アプリケーション設定（外観・キャプチャ・ルーペ・保存・表示・ラベル・ホットキー）の編集 UI
- **外観テーマ設定**: テーマ（`ThemeMode`: Light / Dark / System）と色の表記（`ColorTextFormat`）を ComboBox で選択。 System は OS の設定に追従
- **外観設定（キャプチャページ）**: 選択枠・暗転・ハンドル・マーカー・ルーペ・ラベル・座標ラベルの色と寸法を指定。 中身の先頭（見出しの下）の「デフォルト値に戻す」ボタンで `Settings.ResetAppearanceToDefaults()` により一括復元（外観設定以外は変更されない。 見出しへ置くと開閉と取り違えるため）
- **外観設定（注釈）**: 新しく追加する注釈の既定値を指定（既存の注釈は変わらない）
- **折りたたみ**: 「外観設定（キャプチャページ）」と「外観設定（注釈）」は項目が多いため、初期表示を閉じたアコーディオン（`Expander`）にし、見出しを押すと開閉する
- **ラベル設定**: キャプチャ選択画面の左上ラベル（1 行目 = サイズ / 2 行目 = 操作 / 3 行目 = 情報）を行ごとに設定。 各行で表示・文字色・背景色・フォントサイズを個別に設定可能（背景色は不透明度を統合した `#AARRGGBB` 形式。 カラーピッカーでアルファも設定できる）
- **設定項目の対応先**: 全設定項目と反映先コントロールの対応は `SPEC_SettingTargetTable.md` を参照
- **ログ**: 「出力ログレベル」（すべて / デバッグ / 情報 / 警告 / エラー / 重大。 **既定は「情報」**。 **変更は再起動なしで反映**）。 「ログファイルを表示」で当日のログ ファイル（`%LOCALAPPDATA%\SaveEvidence\logs\<アセンブリ名>.<yyyyMMdd>.log`）を既定のアプリで開く。 当日分が無いときはログ フォルダをエクスプローラーで開く。 「ログフォルダを表示」（「ログファイルを表示」の右隣）はログ フォルダをエクスプローラーで開く（手順は `LogFileActions.ShowCurrentLogFile` / `LogFileActions.ShowLogFolder`、レベルの切り替えは `AppLogging`（いずれも App.Core）が単一所有する）
- **色選択**: 色選択コントロール（EsUtil.Ui.AvaloniaUI.ColorSelector）のタブは標準の「代表」と「Picker」だけを出す（カスタム・色名・テーマのタブは出さない）
- **依存**: SettingsService / EsUtil.Ui.AvaloniaUI.ColorSelector（色選択）

### 6.6 CaptureSelectorControl（ズーム・パン表示と領域選択）

ズーム・パン・Fit 表示は **`CaptureSelectorControl`**（内部に `ZoomViewControl` と `CaptureSelectorControl` を内包する複合コントロール。 `Parts.CaptureSelector.ControlAvaloniaUI` 経由の推移的依存）が提供する。 CapturePage が `CaptureSelectorControl` の `Source` を設定し、`ZoomChanged`（ズーム率・可否）・`ViewportChanged`（パン・ズーム）を購読して操作を指示する。 `CaptureSessionControl.StartCropAsync` は `CaptureSelectorControl` を受け取り、切出しセッション（座標変換・確定・キャンセル）を管理する。 切り出しの対象画像は `CaptureSelectorControl.Source` から解決する（画像を別引数で渡さない）。 詳細は `CaptureSelectorControl` の `SPEC_System.md` を参照。

### 6.7 ViewModel 群

| コンポーネント | 分類 | 責務 |
| --- | --- | --- |
| `MainViewModel` | `ObservableObject` | メイン画面の状態（PreviewImage / ZoomPercent / ZoomDisplayText / PointerDisplayText / 保存・コピーコマンド等）。 テーマ選択肢 `ThemeModes` を提供 |
| `FolderViewViewModel` | `ObservableObject` | 保存フォルダの状態（ItemCount / SelectedViewModeIndex / IsSortAscending / FolderPathText） |
| `UndoViewModel` | `ObservableObject` | 履歴の状態（ItemCount / SelectedViewModeIndex） |

### 6.8 SettingsService

- **分類**: 公開サービス（`public sealed class : ISettingsService`）
- **責務**: 設定（`Settings`）の JSON 永続化（`%LOCALAPPDATA%\SaveEvidence\settings.json`）。 Lock によるスレッドセーフな読み書き
- **特徴**: enum（`ThemeMode` 等）は数値ではなく文字列で保存（`JsonStringEnumConverter`）。 設定ファイルの可読性向上
- **依存**: System.Text.Json / Settings

### 6.9 その他のコントロール

| コンポーネント | 分類 | 責務 |
| --- | --- | --- |
| `ViewModePageBase` | 公開基底ページ（`public abstract class : UserControl`） | 表示モードを持つ一覧ページ（FolderViewPage / UndoPage）の共通基盤。 設定復元・保存、ToggleButton 同期、ページ表示時の一覧再構築、表示状態の通知（サムネイル生成の負荷切替）を共通化 |
| `ThumbnailCore.GetPlaceholder`（EsUtil の `EsUtil.Feature.Thumbnail`） | 静的クラス（`public`） | サムネイルの生成が終わるまで一覧に表示する代替画像（透明な正方形）の提供。 寸法ごとに 1 枚を共有し、**破棄しない**（借用して表示するだけ） |
| `FileNameTemplate` | 公開ユーティリティ（`public sealed partial class`） | ファイル名テンプレートの解析・生成・検証。 日時プレースホルダ（`{date}` / `{time}` 等）とエスケープ（`{{` / `}}`）の解決、右端数値のオートインクリメント。 外部仕様は SPEC_ExtFunc.md（5. ファイル名テンプレート）を参照 |

### 6.10 App（テーマ適用）

- **分類**: アプリケーションエントリポイント（`public sealed partial class : Application`）
- **責務**: DI コンテナ初期化（Program.cs）・MainWindow 表示・テーマ（`ThemeMode`）の `RequestedThemeVariant` への反映
- **テーマ反映**: 起動時に `Settings.ThemeMode` を反映し、変更時は `PropertyChanged` 購読で即時反映する。 `Light` → `ThemeVariant.Light` / `Dark` → `ThemeVariant.Dark` / `System` → `ThemeVariant.Default`（OS 追従）
- **特徴**: FluentTheme の DynamicResource により、テーマ切替で全コントロールの色が自動的に切り替わる。 保存フォルダ等は標準リソース（`SystemControlBackgroundAltHighBrush` 等）を参照し、サムネイル影のみ App リソース（`ThumbnailShadow`）で定義する

## 7. 依存ルール

- 依存方向は**一方向の階層構造**（View → ViewModel → Service / Model → 外部ライブラリ）。
- View は ViewModel に依存する（DataBindings とイベントハンドラ経由）。 ViewModel は View の詳細（コントロール型）に依存しない。
- サービスはインターフェース（`ISettingsService`）を介して注入される（DIP）。
- ズーム計算・表示は `CaptureSelectorControl`（`ZoomViewControl` を内包。 Parts.CaptureSelector.ControlAvaloniaUI 経由の推移的依存）に委譲し、app は `CaptureSelectorControl` の `Source` 設定・`ZoomChanged` 購読で操作を指示する（一方向依存）。
- キャプチャ・切出しの詳細は Parts.CaptureSelector.ControlAvaloniaUI に委譲し、app は公開 Facade（CaptureSessionControl）のみに依存する。
- 注釈の描画・入力・変更履歴は `EsUtil.Ui.AvaloniaUI.Annotation`（`AnnotationEditorPanel` / `AnnotationLayerControl`）と `EsUtil.Feature.Annotation` に委譲し、app は保存（JSON と合成画像の書き出し）だけを担う。

## 8. ログ

ログ定義は `src/App.AvaloniaUI/src/Logging/AppLog.cs`（LoggerMessage ソース生成）に集約し、Serilog 経由で `%LOCALAPPDATA%\SaveEvidence\logs\SaveEvidence.AvaloniaUI.<yyyyMMdd>.log`（日次ローテーション・7日で自動アーカイブ・削除）へ出力する。 ログは UI 版ごとに分かれ、設定ファイルだけを 4 つの UI 版で共有する。

| LogLevel | 対象 | 例 |
| --- | --- | --- |
| `Information` | ユーザー操作の主要イベント（低頻度） | キャプチャメニュークリ ック / ホットキー発火 / キャプチャ開始・戻り値（ズーム変更 % はコアの `CapturePreviewLogMessage` が出力） |
| `Error` | 例外・失敗 | 設定変更の CaptureSessionControl 反映で例外 |

詳細は `SPEC_ExtFunc.md` の「8. ログ」を参照。

## 9. ライフサイクル

```mermaid
sequenceDiagram
    participant Prg as Program.cs
    participant MW as MainWindow
    participant VM as MainViewModel
    participant SS as SettingsService
    participant SN as CaptureSessionControl

    Prg->>Prg: DI コンテナ構築（SettingsService / MainViewModel / UndoHistory / MainWindow）
    Prg->>MW: ウィンドウ生成・表示
    MW->>VM: DataContext 設定
    MW->>SS: 設定読み込み・ウィンドウ位置復元
    MW->>SN: CaptureSessionControl 生成（ロガー注入・設定反映）
    MW->>MW: ホットキー登録・WndProc サブクラス化

    MW->>SN: StartCaptureAsync（キャプチャ）
    SN-->>MW: CaptureResult（画像変更）
    MW->>MW: CapturePage に画像反映（PreviewImage 変更 → CaptureSelectorControl.Source 設定）

    MW->>SS: ウィンドウ位置・サイズ保存（Closing）
    MW->>MW: ホットキー解除・CaptureSessionControl.Dispose
```
