# App.MewUI 手動確認書

**自動テストで確認できない操作**（実描画・DPI・入力の感触・ウィンドウの配置）の確認項目です。

MewUI版の文字認識項目は、実GUIの余白・見た目に依存する操作以外を UnitTest / UIUnitTest へ移行済みです。

## 目次 <!-- omit from toc -->

- [1. 自動テストへ移行済み](#1-自動テストへ移行済み)
- [2. 人が実施する項目（AI は実施できない）](#2-人が実施する項目ai-は実施できない)

## 1. 自動テストへ移行済み

| 項目 | 自動テストの主な検証先 |
| --- | --- |
| エンジン選択・文字認識設定の表示 | `src/App.MewUI/uitests/TextRecognitionUi.Tests.cs` |
| キャプチャページの文字認識UIの組み立て | `src/App.MewUI/uitests/TextRecognitionUi.Tests.cs` |
| 認識・重ね表示の切替・画像差し替え | `src/App.Core/tests/TextRecognition.Tests.cs` |
| 全文コピー・選択コピー・表形式・1行形式 | `src/App.Core/tests/TextRecognition.Tests.cs` |
| 行選択・矩形選択・保存と読み込み | `src/App.Core/tests/TextRecognition.Tests.cs` |

## 2. 人が実施する項目（AI は実施できない）

画面キャプチャでは判定できない項目です。

（現在、人だけが実施できる項目はありません。）
