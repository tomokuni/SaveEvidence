# Parts.CaptureSelector.Core

## 目次 <!-- omit from toc -->

- [1. 概要](#1-概要)
- [2. 機能一覧](#2-機能一覧)
- [3. 依存関係](#3-依存関係)
- [4. 使い方](#4-使い方)
- [5. ドキュメント](#5-ドキュメント)
- [6. テスト](#6-テスト)
- [7. ライセンス](#7-ライセンス)

## 1. 概要

キャプチャと切り出しを扱う 4 値モードの複合コントロール（`CaptureSelectorControl`）が共有する UI 非依存の規則を提供するライブラリです。 モードの列挙型（`CaptureSelectorMode`）と、キャプチャ種別・EsUtil の領域選択の動作モードとの対応（`CaptureSelectorModes`）を単一所有します。

4 つの UI 版（AvaloniaUI / MewUI / WinForms / WinUI3）の `Parts.CaptureSelector.Control<UI>` と、ラベル文言を扱う `Parts.CapturePreview.Core` が同じ写像を使うため、UI ごとにモードの解釈がずれる余地がありません。

## 2. 機能一覧

- **4 値モード**（`CaptureSelectorMode`）: `Crop`（切り出し）/ `AreaSelect`（範囲選択）/ `ScreenSelect`（スクリーン選択）/ `WindowSelect`（ウィンドウ選択）
- **キャプチャ種別との対応**（`CaptureSelectorModes.FromCaptureType` / `ToCaptureType`）: `CaptureType` の 3 種別を写像し、切り出しは `null` を返す
- **領域選択の動作モードとの対応**（`CaptureSelectorModes.ToAreaSelectorMode`）: 切り出し・範囲選択は `AreaSelectorMode.Select`、スクリーン選択・ウィンドウ選択は `AreaSelectorMode.Highlight`
- **判定**（`CaptureSelectorModes.IsHighlighted` / `IsCrop`）: ハイライト型と切り出しの判定

## 3. 依存関係

```text
Parts.CaptureSelector.Core
    ├── EsUtil.Platform.Core（EsUtil.Platform.Core.Capture.CaptureType）
    └── EsUtil.Feature.AreaSelector.Core（EsUtil.Feature.AreaSelector.AreaSelectorMode）
```

依存は一方向です（UI プロジェクトと `Parts.CapturePreview.Core` から本プロジェクトを参照し、逆は参照しません）。

## 4. 使い方

```csharp
using EsUtil.Feature.AreaSelector;
using EsUtil.Platform.Core.Capture;
using EsUtil.SaveEvidence.Parts.CaptureSelector.Core;

var mode = CaptureSelectorModes.FromCaptureType(CaptureType.AreaSelect);
var areaMode = CaptureSelectorModes.ToAreaSelectorMode(mode);
```

## 5. ドキュメント

- [docs/SPEC_API.md](docs/SPEC_API.md) — 公開 API のリファレンス
- [docs/SPEC_System.md](docs/SPEC_System.md) — 設計・依存・検証方針

## 6. テスト

`src/Parts.CaptureSelector.Core/tests/Parts.CaptureSelector.Core.Tests.csproj` で `CaptureSelectorModes` の写像と判定を検証します。

## 7. ライセンス

MIT License（[LICENSE](LICENSE)）。
