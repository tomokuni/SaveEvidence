# Parts.CaptureSelector.ControlAvaloniaUI API リファレンス

## 目次 <!-- omit from toc -->

- [1. 文書概要](#1-文書概要)
- [2. CaptureSelectorControl](#2-captureselectorcontrol)
  - [2.1 モード](#21-モード)
  - [2.2 切り出しの API](#22-切り出しの-api)
  - [2.3 キャプチャ選択の API](#23-キャプチャ選択の-api)
  - [2.4 イベント](#24-イベント)
- [3. 使用例](#3-使用例)

## 1. 文書概要

| 項目 | 内容 |
| --- | --- |
| 対象 | `CaptureSelectorControl` |
| プロジェクト | `src/Parts.CaptureSelector.ControlAvaloniaUI/src/Parts.CaptureSelector.ControlAvaloniaUI.csproj` |
| 名前空間 | `EsUtil.SaveEvidence.Parts.CaptureSelector.AvaloniaUI` |
| 対象フレームワーク | `net11.0-windows10.0.17763.0` |
| UI フレームワーク | Avalonia 12.1 以降 |
| 基底クラス | `Panel` |

## 2. CaptureSelectorControl

### 2.1 モード

| メンバー | 内容 |
| --- | --- |
| `Mode` | 動作モード（`CaptureSelectorMode`。 既定は `Crop`） |
| `CropView` | 内包する切り出しビュー（`EsUtil.Ui.AvaloniaUI.CropView.CropViewControl`） |
| `AreaSelector` | 現在のモードで使う領域選択コントロール（`EsUtil.Ui.AvaloniaUI.AreaSelector.AreaSelectorControl`） |

### 2.2 切り出しの API

| メンバー | 内容 |
| --- | --- |
| `Source` | 表示する画像（`Avalonia.Media.IImage?`） |
| `CurrentImage` | 表示中の画像（`EsReadOnlyBitmap?`） |
| `Appearance` | ズームビューの外観（`ZoomViewAppearance`） |
| `CenterAlign` | 画像の中央寄せ / 左上寄せ |
| `ZoomPercent` / `CanZoomIn` / `CanZoomOut` | 実効ズーム率（%）とズーム可否 |
| `ZoomIn()` / `ZoomOut()` / `ZoomFit()` | ズーム操作 |
| `BeginPan / PanTo / EndPan` | ドラッグのパン操作 |
| `ImageRectViewport()` | 画像の表示矩形（ビューポート座標） |
| `ClientToSource` / `SourceToClient` | ビューポート座標と対象座標の変換 |
| `Rects` | 外部提供矩形の一覧（`IReadOnlyList<OverlayRect>`） |
| `HighlightSourceRect` / `HighlightAppearance` | 切り出しの強調矩形と外観 |
| `SetSelectionOverlayVisible(bool)` | 切り出しの領域選択オーバーレイの表示と入力の可否の切替 |

### 2.3 キャプチャ選択の API

| メンバー | 内容 |
| --- | --- |
| `Options` | 領域選択の設定（`AreaSelectorOptions`） |
| `MarqueeAppearance` / `LoupeAppearance` | 選択矩形とルーペの外観 |
| `ShowOuterMask` | 暗転マスクを描くかどうか |
| `HighlightSourceRect` | ハイライト矩形（対象座標） |
| `HasSelection` / `SelectionSourceRect` | 選択の有無と選択矩形（対象座標） |
| `SetSelection` / `ClearSelection` | 選択矩形の設定とクリア |
| `SetCoordTransform` | 領域選択の座標変換ポートの設定（キャプチャ選択で使う） |
| `SetLoupeSource` / `SetLoupePosition` / `ClearLoupe` | ルーペの拡大元と中心の操作 |
| `SizeLabelOverrideProvider` / `SizeLabelDisplayScalingProvider` | サイズラベルの文言と表示スケーリングのプロバイダ |
| `OperationTextProvider` / `InfoTextProvider` | 操作ラベル・情報ラベルの文言プロバイダ |
| `ClientToSourceScaling` / `DisplayScaleScaling` / `LoupeClientToPixelScaling` | DPI スケーリングとルーペ描画倍率 |
| `Logger` / `LogPrefix` | ログの出力先と接頭辞 |

### 2.4 イベント

| イベント | 内容 |
| --- | --- |
| `ConfirmRequested` | 選択の確定要求（`EsUtil.Ui.AvaloniaUI.AreaSelector.SelectionConfirmedEventArgs`） |
| `CancelRequested` | 選択のキャンセル要求 |
| `LoupePositionMoved` | ルーペ中心の更新（`EsUtil.Ui.AvaloniaUI.AreaSelector.LoupePositionEventArgs`） |
| `LoupeRendered` | ルーペ描画完了（`EsUtil.Ui.AvaloniaUI.Loupe.LoupeRenderedEventArgs`） |
| `ZoomChanged` / `ViewportChanged` | ズーム率とビューポートの変化 |

## 3. 使用例

```csharp
using EsUtil.SaveEvidence.Parts.CaptureSelector.AvaloniaUI;

var selector = new CaptureSelectorControl { Mode = CaptureSelectorMode.Crop };
selector.Source = image;
selector.ZoomFit();
selector.ConfirmRequested += (_, e) => Console.WriteLine(e.SelectionSourceRect);
```
