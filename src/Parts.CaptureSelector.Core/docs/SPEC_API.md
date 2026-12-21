# Parts.CaptureSelector.Core API リファレンス

## 目次 <!-- omit from toc -->

- [1. 文書概要](#1-文書概要)
- [2. 公開API](#2-公開api)
  - [2.1 CaptureSelectorMode](#21-captureselectormode)
  - [2.2 CaptureSelectorModes](#22-captureselectormodes)
- [3. 使用例](#3-使用例)

## 1. 文書概要

| 項目 | 内容 |
| --- | --- |
| 対象 | `CaptureSelectorMode` / `CaptureSelectorModes` |
| プロジェクト | `src/Parts.CaptureSelector.Core/src/Parts.CaptureSelector.Core.csproj` |
| 名前空間 | `EsUtil.SaveEvidence.Parts.CaptureSelector.Core` |
| 対象フレームワーク | `net11.0-windows10.0.17763.0` |

## 2. 公開API

### 2.1 CaptureSelectorMode

キャプチャと切り出しの 4 値モードを表す列挙型です。

| 値 | 内容 |
| --- | --- |
| `Crop` | プレビュー内の切り出し |
| `AreaSelect` | 範囲選択（ドラッグによる矩形選択 + ルーペ） |
| `ScreenSelect` | スクリーン選択（カーソル下のモニターのハイライト表示） |
| `WindowSelect` | ウィンドウ選択（カーソル下のウィンドウのハイライト表示） |

### 2.2 CaptureSelectorModes

キャプチャ種別・4 値モード・EsUtil の領域選択の動作モードの対応を提供する静的クラスです。

| メソッド | シグネチャ | 内容 |
| --- | --- | --- |
| `FromCaptureType` | `CaptureSelectorMode FromCaptureType(CaptureType captureType)` | キャプチャ種別から 4 値モードを取得する。 未定義の種別は `AreaSelect` として扱う |
| `ToCaptureType` | `CaptureType? ToCaptureType(CaptureSelectorMode mode)` | 4 値モードからキャプチャ種別を取得する。 切り出しは `null` を返す |
| `ToAreaSelectorMode` | `AreaSelectorMode ToAreaSelectorMode(CaptureSelectorMode mode)` | 切り出し・範囲選択は `Select`、スクリーン選択・ウィンドウ選択は `Highlight` を返す |
| `IsHighlighted` | `bool IsHighlighted(CaptureSelectorMode mode)` | スクリーン選択・ウィンドウ選択の場合は true |
| `IsCrop` | `bool IsCrop(CaptureSelectorMode mode)` | 切り出しの場合は true |

## 3. 使用例

```csharp
using EsUtil.Feature.AreaSelector;
using EsUtil.Platform.Core.Capture;
using EsUtil.SaveEvidence.Parts.CaptureSelector.Core;

var mode = CaptureSelectorModes.FromCaptureType(CaptureType.WindowSelect);
var selectorMode = CaptureSelectorModes.ToAreaSelectorMode(mode);
```
