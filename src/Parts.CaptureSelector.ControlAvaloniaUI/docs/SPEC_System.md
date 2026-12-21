# Parts.CaptureSelector.ControlAvaloniaUI システム仕様書

## 目次 <!-- omit from toc -->

- [1. 概要](#1-概要)
- [2. 技術スタック](#2-技術スタック)
- [3. アーキテクチャ](#3-アーキテクチャ)
- [4. コンポーネント](#4-コンポーネント)
- [5. 依存関係](#5-依存関係)
- [6. 例外処理ポリシー](#6-例外処理ポリシー)
- [7. 検証](#7-検証)

## 1. 概要

AvaloniaUI でキャプチャ（3 種別）と切り出しを 1 つの複合コントロールで扱う `CaptureSelectorControl` を提供するクラス ライブラリです。 4 値モードに応じて EsUtil の切り出しビューと領域選択コントロールを使い分け、SaveEvidence 固有の外部提供矩形と強調を重ねます。

## 2. 技術スタック

| 項目 | 内容 |
| --- | --- |
| ターゲット | `net11.0-windows10.0.17763.0` |
| 言語 | C# 14（`Nullable` 有効・`ImplicitUsings` 有効） |
| ルート名前空間 | `EsUtil.SaveEvidence.Parts.CaptureSelector.AvaloniaUI` |
| UI フレームワーク | Avalonia 12.1 以降 |
| テスト | uitests/（xUnit v3 + Microsoft Testing Platform） |

## 3. アーキテクチャ

```mermaid
flowchart TB
    CS["Parts.CaptureSelector.ControlAvaloniaUI"]
    SEL["Parts.CaptureSelector.Core"]
    PREV["Parts.CapturePreview.Core"]
    CROP["EsUtil.Ui.AvaloniaUI.CropView.CropViewControl"]
    AREA["EsUtil.Ui.AvaloniaUI.AreaSelector.AreaSelectorControl"]
    CS --> SEL
    CS --> PREV
    CS --> CROP
    CS --> AREA
```

`CaptureSelectorControl` は現在のモードの内包コントロール（`CropView` または `AreaSelector`）へパススルー メンバーを委譲します。 切り出しの座標変換は `CropView` が自動で組み立て、キャプチャ選択の座標変換は `AreaSelector` へ `SetCoordTransform` で与えます。

## 4. コンポーネント

| コンポーネント | 内容 |
| --- | --- |
| `CaptureSelectorControl` | 公開複合コントロール（モード切替・委譲・イベント中継） |
| `OverlayRectContextRenderer`（内部） | ルーペの描画コンテキストへ外部提供矩形を描く層 |
| `SurroundPainter`（内部） | 画像の周囲（影）を画像より奥へ描く層 |

## 5. 依存関係

- `Parts.CaptureSelector.Core`（4 値モードと写像）
- `Parts.CapturePreview.Core`（外部提供矩形・外観の既定・ログ定義）
- `EsUtil.Platform.Core` / `EsUtil.Feature.AreaSelector.Core` / `EsUtil.Feature.CropView.Core` / `EsUtil.Feature.Loupe.Core` / `EsUtil.Feature.Marquee.Core` / `EsUtil.Feature.ZoomView.Core`
- `EsUtil.Ui.AvaloniaUI.AreaSelector.AreaSelectorControl` / `EsUtil.Ui.AvaloniaUI.CropView.CropViewControl` / `EsUtil.Ui.AvaloniaUI.ZoomView.ZoomViewControl` / `EsUtil.Ui.AvaloniaUI.Loupe` / `EsUtil.Ui.AvaloniaUI.Marquee` / `EsUtil.Ui.AvaloniaUI.Interop`

依存は一方向です。 許可範囲の規則は [`.github/依存関係.md`](../../../.github/依存関係.md) を参照してください。

## 6. 例外処理ポリシー

- 内包コントロールの公開操作は EsUtil のコントロールが例外の捕捉と記録を担います。
- 本コントロールは委譲とイベントの中継だけを行い、例外を握りつぶしません。

## 7. 検証

`src/Parts.CaptureSelector.ControlAvaloniaUI/uitests/Parts.CaptureSelector.ControlAvaloniaUI.UiTests.csproj` が状態・委譲・座標変換・外部提供矩形・強調・ログの検証を行います。 検証はリポジトリの `verify.ps1` で実行します。
