# Parts.CapturePreview.ControlMewUI システム仕様書

> **移設済み**: 領域選択の複合コントロール `CaptureSelectorControl` とそのイベント引数・描画補助は EsUtil の `EsUtil.Ui.MewUI.AreaSelector`（コアは `EsUtil.Feature.AreaSelector.Core`）が提供します。 本アセンブリは内包して使用するだけです。

## 目次 <!-- omit from toc -->

- [1. 概要](#1-概要)
- [2. 技術スタック](#2-技術スタック)
- [3. アーキテクチャ](#3-アーキテクチャ)
  - [3.1 レイヤー構造](#31-レイヤー構造)
  - [3.2 コンポーネントの構成](#32-コンポーネントの構成)
  - [3.3 クラス図](#33-クラス図)
- [4. 例外処理ポリシー](#4-例外処理ポリシー)
- [5. 依存関係](#5-依存関係)
- [6. 撮影の処理フロー](#6-撮影の処理フロー)
- [7. 設計判断](#7-設計判断)
- [8. 実測で判明した制約](#8-実測で判明した制約)
- [9. 検証](#9-検証)

## 1. 概要

MewUI 版の撮影セッション（画面キャプチャのオーバーレイ）を提供します。 共通規則は `Parts.CapturePreview.Core` が単一所有し、本プロジェクトは MewUI の描画・入力・ウィンドウ操作を担います。

## 2. 技術スタック

| 項目 | 内容 |
| --- | --- |
| 言語 / フレームワーク | C# 14 / .NET 11（`net11.0-windows10.0.17763.0`） |
| UI | Aprillz.MewUI（バージョン固定。 0.x で API が安定化中のため） |
| 描画 | SkiaSharp（`SkiaCanvasView` へ直接描画）+ Direct2D ブリッジ |
| テスト | xUnit v3 の 4 系 / Microsoft Testing Platform / 実機検証。 画面を伴うセッションは実機検証で確認し、共通規則は `Parts.CapturePreview.Core` の単体テストで検証する。 収録する複合コントロール（切り出しビュー・領域選択）は本プロジェクトのテストで検証する |

## 3. アーキテクチャ

### 3.1 レイヤー構造

```text
上位アプリ（ホスト）
        │ 参照
        ▼
Parts.CapturePreview.ControlMewUI（本プロジェクト。オーバーレイ・複合コントロール・入力・描画）
        │ 参照
        ▼
Parts.CapturePreview.Core（共通規則: 切り出し矩形・設定・状態・退避手順・複合コントロールのモード・切り出しビューの画像ビューポートの状態と判断）
        │ 参照
        ▼
EsUtil.Platform.Core（Es* 型 / サービス抽象）
```

本プロジェクトは **上位アプリのコア（`EsUtil.SaveEvidence`）を参照しません**（参照するとアプリのコアへ依存し、ライブラリとして成立しないため）。

### 3.2 コンポーネントの構成

```text
┌────────────────────────────────────────────────────────┐
│ CaptureSessionControl（Facade。公開 API はここだけ）     │
│  StartCaptureAsync(owner, type) / StartCropAsync(...)   │
│  ResolveCropAction / Confirm / Cancel / Dispose         │
│    ├─ CaptureSessionSlot（排他。撮影と切り出しで 1 つまで）│
│    └─ 撮影サービス（WinCaptureService 等）の生成と保持    │
└────────────────────────────────────────────────────────┘
┌────────────────────────────────────────────────────────┐
│ CaptureOverlay（撮影セッション。internal）               │
│  RunAsync(owner, services)                              │
│    ├─ CaptureOwnerScope.Enter(...)   … 除外 + 退避      │
│    ├─ ICaptureService.CaptureVirtualScreen … 全モニター │
│    ├─ SkiaImageView（撮影画像の描画。EsUtil.Ui.MewUI.Interop）    │
│    ├─ CaptureSessionState（再入禁止・単一完了）           │
│    ├─ onCaptured（完了の通知。オーナー再表示より前）      │
│    └─ CropClipMath（切り出し矩形の解決と切り出し）      │
└────────────────────────────────────────────────────────┘
┌────────────────────────────────────────────────────────┐
│ CropSession（切り出しセッション。internal）              │
│  RunAsync(image) / Cancel / Confirm / ApplySettings      │
│  ├─ CaptureSelectorControl（ズームビュー + 領域選択 + 矩形）     │
│  ├─ CaptureCompletion（結果の単一確定）                  │
│  ├─ CaptureSessionState（再入禁止・単一完了）             │
│  ├─ CropBoundsMath / CropLabelTexts（切り出しの規則）     │
│  └─ 切り出し結果（コア型）をタスクで返す（適用はホスト）  │
└────────────────────────────────────────────────────────┘
┌────────────────────────────────────────────────────────┐
│ 収録する複合コントロール（公開。独立しても利用できる）      │
│  ├─ CaptureSelectorControl（ZoomViewControl + 領域選択 + 矩形）  │
└────────────────────────────────────────────────────────┘
┌────────────────────────────────────────────────────────┐
│ 切り出しビューが内包する画像ビューポート（内部部品）        │
│  └─ ZoomViewControl（拡大・パン・Fit。Skia キャンバスへ描画）│
│       └─ ZoomViewSession（状態と判断。EsUtil.Feature.ZoomView.Core）│
└────────────────────────────────────────────────────────┘
```

### 3.3 クラス図

```mermaid
classDiagram
    class CaptureSessionControl {
        +StartCaptureAsync(Window, CaptureType) Task~CaptureResult?~
        +StartCropAsync(CaptureSelectorControl, Window) Task~EsRectInt?~
        +ResolveCropAction() CropSessionAction
        +Confirm()
        +Cancel()
        +Dispose()
        +AppearanceSettings CaptureSettings
    }
    class CaptureOverlay {
        +RunAsync(Window, CaptureOverlayServices) Task~CaptureResult?~
    }
    class CropSession {
        +bool HasSelection
        +RunAsync(EsReadOnlyBitmap) Task~EsRectInt?~
        +Confirm()
        +Cancel()
        +NotifyViewportChanged()
        +ApplySettings(CaptureSettings)
    }
    class CaptureOwnerScope {
        +Enter(IWindowService, EsPlatformHandle, ICaptureOwnerWindow, bool) CaptureOwnerScope
        +Dispose()
    }
    class CaptureSessionState {
        +bool IsRunning
        +TryBegin() bool
        +TryComplete() bool
        +End()
    }
    class CaptureCompletion~TResult~ {
        +Task~TResult~ Task
        +TrySetResult(TResult) bool
    }
    class SkiaImageView {
        +EsReadOnlyBitmap? Source
    }
    class CaptureSelectorControl {
        +EsReadOnlyBitmap? Source
        +IReadOnlyList~OverlayRect~ Rects
        +CaptureSelectorMode SelectionMode
        +AreaSelectorOptions AreaSelectorOptions
        +bool HasSelection
        +EsRect SelectionSourceRect
        +ZoomViewAppearance Appearance
        +double ZoomPercent
        +ZoomIn() / ZoomOut() / ZoomFit()
        +SetSelectionOverlayVisible(bool)
        +SetCoordTransform(ICoordTransform?)
        +ClientToSource(EsPoint) EsPoint
        +SourceToClient(EsPoint) EsPoint
    }
    class ZoomViewControl {
        <<CaptureSelectorControl が内包する画像ビューポート>>
        +EsReadOnlyBitmap? Source
        +ZoomViewAppearance Appearance
        +double ZoomPercent
        +bool IsFit
        +ZoomIn() / ZoomOut() / ZoomFit()
        +ClientToDisplayedSource(EsPoint) EsPoint
    }
    class CaptureSelectorControl {
        +CaptureSelectorMode Mode
        +AreaSelectorOptions Options
        +MarqueeAppearance MarqueeAppearance
        +LoupeAppearance LoupeAppearance
        +bool HasSelection
        +EsRect SelectionSourceRect
        +EsPoint? LoupeCenterPoint
        +SetSelection(EsRect)
        +ClearSelection()
        +SetCoordTransform(ICoordTransform?)
        +RequestConfirm() / RequestCancel()
        +NotifyViewportChanged()
    }
    CaptureSessionControl *-- CaptureOverlay : 1 セッション = 1 インスタンス
    CaptureSessionControl *-- CropSession : 1 セッション = 1 インスタンス
    CaptureSessionControl ..> CaptureSelectorControl : 切り出しの対象として受け取る
    CaptureSessionControl ..> CaptureOverlayServices : サービスの生成と受け渡し（internal）
    CaptureSelectorControl *-- ZoomViewControl : 画像ビューポートを内包（ズーム操作・座標変換を委譲）
    CaptureSelectorControl *-- CaptureSelectorControl : 領域選択を内包（切り出しセッションが可視化する）
    CaptureOverlay ..> CaptureOwnerScope : 退避を委譲
    CaptureOverlay *-- CaptureSessionState
    CaptureOverlay *-- CaptureCompletion~TResult~
    CaptureOverlay *-- SkiaImageView
    CaptureOverlay ..> CaptureSelectorControl : オーバーレイとして配置
    CropSession ..> CaptureSelectorControl : 表示中の画像の領域選択を操作
    CropSession *-- CaptureCompletion~TResult~
    CropSession *-- CaptureSessionState
```

## 4. 例外処理ポリシー

本プロジェクト固有の状況はありません（`catch` も `throw` も持たず、呼び出したコア・プラットフォーム層の例外をそのまま伝播します）。 共通方針は [例外処理規約.md](../../../.github/例外処理規約.md) §1・§2 に従います。

## 5. 依存関係

| 種別 | 依存先 |
| --- | --- |
| プロジェクト | `Parts.CapturePreview.Core` / `EsUtil.Feature.ZoomView.Core` / `EsUtil.Ui.MewUI.ZoomView` / `EsUtil.Ui.MewUI.Interop` / `EsUtil.Platform.Core` / `EsUtil.Ui.MewUI.Marquee` / `EsUtil.Ui.MewUI.Loupe` |
| パッケージ | `Aprillz.MewUI.*`（バージョン固定） |

- **上位（アプリのコア・アプリ）を参照しません**（参照するとライブラリとして成立しないため）。
- 参照の許可範囲は [依存関係.md](../../../.github/依存関係.md) が所有し、ビルドの `DEP0004`〜`DEP0007` が強制します。

## 6. 撮影の処理フロー

```mermaid
sequenceDiagram
    participant App as 上位アプリ
    participant OW as CaptureOverlay
    participant OS as オーナーウィンドウ
    participant CS as ICaptureService
    participant UI as CaptureSelectorControl

    App->>OW: StartCaptureAsync(owner, type)
    OW->>OW: CaptureSessionSlot.TryBeginCapture（排他の受付。 Facade が行う）
    OW->>OS: キャプチャ除外 + 画面外へ退避（CaptureOwnerScope）
    OW->>CS: CaptureVirtualScreen（全モニター）
    CS-->>OW: EsBitmap / null
    OW->>UI: 仮想スクリーンの画像を敷き、**画面外**に置いてウィンドウを表示
    OW->>OW: 画面外で 2 フレーム描き、画像の合成を待つ
    OW->>OW: 大きさを変えずに物理ピクセルで画面内へ移す（SetBounds）
    OW->>OW: 画面内での 1 フレーム後にオーナーを退避
    App->>OW: Enter / 左クリック（確定）
    OW->>OW: CropClipMath.ToScreenRect（画像ローカル → 画面物理）
    OW->>OW: CropClipMath.ResolveCaptureRect（クランプ + 区間の流儀）
    OW->>OW: CropClipMath.Extract（画像からの切り出し）
    OW->>App: onCaptured（CaptureCompleted。 画像変更は再表示より前）
    OW-->>App: CaptureResult（画像と領域）
    OW->>OS: 配置を復帰 + 除外を解除
```

## 7. 設計判断

- **共通規則は Core へ集約**: 切り出し矩形（`CropClipMath.ResolveCaptureRect`。 種別ごとの閉区間の `+1` と画像内へのクランプ、整数の選択矩形向けの入口を含む。 **座標空間は画面物理に統一**: 選択矩形が画像ローカル座標の場合は `ToScreenRect` で戻してから渡す）・画像の共有値（`ImageSize` / `ImageBounds`）・設定（`CaptureSettings`）・セッション状態（`CaptureSessionState`）・オーナー退避（`CaptureOwnerScope`）・種別の性質（`CaptureTypeTraits`）・ハイライトの状態（`CaptureHighlightSession`。 対象変換・未検出の正規化・表示名の変化・診断ログ）・**クリック確定の固定（`CaptureClickSelection`。 押下で固定・解放で確定・退化した検出は固定しない）**・キー操作（`CaptureKeyActions`。 確定対象が無い場合の Enter は何もしない）・サイズラベルの表示倍率（`MonitorScalingMath`。 原点の加算・中心判定・倍率未確定の除外を含む）・切り出し（`CropClipMath`）・ログ定義（`CapturePreviewLogMessage`。 切り出しの終了は `LogCropFinished` が退化した選択をキャンセルとして記録する）は `Parts.CapturePreview.Core` が単一所有する。 本プロジェクトは MewUI の描画・入力だけを担う（Avalonia 版と同じ分担）。
- **アプリの型を参照しない**: 設定は `CaptureSettings`、切り出しの結果はコア型（`EsRectInt`）のタスクと公開イベント（`CaptureCompleted`）でホストへ渡す。 Undo 退避・画像差し替え・未保存化といったアプリのドメイン操作はホスト側に残す。 ログは注入された `ILogger` へ出力し、ログ基盤はホストが所有する。
- **設定は Facade が単一所有する**: 設定（`AppearanceSettings`）は撮影と切り出しで同じ値を使う（撮影セッションへ設定を別途渡すと、ホストが同じ変換を 2 回呼び、2 つの値が食い違う余地ができる）。 部分更新・検証・同値スキップ・適用ログはコア（`CaptureSettingsMerge.Apply`）が単一所有し、実行中の切り出しセッションへは `CropSession.ApplySettings` で即時反映する（ページは 1 度だけ生成されるため、購読しないと設定画面での変更が届かない）。
- **記録する診断情報は Avalonia 版と同一の集合にする**: 撮影の開始（`LogCaptureStart`）・撮影範囲の原点とサイズ（`LogVirtualScreen`）・確定要求（`LogConfirmRequested`）・キャンセル要求（`LogCancelRequested`）・セッションの終了（`LogCaptureFinished`。 確定は 2 件 / キャンセルは 1 件）を、Avalonia 版と同じ順序で出力する（片方の UI だけが出す情報を作ると、同じ操作のログを比較できない）。
- **オーナーの退避は位置の変更で行う**: 非表示（`Hide`）は復帰時にウィンドウが再作成され「一瞬表示 → 非表示 → 再表示」のちらつきが出る。 位置の変更（画面外配置）とキャプチャ除外の併用にする（Avalonia 版と同じ）。
- **オーバーレイは画面外で合成してから画面内へ出す**: ウィンドウは表示時に背景色で塗られるため、画面内で表示すると画像が合成されるまでの 1〜2 フレームが下地の面として見える。 画面外に置いて 2 フレーム描き、**大きさを変えずに位置だけ**画面内へ移す（サイズを変えると再レイアウトが走り、その瞬間に下地が 1 フレーム見える）。 背景色は撮影画像の平均色にして、万一先に見えても差を目立たなくする。
- **ハイライトは表示の前に確定する**: ハイライトはポインタ移動でしか更新しないため、そのまま表示すると**全面がマスクされた状態**で 1 フレーム出て、最初の移動でカーソル下のモニター・ウィンドウのマスクが解除される（「一度マスクされた後に明るくなる」= ちらつき。 実測 2026-11-13）。 画面外・透明の間に `ICursorService` でカーソル位置を取り、ハイライト型（スクリーン選択 / ウィンドウ選択）だけ先に反映する（範囲選択はドラッグで矩形を作るため対象外）。
- **配置は物理ピクセルで指定する**: 全モニターを跨ぐウィンドウは論理座標（DIP）の配置が OS により作業領域内へ補正される。 `IWindowService.SetBounds`（`SetWindowPos`）で物理ピクセル指定にする。
- **切り出し中のホイールは切り出しビューが転送する**: 選択オーバーレイは切り出し中にプレビューを覆って入力を占有するため、ホイールはオーバーレイだけが受け取る。 `CaptureSelectorControl` が受け取って内包するビューポート（`PanByWheel` / `ZoomByWheel`）へ転送する（換算とズーム率の決定はビューポートが単一所有する。 ホストは配線しない）。
- **切り出しの座標変換はビューポートへ委譲する**: ローカル DIP ⇔ 画像ピクセルの変換（画像矩形・実効倍率・Fit / 中央寄せの原点補正）は `CaptureSelectorControl.ClientToSource` / `SourceToClient` が単一所有する。 `CropSession` は式を持たず、ズーム・パンのたびにポートを作り直すだけにする（撮影の `CaptureOverlay` は単一モニタ全体を敷くため倍率のみを使う）。
- **排他は Facade がコアのスロットで行う**: 撮影と切り出しは同時に 1 つだけ実行できる（規則は `CaptureSessionSlot` が単一所有する）。 UI ごとにフィールドの null 判定を書くと片方だけ漏れるため、本プロジェクトは Facade（`CaptureSessionControl`）が唯一の適用者になる（Avalonia 版と同じ）。
- **1 セッション = 1 インスタンス**: 撮影（`CaptureOverlay`）も切り出し（`CropSession`）もセッションごとに生成・破棄する。 切り出しは `CaptureSelectorControl` へ領域選択を可視化して操作し、終了時に非表示へ戻す（アプリはオーバーレイを事前に配置せず、表示ツリーの追加・取り外しも行わない）。 終了時はホストウィンドウと `CaptureSelectorControl` への購読を解除する（残すとセッション数だけ呼び出しが増え、終了したセッションを参照し続ける）。
- **外観は設定に従う（固定値を持たない）**: 切り出し（`CropSession`）の枠線・ハンドル・十字マーカー・座標ラベルは `CaptureSettings` から反映する（撮影の `CaptureOverlay` と Avalonia 版の `CropSession` に同じ対応）。 寸法・表示可否はコアの設定値（`AreaSelectorOptionsMapper`）が、描画にだけ必要な外観は UI 間で共有する `Parts.CapturePreview.Core` の `CapturePaintMapper`（`MarqueeAppearance` / `LoupeAppearance`）が写像する。 ただし、切り出しのルーペ・ラベルはプレビューの表示倍率（`CaptureSelectorControl` が所有）に従うため、`LoupeClientToPixelScaling` / `DisplayScaleScaling` は与えない。 UI ごとに白枠 2 DIP 等の固定値を持つと、設定を変えても反映されず UI 間で見た目がずれる。
- **ちらつき対策の待機量は本 UI の実測値**: 画面外で待つフレーム数（`FramesBeforePlace`）・画面内へ移してからオーナーを退避するまでのフレーム数（`FramesBeforeHideOwner`）・オーナーの再描画待ち（`OwnerPaintFrames`）は実測に基づく MewUI 固有の実装値である（外観の設定値ではない）。 画面外へ退避する座標は全 UI 共通のためコア（`CaptureTiming`）が単一所有する。 **画面内へ移す前のフレーム待ちの上限は短くする**（`s_revealFrameTimeout` = 60 ms）: 画面外では合成が走らないことがあり、その場合は待っても画像は描かれないまま「アプリが消えてから暗転が掛かるまで」の間だけが伸び、ちらつきとして見える。
- **選択の破棄は画像の差し替え時だけ行う**: ズーム・パンでは対象座標（元画像ピクセル）が変わらないため、選択矩形は維持する（座標変換ポートの更新のみ）。 画像の差し替えでは座標系が変わるため選択を破棄する。
- **複合コントロールも同じアセンブリに収録する**: セッション（Facade）・切り出しビュー（`CaptureSelectorControl`）・領域選択（`CaptureSelectorControl`）は、同じ設定型（`CaptureSettings` → `AreaSelectorOptions`）と外観写像（`Parts.CapturePreview.Core`）を共有し、後 2 者は同じ内包コントロール（`ZoomViewControl` / `MarqueeControl` / `LoupeControl`）を使う。 別アセンブリに分けると参照とバージョンの整合が増えるため 1 つにまとめる。 型は `public` のまま維持し、ホストは独立したコントロールとしても利用できる。
- **画像ビューポートは切り出しビューが内包し、状態と判断はコアが単一所有する**: `CaptureSelectorControl` は `ZoomViewControl` を内包し、ズーム操作・座標変換を委譲する。 実効ズーム率の導出・可否・遷移の適用・パン・スクロールバーは `EsUtil.Feature.ZoomView.Core` の `ZoomViewSession` が単一所有し、MewUI 実装は入力の変換・効果の適用・Skia への描画・通知の転送だけを担う（Avalonia 版と同一のコアを共有するため、ズーム挙動と設定が両 UI で一致する）。
- **切り出しビューは画像ビューポートと矩形オーバーレイを重ねる**: 画像の描画と入力は下の画像ビューポートが担い、矩形は上の透明なオーバーレイが担う。 1 つのキャンバスに統合すると、画像ビューポートの内部状態へ矩形オーバーレイが依存する。 矩形のダッシュ長・太さの下限・負サイズのクランプはコア（`OverlayLineDash` / `OverlayRectLayout`）が単一所有し、UI はコアの描画入力を描画先へ写すだけにする。
- **領域選択は配線を内側で完結させる**: 選択の変更・開始・キャンセルを暗転マスクへ同期し、ルーペの中心（**実カーソルから取り直した位置を優先する**。 ポインター移動イベントの座標は入力へ積まれた分だけ古い）を更新する配線は `CaptureSelectorControl` が持つ。 `CaptureSelectorControl` は領域選択を内包し、切り出しセッションが必要とする面（選択の設定・座標変換・ルーペソース・確定要求・再描画の要求）を委譲先として公開する（ホストは内包コントロールの型を操作しない）。

## 8. 実測で判明した制約

| 事象 | 対処 |
| --- | --- |
| **全モニターを跨ぐウィンドウの論理座標配置は OS に補正される**（実測: 仮想スクリーン原点の `y=-1200` を指定すると `y=0` へ移動） | `SetWindowPos` で物理ピクセル指定にする |
| **`WindowState.Maximized` は 1 モニターへ寄せる**（全モニターを覆えない） | 最大化は使わず、物理ピクセルで仮想スクリーン全面を指定する |
| **ウィンドウは表示時に背景色で塗られる**（画像を合成するまで背景色の面が見える） | 画面外で 2 フレーム描いてから位置だけ画面内へ移す（背景は画像の平均色） |
| **`Hide` と `Show` の往復はウィンドウを再作成させる** | 退避は位置の変更にし、復帰は位置を戻すだけにする |
| **描画層が UI 層へ渡す値（`EsUtil.Feature.Marquee.Core` の `MarqueeDrawPlan` 等）は `EsUtil.Feature.Marquee` で `public`** | 汎用の機能アセンブリとして公開する（ `InternalsVisibleTo` は不要） |

## 9. 検証

| 対象 | 方法 |
| --- | --- |
| 撮影 3 種の確定矩形 | 実機で検証する（オーバーレイ表示 → 操作 → `撮影確定` のログに出る矩形を実測値と比較）。 マルチモニター（100% / 125% 混在）で、スクリーン選択がモニター全域、ウィンドウ選択が対象ウィンドウ、領域選択がドラッグした矩形と一致することを確認する |
| ちらつき・写り込み | 画面を高頻度でサンプリングして、背景色の面が見える時間・画面が何も覆わない時間を実測する |
| 設定の反映 | 設定画面の値を変えて撮影し、枠・暗転・ラベル・ルーペの見た目を撮影画像で確認する |
