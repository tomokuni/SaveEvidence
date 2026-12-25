# Parts.CaptureSelector.ControlWinForms システム仕様書

## 目次 <!-- omit from toc -->

- [1. 概要](#1-概要)
- [2. 技術スタック](#2-技術スタック)
- [3. アーキテクチャ](#3-アーキテクチャ)
- [4. コンポーネント](#4-コンポーネント)
- [5. 依存関係](#5-依存関係)
- [6. 例外処理ポリシー](#6-例外処理ポリシー)
- [7. 検証](#7-検証)

## 1. 概要

WinForms でキャプチャ（3 種別）と切り出しを 1 つの複合コントロールで扱う `CaptureSelectorControl` を提供するクラス ライブラリです。 4 値モードに応じて EsUtil の切り出しビューと領域選択コントロールを使い分け、SaveEvidence 固有の外部提供矩形と強調を重ねます。

## 2. 技術スタック

| 項目 | 内容 |
| --- | --- |
| ターゲット | `net11.0-windows10.0.17763.0` |
| 言語 | C# 14（`Nullable` 有効・`ImplicitUsings` 有効） |
| ルート名前空間 | `EsUtil.SaveEvidence.Parts.CaptureSelector.WinForms` |
| UI フレームワーク | Windows Forms |
| テスト | uitests/（xUnit v3 + Microsoft Testing Platform） |

## 3. アーキテクチャ

```mermaid
flowchart TB
    CS["Parts.CaptureSelector.ControlWinForms"]
    SEL["Parts.CaptureSelector.Core"]
    PREV["Parts.CapturePreview.Core"]
    CROP["EsUtil.Ui.WinForms.CropView.CropViewControl"]
    AREA["EsUtil.Ui.WinForms.AreaSelector.AreaSelectorControl"]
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
| `RectOverlayCanvas` / `RectOverlayGraphicsRenderer` / `OverlayHitTest`（内部） | 外部提供矩形の描画層と入力の透過の規則 |

## 5. 依存関係

- `Parts.CaptureSelector.Core`（4 値モードと写像）
- `Parts.CapturePreview.Core`（外部提供矩形・外観の既定・ログ定義）
- `EsUtil.Platform.Core` / `EsUtil.Feature.AreaSelector.Core` / `EsUtil.Feature.CropView.Core` / `EsUtil.Feature.Loupe.Core` / `EsUtil.Feature.Marquee.Core` / `EsUtil.Feature.ZoomView.Core`
- `EsUtil.Ui.WinForms.AreaSelector.AreaSelectorControl` / `EsUtil.Ui.WinForms.CropView.CropViewControl` / `EsUtil.Ui.WinForms.ZoomView.ZoomViewControl` / `EsUtil.Ui.WinForms.Loupe` / `EsUtil.Ui.WinForms.Marquee` / `EsUtil.Ui.WinForms.Interop`

依存は一方向です。 許可範囲の規則は [`.github/依存関係.md`](../../../.github/依存関係.md) を参照してください。

## 6. 例外処理ポリシー

- 内包コントロールの公開操作は EsUtil のコントロールが例外の捕捉と記録を担います。
- 本コントロールは委譲とイベントの中継だけを行い、例外を握りつぶしません。

## 7. 検証

`src/Parts.CaptureSelector.ControlWinForms/uitests/Parts.CaptureSelector.ControlWinForms.UiTests.csproj` が状態・委譲・座標変換・外部提供矩形・強調・ログの検証を行います。 検証はリポジトリの `verify.ps1` で実行します。
