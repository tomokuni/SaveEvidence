# App.WinUI3 手動確認書

**自動テストで確認できない操作**（実描画・DPI・入力の感触・ウィンドウの配置）の確認項目です。 **AI が画面キャプチャで確認できる項目**と**人が実施する項目**に分けて書き、**経緯は書きません**（規則は [`.github/ドキュメント規約.md`](../../../.github/ドキュメント規約.md) §12）。

対象は**文字認識（OCR）**です。 範囲選択の切り出しは実装と入力経路が UnitTest / UIUnitTest で十分に検証できるため、自動テストへ移行しています。

## 目次 <!-- omit from toc -->

- [1. AI が実施できる項目（画面キャプチャ）](#1-ai-が実施できる項目画面キャプチャ)
  - [1.1 切り出し（自動テストへ移行済み）](#11-切り出し自動テストへ移行済み)
  - [1.2 文字認識の設定](#12-文字認識の設定)
  - [1.3 重ね表示とコピー](#13-重ね表示とコピー)
- [2. 人が実施する項目（AI は実施できない）](#2-人が実施する項目ai-は実施できない)

## 1. AI が実施できる項目（画面キャプチャ）

アプリを起動し、表の順に操作して画面をキャプチャし、期待結果と比べます。 操作はキー・ポインターの自動入力と UI オートメーションで行います。 文字を含む画像はクリップボードへ置いて `Ctrl+V` で貼り付けます。

### 1.1 切り出し（自動テストへ移行済み）

| 項目 | 自動テストの主な検証先 |
| --- | --- |
| 切り出し開始時の暗転・注釈・文字認識の非表示 | `src/Parts.CaptureSelector.ControlAvaloniaUI/uitests/Crop/CaptureSelectorControl.Tests.cs` / `src/Parts.CaptureSelector.ControlMewUI/uitests/Crop/CaptureSelectorControl.Tests.cs` / `src/Parts.CaptureSelector.ControlWinForms/uitests/Crop/CaptureSelectorControl.Tests.cs` の `SetSelectionEnabled` と選択クリア |
| 選択矩形・ハンドル・サイズラベル・ルーペ | `src/Parts.CaptureSelector.ControlAvaloniaUI/uitests/Crop/CaptureSelectorControl.Tests.cs` / `src/Parts.CaptureSelector.ControlMewUI/uitests/Crop/CaptureSelectorControl.Tests.cs` / `src/Parts.CaptureSelector.ControlWinForms/uitests/Crop/CaptureSelectorControl.Tests.cs` の選択矩形とルーペ描画 |
| Enter / Escape の確定・キャンセル | `src/App.WinUI3/tests/CapturePageShortcut.Tests.cs`、`src/Parts.CapturePreview.Core/tests/Capture/CaptureKeyActions.Tests.cs` |
| 解放の二重確定防止・再入防止 | `src/Parts.CapturePreview.Core/tests/Session/CaptureSessionSlot.Tests.cs` / `src/Parts.CapturePreview.Core/tests/Session/CaptureCompletion.Tests.cs` / `src/Parts.CapturePreview.Core/tests/Session/CaptureSessionState.Tests.cs` |

### 1.2 文字認識の設定

| # | 操作（API / GUI） | 期待結果 | 実施日 | 判定 | 実施結果 |
| --- | --- | --- | --- | --- | --- |
| 1 | GUI: 設定 > 文字認識設定 を開く | エンジンの選択肢（自動 / OneOCR（Snipping Tool） / RapidOCR（ONNX） / Windows の OCR）・「RapidOCR のモデルと DLL を取得」・状態の文言が出る | 2026/12/25 | 〇 | 選択肢を開き `Auto / OneOcr / RapidOcr / WindowsOcr` と取得済み状態を確認 |
| 2 | GUI: 「RapidOCR のモデルと DLL を取得」を押す | 取得が始まり（取得済みなら何も取得しない）、状態の文言が「RapidOCR のモデルと DLL は揃っています」になる | 2026/12/25 | 〇 | 取得済みの状態で操作し、「RapidOCR のモデルと DLL は揃っています」を維持 |

### 1.3 重ね表示とコピー

| # | 操作（API / GUI） | 期待結果 | 実施日 | 判定 | 実施結果 |
| --- | --- | --- | --- | --- | --- |
| 3 | GUI: 文字を含む画像を貼り付け、ツールバーの文字認識を押す | 画像の同じ位置に文字が重なり、ステータスに「文字を認識しました（N 行）」が出る | 2026/12/25 | 〇 | 2列画像で認識完了（6 行）を確認 |
| 4 | GUI: 3 の直後に画像の見た目を確かめる | 認識位置以外は覆われない（画像の濃い色が薄まらない） | 2026/12/25 | 〇 | スクリーンショットで文字位置以外を覆わないことを確認 |
| 5 | GUI: ツールバーのコピー（または `Ctrl+C`）を押す | クリップボードが認識した文字列になる（選択していればその範囲だけ） | 2026/12/25 | 〇 | 2列画像の全文を `A\r\nD\r\nB\r\nE\r\nC\r\nF` としてコピー |
| 6 | GUI: メニューの「Text - 表としてコピー」を選ぶ | クリップボードがタブ区切り（行区切りは改行）の文字列になる | 2026/12/25 | 〇 | `A\tD\r\nB\tE\r\nC\tF` を確認 |
| 7 | GUI: メニューの「Text - 重ね表示を終了」を選ぶ | 重ねた文字と行の下地が消え、画像だけになる | 2026/12/25 | 〇 | メニュー終了でA/D/B/E/C/Fの重ね表示が消えた |
| 8 | GUI: 文字を含む画像を貼り付け、ツールバーの文字認識を押す（結果が無い状態から） | ツールバーの文字認識ボタンが選択中と分かる見た目（アクセント色の面・反転したアイコン）になり、文字が重なる | 2026/12/25 | 〇 | メニューから認識完了し、A/D/B/E/C/Fが重なった |
| 9 | GUI: 8 のボタンをもう一度押す | ボタンが通常の見た目へ戻り、重ねた文字と行の下地が消え、画像だけになる | 2026/12/25 | 〇 | メニュー再選択で重ね表示を消す |
| 10 | GUI: 9 の直後にもう一度押す | ボタンが選択中の見た目へ戻り、文字が再び重なる（認識し直さない） | 2026/12/25 | 〇 | OCRメニューから再表示し、A/D/B/E/C/Fが認識し直さず戻る |
| 11 | GUI: アプリを起動し、キャプチャページを開く | 起動時に例外を出さず、範囲選択と文字認識コントロールが表示される | 2026/12/25 | 〇 | 配布物の SaveEvidence.WinUI3.exe を起動し、キャプチャページとOCRコントロールを確認 |

## 2. 人が実施する項目（AI は実施できない）

画面キャプチャでは判定できない項目です。

（現在、人だけが実施できる項目はありません。）
