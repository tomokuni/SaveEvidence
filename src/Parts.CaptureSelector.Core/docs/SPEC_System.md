# Parts.CaptureSelector.Core システム仕様書

## 目次 <!-- omit from toc -->

- [1. 概要](#1-概要)
- [2. 技術スタック](#2-技術スタック)
- [3. アーキテクチャ](#3-アーキテクチャ)
- [4. コンポーネント](#4-コンポーネント)
- [5. 依存関係](#5-依存関係)
- [6. 例外処理ポリシー](#6-例外処理ポリシー)
- [7. 検証](#7-検証)

## 1. 概要

キャプチャと切り出しを扱う 4 値モード（`CaptureSelectorMode`）と、キャプチャ種別・EsUtil の領域選択の動作モードとの対応を提供する UI 非依存ライブラリです。 4 つの UI 版の複合コントロールと、ラベル文言を扱う `Parts.CapturePreview.Core` が同じ写像を使います。

## 2. 技術スタック

| 項目 | 内容 |
| --- | --- |
| ターゲット | `net11.0-windows10.0.17763.0` |
| 言語 | C# 14（`Nullable` 有効・`ImplicitUsings` 有効） |
| ルート名前空間 | `EsUtil.SaveEvidence.Parts.CaptureSelector.Core` |
| テスト | xUnit v3 の 4 系 / Microsoft Testing Platform |

## 3. アーキテクチャ

```mermaid
flowchart TB
    UI["Parts.CaptureSelector.Control<UI> / Parts.CapturePreview.Core"]
    CORE["Parts.CaptureSelector.Core"]
    AS["EsUtil.Feature.AreaSelector.Core"]
    PC["EsUtil.Platform.Core"]
    UI --> CORE
    CORE --> AS
    CORE --> PC
```

本プロジェクトは UI フレームワークの型を参照しません。 列挙型と純粋関数だけを持ち、モードごとの分岐は UI 層ではなく `CaptureSelectorModes` の写像結果を割り当てるだけにします。

## 4. コンポーネント

| コンポーネント | 内容 |
| --- | --- |
| `CaptureSelectorMode` | 4 値モード（`Crop` / `AreaSelect` / `ScreenSelect` / `WindowSelect`） |
| `CaptureSelectorModes` | キャプチャ種別・4 値モード・EsUtil の領域選択の動作モードの対応と判定 |

## 5. 依存関係

- `EsUtil.Platform.Core`（`CaptureType`）
- `EsUtil.Feature.AreaSelector.Core`（`AreaSelectorMode`）

依存は一方向です。 依存の許可範囲は [`.github/依存関係.md`](../../../.github/依存関係.md) を参照してください。

## 6. 例外処理ポリシー

- 引数を持たない純粋な写像だけを提供し、例外を送出しません。
- 未定義のキャプチャ種別は範囲選択として扱います。

## 7. 検証

`src/Parts.CaptureSelector.Core/tests/Parts.CaptureSelector.Core.Tests.csproj` が写像と判定を検証します。 検証はリポジトリの `verify.ps1` で実行します。
