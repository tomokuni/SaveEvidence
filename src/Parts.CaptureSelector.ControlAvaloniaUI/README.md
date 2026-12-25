# Parts.CaptureSelector.ControlAvaloniaUI

## 目次 <!-- omit from toc -->

- [1. 概要](#1-概要)
- [2. 機能一覧](#2-機能一覧)
- [3. 使い方](#3-使い方)
- [4. ドキュメント](#4-ドキュメント)
- [5. テスト](#5-テスト)
- [6. ライセンス](#6-ライセンス)

## 1. 概要

SaveEvidence のキャプチャと切り出しを 1 つのモードで切り替える複合コントロール `CaptureSelectorControl`（AvaloniaUI 実装）を提供するライブラリです。 4 値モード（`CaptureSelectorMode`）に応じて、EsUtil の切り出しビュー（`EsUtil.Ui.AvaloniaUI.CropView.CropViewControl`）と領域選択コントロール（`EsUtil.Ui.AvaloniaUI.AreaSelector.AreaSelectorControl`）を使い分けます。

SaveEvidence 固有の付加物（外部提供矩形 `Rects`・切り出しの強調 `HighlightSourceRect`・画像の周囲の影）も本コントロールが重ねて描画します。
撮影セッションの Facade（`CaptureSessionControl`）、透過ウィンドウ（`CaptureOverlayWindow`）、切り出しセッション（`CropSession`）も同じプロジェクトへ置き、撮影専用の旧 UI プロジェクトは保持しません。

## 2. 機能一覧

- **4 値モード**（`Mode`）: `Crop`（切り出し）/ `AreaSelect`（範囲選択）/ `ScreenSelect` / `WindowSelect`（ハイライト表示）
- **切り出し**: 画像表示・ズーム・パン・Fit・切り出しの領域選択・ルーペ・外部提供矩形・強調・周囲描画
- **キャプチャ選択**: 領域選択コントロールの動作モードを切り替え、ハイライト矩形・サイズラベルの表示スケーリング・文言プロバイダを渡す
- **EsUtil との連携**: 切り出しの座標変換は EsUtil の切り出しビューが自動で組み立てる。 キャプチャ選択の座標変換は `SetCoordTransform` で与える
- **設定の写像**: `CaptureSettings` から `AreaSelectorOptions` への変換は `Parts.CapturePreview.Core` の `AreaSelectorOptionsMapper` を使う

## 3. 使い方

プロジェクト参照:

```xml
<ProjectReference Include="..\Parts.CaptureSelector.ControlAvaloniaUI\src\Parts.CaptureSelector.ControlAvaloniaUI.csproj" />
```

切り出し（プレビュー）での使用例:

```csharp
using EsUtil.SaveEvidence.Parts.CaptureSelector.AvaloniaUI;

var selector = new CaptureSelectorControl
{
    Mode = CaptureSelectorMode.Crop,
    Logger = logger,
};
selector.Source = previewImage;
selector.SetSelectionEnabled(true);
var cropRect = await captureSession.StartCropAsync(selector, hostWindow);
```

キャプチャ選択（オーバーレイ）での使用例:

```csharp
var selector = new CaptureSelectorControl
{
    Mode = CaptureSelectorModes.FromCaptureType(captureType),
    Options = settings.ToAreaSelectorOptions(),
};
selector.SetCoordTransform(port);
var result = selector.Mode;
```

## 4. ドキュメント

- [docs/SPEC_API.md](docs/SPEC_API.md) — 公開 API のリファレンス
- [docs/SPEC_System.md](docs/SPEC_System.md) — 設計・依存・検証方針

## 5. テスト

`src/Parts.CaptureSelector.ControlAvaloniaUI/uitests/Parts.CaptureSelector.ControlAvaloniaUI.UiTests.csproj` で `CaptureSelectorControl` と `CaptureSessionControl` の状態・座標変換・外部提供矩形・ルーペ・移動とキャプチャの検証を行います。

## 6. ライセンス

MIT License（[LICENSE](LICENSE)）。
