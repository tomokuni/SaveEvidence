# App.AvaloniaUI

![Release](https://github.com/tomokuni/SaveEvidence/actions/workflows/release.yml/badge.svg)
![Build](https://github.com/tomokuni/SaveEvidence/actions/workflows/build.yml/badge.svg?branch=main)
![Platform](https://img.shields.io/badge/Platform-Windows%2010%20(1809%2C%2017763)%2B-0078D6)
![.NET](https://img.shields.io/badge/.NET-11.0-512BD4)
![Avalonia](https://img.shields.io/badge/UI-Avalonia-8D46D6)
![License](https://img.shields.io/badge/License-MIT-3DA639)

> プロジェクト名: `App.AvaloniaUI`（Avalonia UI 版）。 MewUI 版は `App.MewUI`、UI 非依存のコアは `App.Core` にあります。

## 目次 <!-- omit from toc -->

- [1. 概要](#1-概要)
- [2. 機能一覧](#2-機能一覧)
- [3. システム要件](#3-システム要件)
- [4. ビルドと実行](#4-ビルドと実行)
  - [4.1 配布ビルド（Native AOT）](#41-配布ビルドnative-aot)
- [5. クイックスタート](#5-クイックスタート)
- [6. 画面構成](#6-画面構成)
- [7. キャプチャ](#7-キャプチャ)
- [8. 画像の保存](#8-画像の保存)
  - [8.1 ファイル名テンプレート](#81-ファイル名テンプレート)
  - [8.2 保存先フォルダ](#82-保存先フォルダ)
  - [8.3 注釈の保存](#83-注釈の保存)
- [9. キーボードショートカット](#9-キーボードショートカット)
- [10. 保存フォルダ](#10-保存フォルダ)
- [11. 履歴](#11-履歴)
- [12. 設定画面](#12-設定画面)
- [13. ログ](#13-ログ)
- [14. 依存関係](#14-依存関係)
- [15. ドキュメント](#15-ドキュメント)
- [16. プロジェクト構成](#16-プロジェクト構成)
- [17. テスト](#17-テスト)
- [18. ライセンス](#18-ライセンス)

---

## 1. 概要

Windows デスクトップ上の画面をキャプチャし、プレビュー・編集・保存するための Avalonia UI アプリケーションです（.NET 11.0 / C# 14 / MVVM）。

キャプチャ（全画面 / ウィンドウ選択 / 範囲選択）、切出し、ズーム・パン表示、ファイル名テンプレートによる保存、保存フォルダ、Undo / Redo 履歴、テーマ切替を提供します。

ウィンドウは自前のタイトル バー（高さ 32 DIP・タイトル文字なし・右端に最小化 / 最大化 / 閉じる）で表示します。 タイトル バー相当の帯（上端 32 DIP・ボタンの無いところ）をドラッグするとウィンドウを移動でき、ダブルクリックで最大化と元のサイズを切り替えます。 ナビゲーション パネルは開閉でき、幅は展開 136 / 収納 40 DIP・項目の文字サイズは 14 DIP です（幅と文字サイズは `NavPanelMetrics`（App.Core）が単一所有し 4 UI 版で共通）。 パネルの背景色と画像領域の背景色、選択中の項目の表示（薄いグレー `#DEDEDE` の角丸背景 + 左端 3 DIP の青いマーク `#0067C0`）は `AppPalette`（App.Core）が単一所有します（暗色は ナビ `#2B2B2B` / 画像領域・ページ `#202020` / 選択 `#373737` / マーク `#4CC2FF`。 選択表示は WinUI 3 と同じ）。 ナビゲーション パネルの下端には UI 名と実際のバージョンを 2 行（例: `AvaloniaUI` / `v0.1.0`）で表示します（`AppVersion`（App.Core）が表記を単一所有）。 クライアント領域をタイトル バーへ拡張し（WindowDecorations="BorderOnly"）、標準の装飾は使いません（タイトル文字が左上のアプリ アイコンと重なるため）。 タスクバーの表示は Window.Title（SaveEvidence）が担います。

## 2. 機能一覧

- **キャプチャ**: 全画面（`ScreenSelect`）/ ウィンドウ選択（`WindowSelect`）/ 範囲選択（`AreaSelect`）の 3 モード
- **切出し（Crop）**: プレビュー画像上の選択矩形で元画像から切り出し（ツールバー・`Ctrl+R`・`Crop - 切り出し` メニューのほか、非切り出しモードでプレビュー画像をダブルクリックするか、画像の右クリック メニューの「切り出し」からも開始）
- **ズーム・パン**: Fit 表示・固定倍率（10〜500%）・パン・マウスホイールズーム（`CropViewControl` が内包する `ZoomViewControl` に委譲）
- **注釈**: 枠線・吹き出しの追加・移動・サイズ変更・本文のその場編集（文字単位の書式）・削除（メニューの「Annotation - 選択中の削除」または `Delete` キー）・元に戻す / やり直す。 保存時に元画像へ加えて `*.annotations.json` と `*.annotated.*` を書き出す
- **保存**: ファイル名テンプレート（日時プレースホルダ・オートインクリメント）・上書き確認。 画像が変わっていない間・起動直後の初期画像・テンプレートが無効な間は保存できない（ボタンとメニューを無効表示）
- **自動保存**: ツールバーの「自動保存」トグルが有効な間は、画像が変わるたびに自動で保存する
- **タスクバーの非表示**: ツールバーの「タスクバーを隠す」チェックボックス（設定画面の「キャプチャ時にタスク バーを隠す」と連動）が有効な間は、撮影画像にタスク バーを写さない
- **文字認識（OCR）**: ツールバーの文字認識ボタンで画像から日本語・英数字を取り出し、**認識した文字を画像の上の同じ位置へ重ねて表示**します（画像の位置以外は覆いません）。 **重ね表示中はボタンが選択中の見た目（アクセント色）になり、もう一度押すと隠れます**（結果は保持し、次に押すと認識し直さずに表示します）。 重ねた文字はドラッグで選択でき（ダブルクリックで語・`Ctrl+A` で全選択）、選んだ範囲だけをコピーできます。 メニューの「表としてコピー」「1 行にまとめてコピー」も使えます。 結果はツールバーのコピー ボタンでクリップボードへ取り出せ、保存時に `<画像名>.ocr.json` へ残します（開き直すと再現）。 エンジンは設定ページの「文字認識設定」で **自動（OneOCR → RapidOCR → Windows の OCR）** と 3 つの個別指定から選べます（変更は次の認識から反映）。 **RapidOCR は「RapidOCR のモデルと DLL を取得」で取得**してから使います。 OneOCR は Snipping Tool が入っていれば追加の配布物なしで使えます。 Windows の OCR を使う場合は OCR 言語（言語オプションの光学式文字認識）が必要です
- **クリップボード連携**: 画像のコピー / 貼り付け
- **保存フォルダ**: 保存先フォルダの画像一覧（表示モード 特大/大/中・ソート・サムネイル）
- **Undo / Redo 履歴**: 編集履歴の一覧表示・復元
- **テーマ**: ライト / ダーク / システム（OS 追従）
- **グローバルホットキー**: 他アプリを操作中でもキャプチャを開始（設定画面でカスタマイズ）

## 3. システム要件

- .NET 11 SDK
- Windows 10 バージョン 1809（ビルド 17763）以降
- Avalonia 12.1

## 4. ビルドと実行

```bash
# ソリューション全体をビルド
dotnet build SaveEvidence.slnx

# アプリを実行
dotnet run --project src/App.AvaloniaUI/src/App.AvaloniaUI.csproj

# テストを実行
# UnitTest（表示不要）
dotnet test --project src/App.AvaloniaUI/tests/App.AvaloniaUI.Tests.csproj

# UIUnitTest（実GUI表示）
dotnet test --project src/App.AvaloniaUI/uitests/App.AvaloniaUI.UiTests.csproj
```

### 4.1 配布ビルド（Native AOT）

```bat
buildScript\publish_AvaloniaUI.bat
```

- 出力: `publish/avaloniaui-win-x64-aot`（`SaveEvidence.AvaloniaUI.exe` + ネイティブ DLL）

- ネイティブ DLL は `libSkiaSharp.dll` / `av_libglesv2.dll` / `libHarfBuzzSharp.dll` です。
- **設定の JSON はソース生成コンテキスト（`SettingsJsonContext`）を `SettingsService` へ注入しています。 **
  反射ベースのシリアル化は AOT / トリミングで公開プロパティが削除され、終了時に**設定が空（`{}`）になって全損します**（実測）。
  設定項目を追加するときは `Settings` を変更すれば自動で追従しますが、`SettingsJsonContext` を消したり別経路で `SettingsService` を生成しないでください。

## 5. クイックスタート

1. アプリを起動するとキャプチャページが表示されます。
2. ツールバーのキャプチャボタン（全画面 / ウィンドウ選択 / 範囲選択）またはグローバルホットキーでキャプチャを開始します。
3. キャプチャ結果がプレビューに表示されます。 必要に応じて切出し・ズームを行います。
4. 「保存」ボタンまたは `Ctrl+S` で保存します（ファイル名テンプレートに従って自動命名）。

## 6. 画面構成

ナビゲーションパネル（左側）から 4 つのページを切り替えます。

| ページ | 内容 |
| --- | --- |
| キャプチャ | 画像プレビュー・切出し・ズーム・ルーペ・注釈（注釈トグルで編集モード） |
| 保存フォルダ | 保存先フォルダの画像一覧 |
| 履歴 | Undo / Redo 履歴のサムネイル一覧 |
| 設定 | 外観 / キャプチャ / 保存 / 表示 / ホットキー / ラベル設定 |

## 7. キャプチャ

キャプチャは次のいずれかの方法で開始できます。

- ツールバーのキャプチャボタン
- キャプチャメニュー（`Capture`）
- グローバルホットキー（他アプリを操作中でも動作。 設定画面でカスタマイズ可能）

キャプチャ中はアプリ本体が自動的に非表示になり、選択した領域（またはウィンドウ・全画面）がキャプチャされます。 完了するとプレビューが更新されます。

## 8. 画像の保存

### 8.1 ファイル名テンプレート

保存ファイル名はテンプレート文字列から自動生成されます。 `{ }` で囲まれたトークンを日時値へ置換します。

| トークン | 置換後 | 例 |
| --- | --- | --- |
| `{date}` | 日付（yyyyMMdd） | `20260819` |
| `{time}` | 時刻（HHmmss） | `235200` |
| `{yyyy}` | 年 | `2026` |
| `{MM}` | 月 | `08` |
| `{dd}` | 日 | `19` |
| `{HH}` | 時（24 時間） | `23` |
| `{mm}` | 分 | `52` |
| `{ss}` | 秒 | `00` |

- 複合トークン（例: `{yyyyMMdd}`）も使用できます。
- 中括弧自体は `{{` / `}}` でエスケープします。
- **オートインクリメント**: テンプレート内の一番右の数値連続が保存ごとに +1 されます（例: `screenshot_01.png` → `screenshot_02.png`。 `99` → `100`、`099` → `100`）。

### 8.2 保存先フォルダ

保存先フォルダには別名（`{名前}`）を使用できます（大文字小文字を区別しない）。 別名の一覧と展開先は設定ページの「フォルダの別名」と設定ファイルの `FolderAliases` で追加・編集・削除でき、`{MyPictures}` は既定の一覧に含まれます。

- 例: `{MyPictures}\SaveEvidence` → `C:\Users\<ユーザー名>\Pictures\SaveEvidence`（OneDrive へ移動している場合はその配下）
- **shell コマンド**（`shell:My Pictures` など）で書く。 OneDrive などへ移動したフォルダも実際の場所へ解決される。 shell コマンドが無効・空のときは「既定パスの目安」（`%USERPROFILE%` などの環境変数入りのパス）を展開に使う
- フォルダが存在しない場合は保存時に自動的に作成されます。
- 存在しないパスは設定画面のテキストボックス枠が赤くなります。

### 8.3 注釈の保存

注釈（枠線・吹き出し）が 1 件以上あるときは、画像に加えて次の 2 つを同じフォルダーへ書き出します。

| ファイル | 内容 |
| --- | --- |
| `<画像名>.annotations.json` | 注釈の文書（再編集できる形。 元画像の寸法・ファイル名・注釈ごとの外観と本文を持つ） |
| `<画像名>.annotated.<拡張子>` | 画像と注釈を**元画像ピクセルの 1:1** で合成した画像（拡張子は元画像と同じ） |

- 注釈が 1 件も無いときは書き出さず、**既に書き出した付随ファイルを削除します**（注釈をすべて削除した後に古い注釈ファイルが残ると、画像と食い違うため）。
- 画像を保存した後に注釈だけを変えて `Ctrl+S` した場合は、**画像を書き直さず**同じパスの付随ファイルだけを書き直します。
- 画像を差し替える（撮影・切り出し・貼り付け・Undo / Redo）と注釈は空になります（注釈の座標は元画像ピクセルのため）。

## 9. キーボードショートカット

キャプチャページで有効な Ctrl ショートカットです。

| ショートカット | 機能 |
| --- | --- |
| `Ctrl+S` | 画像を保存 |
| `Ctrl+C` | 画像をクリップボードにコピー |
| `Ctrl+V` | クリップボードから貼り付け |
| `Ctrl+Z` | 元に戻す（注釈の追加・変更・削除・本文の書式を先に戻し、尽きたら画像の変更（撮影・切り出し・貼り付け）を戻す） |
| `Ctrl+Y` | 元に戻すを取り消す（やり直し。 注釈の編集中は注釈の変更をやり直す） |
| `Ctrl+R` | 切り出し |
| `Ctrl+=` / `Ctrl+Add` | ズームイン |
| `Ctrl+-` / `Ctrl+Subtract` | ズームアウト |

ファイル名テンプレートの入力中でも保存（`Ctrl+S`）は効きます（コピー・貼り付けは入力中の文字編集を優先します）。

## 10. 保存フォルダ

保存先フォルダの画像ファイル（PNG / JPG / BMP / GIF / TIFF / WEBP / JPEG XR / HEIF / JPEG XL）をサムネイル一覧表示します。

- **表示モード**: 特大 / 大 / 中（選択状態は自動保存され、次回起動時に復元）
- **ソート**: 名前の昇順 / 降順
- **ダブルクリック**: OS の既定アプリでファイルを開く
- **Delete キー**: 選択中の画像を確認のうえごみ箱へ移動する
- **保存先パス**: ステータスバー右のパスをクリックするとエクスプローラーを開く（青字 + 下線）
- **更新**: ツールバーの更新ボタンで再読込

## 11. 履歴

キャプチャページの Undo / Redo スタックと現在のプレビュー画像を時系列順（Redo → 現在 → Undo）にサムネイル表示します。

- 現在の画像は青枠で強調表示されます。
- サムネイルのダブルクリックで一時ファイル（PNG）に保存し、OS の既定アプリで開きます。
- 表示モード（特大 / 大 / 中）は自動保存・復元されます。

## 12. 設定画面

設定画面では以下のカテゴリを編集できます。 変更は即座に自動保存されます。

| カテゴリ | 内容 |
| --- | --- |
| 外観テーマ設定 | テーマ（ライト / ダーク / システム）、色の表記（色名 + 不透明度 / カラーコード） |
| キャプチャ設定 | メインウィンドウを隠す、タスク バーを隠す、選択矩形の最小サイズ 等 |
| 保存設定 | ファイル名テンプレート、保存先フォルダ、フォルダの別名（初期表示は閉じたアコーディオン。 名前 / shell コマンド / 既定パスの目安） |
| 外観設定（キャプチャページ） | 選択枠・暗転・ハンドル・マーカー・ルーペ・ラベル・座標ラベルの色・サイズ、「デフォルト値に戻す」（初期表示は閉じたアコーディオン） |
| 外観設定（注釈） | 新しく追加する枠線・吹き出し・本文の既定値（色・太さ・角丸・文字サイズ・余白・しっぽの幅）と、選択時の枠線の色（既存の注釈にも適用。 既定は透明。 初期表示は閉じたアコーディオン） |
| 初期画像設定 | 画像を中央に配置、起動時の画像（初期表示は閉じたアコーディオン） |
| 矩形選択範囲の制限 | 画像外の選択を禁止（初期表示は閉じたアコーディオン） |
| 表示設定 | 保存フォルダ / 履歴の表示モード、ナビパネルの開閉状態 等 |
| ホットキー設定 | 全画面 / ウィンドウ選択 / 範囲選択のグローバルホットキー（クリックしてキーを押すか、直接入力） |

並びは 外観テーマ設定 / 保存設定 / 文字認識設定 / ホットキー設定 / キャプチャ設定 / 外観設定（キャプチャページ） / 外観設定（注釈） / 初期画像設定 / 矩形選択範囲の制限 / ログ です（ログは初期表示を閉じたアコーディオン）。

## 13. ログ

ログは Serilog によりファイル出力されます。

- 場所: `%LOCALAPPDATA%\SaveEvidence\logs\SaveEvidence.AvaloniaUI.<yyyyMMdd>.log`（UI 版ごとに分かれる）
- 保持: 7 日で自動アーカイブ・削除（日次ローテーション）
- 設定ファイル: `%LOCALAPPDATA%\SaveEvidence\settings.json`（JSON・enum は文字列で保存）
- 設定ページの「ログ」で「ログファイルを表示」（当日のログ ファイルを既定のアプリで開く。 無い場合はログ フォルダを開く）と「ログフォルダを表示」（ログ フォルダをエクスプローラーで開く）を押せます

## 14. 依存関係

| プロジェクト | 役割 |
| --- | --- |
| `App.Core` | UI 非依存のモデル・設定・ユーティリティ・表示用 ViewModel（設定モデル / 設定サービス / ファイル名テンプレート / Undo スタック / ホットキー解析 / 表示文字列） |
| `Parts.CapturePreview.ControlAvaloniaUI` | キャプチャ / 切出しセッション（Facade `CaptureSessionControl`）。 `CropViewControl` / `ZoomViewControl` は本プロジェクト経由の推移的依存 |
| `EsUtil.Ui.AvaloniaUI.ColorSelector` | 色選択コントロール（設定画面の色入力。 EsUtil のプロジェクト参照） |
| `EsUtil.Ui.AvaloniaUI.Interop` | プラットフォーム抽象（キャプチャ・要素検出・ウィンドウ操作・ホットキー） |

## 15. ドキュメント

- `SPEC_ExtFunc.md`（外部機能仕様書）
- `SPEC_System.md`（システム仕様書）
- `SPEC_SettingTargetTable.md`（設定項目と反映先の対応表）

## 16. プロジェクト構成

UI 非依存のモデル・ユーティリティ・ViewModel は `App.Core` へ分離しています（マルチ UI 対応）。

```text
src/App.AvaloniaUI/
├── src/               # アプリ本体（Avalonia 実装）
│   ├── Views/         # ウィンドウ・ページ（MainWindow / CapturePage / FolderViewPage / UndoPage / SettingsPage）
│   ├── Services/      # CaptureSettingsMapper 等（Avalonia 依存の実装。 画像の保存は App.Core の EsBitmapImageWriter を使う）
│   ├── Controls/      # BottomAlignWrapPanel
│   ├── Converters/    # EnumToDisplayNameConverter 等
│   ├── Icons/         # SVG アイコンの読み込み（IconLoader）
│   └── Logging/       # ログ定義（AppLog）
└── tests/             # ヘッドレステスト（App.AvaloniaUI.Tests）

src/App.Core/
├── src/
│   ├── Enum/          # AppPage / ThemeMode
│   ├── Models/        # Settings / FileNameTemplate / UndoHistory / ThumbnailScheduler / ThumbnailPriority
│   ├── Services/      # ISettingsService / SettingsService / IImageWriter / EsBitmapImageWriter
│   └── ViewModels/    # MainViewModel / FolderViewViewModel / UndoViewModel / ViewModeDisplay
└── tests/             # UI 初期化不要の単体テスト（App.Core.Tests・並列実行）
```

`App.Core` の型を AXAML から参照する場合は、名前空間が `EsUtil.SaveEvidence.App.Core.*` のため
`xmlns:vm="clr-namespace:EsUtil.SaveEvidence.App.Core.ViewModels;assembly=App.Core"` のように **`assembly=` の指定が必要**です。

## 17. テスト

`tests/` が表示不要の UnitTest を、`uitests/` が実GUI表示が必要な UIUnitTest を持ちます（xUnit v3 の 4 系 / Microsoft Testing Platform）。 実行手順と合否基準は [検証規約.md](../../.github/検証規約.md) が定めます。

```powershell
# UnitTest
dotnet test --project src/App.AvaloniaUI/tests/App.AvaloniaUI.Tests.csproj

# UIUnitTest
dotnet test --project src/App.AvaloniaUI/uitests/App.AvaloniaUI.UiTests.csproj
```

## 18. ライセンス

[MIT License](LICENSE)
