# App.AvaloniaUI 設定項目と反映先の対応表

## 目次 <!-- omit from toc -->

- [1. 文書概要](#1-文書概要)
- [2. コントロール階層と外観プロパティの公開](#2-コントロール階層と外観プロパティの公開)
  - [2.1 コントロール階層（内包・使用関係）](#21-コントロール階層内包使用関係)
  - [2.2 各コントロールが公開する外観プロパティ](#22-各コントロールが公開する外観プロパティ)
  - [2.3 反映経路](#23-反映経路)
- [3. 下位コントロールが公開する外観プロパティと上位での公開有無](#3-下位コントロールが公開する外観プロパティと上位での公開有無)
  - [3.1 MarqueeControl の公開外観プロパティと SelectionOverlayControl での公開有無](#31-marqueecontrol-の公開外観プロパティと-selectionoverlaycontrol-での公開有無)
  - [3.2 装飾・ラベル（`MarqueeAppearance` / `LoupeAppearance` / `SelectionOverlayLabelOptions`）の外観項目と SelectionOverlayControl での公開有無](#32-装飾ラベルmarqueeappearance--loupeappearance--selectionoverlaylabeloptionsの外観項目と-selectionoverlaycontrol-での公開有無)
  - [3.3 LoupeControl の公開外観と SelectionOverlayControl での公開有無](#33-loupecontrol-の公開外観と-selectionoverlaycontrol-での公開有無)
  - [3.4 SelectionOverlayControl の公開外観プロパティと CropViewControl での公開有無](#34-selectionoverlaycontrol-の公開外観プロパティと-cropviewcontrol-での公開有無)
  - [3.5 CropViewControl の公開外観プロパティと Parts.CapturePreview.ControlAvaloniaUI での公開有無](#35-cropviewcontrol-の公開外観プロパティと-partscapturepreviewcontrolavaloniaui-での公開有無)
- [4. 外観設定](#4-外観設定)
  - [4.1 外観設定（キャプチャページ）の項目](#41-外観設定キャプチャページの項目)
- [5. 保存設定](#5-保存設定)
- [6. 初期画像設定](#6-初期画像設定)
- [7. キャプチャ設定](#7-キャプチャ設定)
- [8. ドラッグハンドル設定](#8-ドラッグハンドル設定)
- [9. ルーペ設定](#9-ルーペ設定)
  - [9.1 描画スケール（自動設定・設定項目なし）](#91-描画スケール自動設定設定項目なし)
- [10. ラベル設定](#10-ラベル設定)
  - [10.1 1 行目: サイズラベル](#101-1-行目-サイズラベル)
  - [10.2 2 行目: 操作ラベル](#102-2-行目-操作ラベル)
  - [10.3 3 行目: 情報ラベル](#103-3-行目-情報ラベル)
- [11. ホットキー設定](#11-ホットキー設定)
- [12. 設定外・自動保存（保存フォルダ / 履歴 / ウィンドウ状態）](#12-設定外自動保存保存フォルダ--履歴--ウィンドウ状態)
- [13. 外観設定のデフォルト値への復元](#13-外観設定のデフォルト値への復元)
- [14. 外観設定（注釈）](#14-外観設定注釈)

## 1. 文書概要

| 項目 | 内容 |
| --- | --- |
| 対象 | 設定画面（`SettingsPage.axaml`）の全設定項目 |
| プロジェクト | `App.AvaloniaUI` |
| 対応の範囲 | 設定項目 → `Settings` プロパティ → 反映先コントロール |
| 関連文書 | `SPEC_System.md` / `SPEC_ExtFunc.md` |

本表は、設定画面で変更できる各項目が、**どの `Settings` プロパティ**に保存され、**どのコントロールのどのプロパティ**へ反映されるかを一覧化したものです。

## 2. コントロール階層と外観プロパティの公開

### 2.1 コントロール階層（内包・使用関係）

```text
app
 ├─ Parts.CapturePreview.ControlAvaloniaUI（CaptureSessionControl：キャプチャセッション統括の Facade）
 │    ├─ 画面キャプチャ（ScreenSelect / WindowSelect / AreaSelect）
 │    │    └─ CaptureOverlayWindow（全画面オーバーレイ）
 │    │         └─ SelectionOverlayControl（SelectionOverlay）
 │    └─ プレビュー Crop（切出し）
 │         └─ StartCropAsync(cropView: CropViewControl, ...) ──◆ CropViewControl を「引数」として受け取る（内包しない）
 │
 └─ CapturePage（app が CropViewControl を生成・配置・所有 = プレビュー表示責務）
      └─ CropViewControl（CropView）
           ├─ ZoomViewControl（画像ビューポート）
           └─ SelectionOverlayControl（_selectionOverlay）

SelectionOverlayControl（_selectionOverlay）
  ├─ MarqueeControl
  ├─ LoupeControl
  └─ EsUtil.Ui.AvaloniaUI.Interop（Avalonia アダプタ）／EsUtil.Platform.Core（抽象・値型。Win32 実装は Native 配下）
```

- **`Parts.CapturePreview.ControlAvaloniaUI` は `CropViewControl` を内包しません**。 `StartCropAsync(CropViewControl, ...)` の引数として外部から受け取るだけです。
- **切り出しの対象画像は `CropViewControl.Source`（app が設定するプレビュー画像）から解決**します（画像を引数で渡さない。 確定時の範囲は現在の画像へクランプするため、実行中の差し替えにも追従する）。
- **`CropViewControl` のインスタンスは `App.AvaloniaUI` が所有**します（`CapturePage.axaml` の `crop:CropViewControl x:Name="CropView"`）。 プレビュー表示（`Source` / `CenterAlign` / `Appearance`）は app の責務です。
- `SelectionOverlayControl` は**2 つの場所**で再利用されます（資源分離・再利用）：
  1. `CaptureOverlayWindow.SelectionOverlay`：画面キャプチャ（領域選択）用
  2. `CropViewControl._selectionOverlay`：プレビュー Crop（切出し）用
- 両者は独立したインスタンスで、異なる座標系・モードで動作します（画面キャプチャ = 仮想スクリーンピクセル / Crop = 元画像ピクセル）。
- `SelectionOverlayControl` とそのコア型（`SelectionOverlayOptions` / `SelectionOverlayMode` 等）は EsUtil の `EsUtil.Ui.AvaloniaUI.SelectionOverlay` / `EsUtil.Feature.SelectionOverlay.Core` が提供します（本リポジトリは所有しません）。

### 2.2 各コントロールが公開する外観プロパティ

外観設定は、階層の各コントロールが**公開 API（`Options` / `Appearance` / `AppearanceSettings` / 個別プロパティ）**として提供する。
下位コントロールの設定は、`SelectionOverlayControl`（→ `SelectionOverlayOptions`（寸法・表示可否）+ `MarqueeAppearance` / `LoupeAppearance`（色））→ `CropViewControl` → `Parts.CapturePreview.ControlAvaloniaUI`（→ `CaptureSettings`）→ `App.AvaloniaUI` の順に委譲して公開される。

| コントロール | 公開する外観プロパティ | 備考 |
| --- | --- | --- |
| `App.AvaloniaUI` | — | `Parts.CapturePreview.ControlAvaloniaUI` の `AppearanceSettings`（`CaptureSettings`）へ `CaptureSettingsMapper` で変換して渡す |
| `Parts.CapturePreview.ControlAvaloniaUI` | `AppearanceSettings`（`CaptureSettings`） | 部分更新（null は現在値維持）。 実行中の Crop セッションへ即時反映 |
| `CropViewControl` | `SelectionOverlayOptions`（`SelectionOverlayOptions`）/ `SelectionOverlayMarqueeAppearance` / `SelectionOverlayLoupeAppearance` / `ClientToSourceScaling` / `LoupeClientToPixelScaling` / `Appearance` / `CenterAlign` | 設定は `SelectionOverlayControl` へ委譲。 DPI スケーリング・プレビューの下地色は個別プロパティ（コードから動的設定） |
| `ZoomViewControl` | `Appearance` / `CenterAlign` / `ZoomPercent` / `IsFit` | 画像ビューポートの外観（下地色・スクロールバー） |
| `SelectionOverlayControl` | `Options`（`SelectionOverlayOptions`）/ `MarqueeAppearance`（外観）/ `LoupeAppearance`（`LoupeAppearance`）/ `ClientToSourceScaling` / `DisplayScaleScaling` / `LoupeClientToPixelScaling` / `Mode` / `ShowOuterMask` / `SizeLabelOverrideProvider` / `OperationTextProvider` / `InfoTextProvider` | 下位（Marquee（選択の設定） / 装飾 / Loupe）の設定を一括公開（コアの設定値 1 つ）+ 外観（機能アセンブリの単一値 2 つ: `MarqueeAppearance` / `LoupeAppearance`）+ DPI スケーリングとラベル文言プロバイダを個別公開 |
| `MarqueeControl` | `Options`（`MarqueeOptions`。 ハンドル寸法・マーカー寸法・対話パラメータ）/ `Appearance`（`MarqueeAppearance`。 色・枠線の太さ・表示可否）/ `ClientToSourceScaling` / `DisplayScaleScaling` / `SizeLabelOverrideProvider` | `SelectionOverlayOptions.Marquee`（選択の設定）と外観（`MarqueeAppearance`）からそれぞれ設定（枠線の太さと色は `MarqueeAppearance` が単一所有する）。 **操作・情報ラベルは本コントロールの概念ではない**ため、ホスト（`SelectionOverlayControl`）が `Options.Labels` で描く |
| `LoupeControl` | `Options`（`LoupeOptions`。 基本サイズ・拡大率）/ `Appearance`（`LoupeAppearance`。 色・枠線の太さ・表示可否）/ `ClientToPixelScaling`（DPI 自動取得）/ `PositionOffset` | `SelectionOverlayOptions.Loupe` から設定（`ClientToPixelScaling` と外観を除く） |
| `EsUtil.Ui.AvaloniaUI.Interop` | —（共通基盤） | カーソル操作（`ICursorService`）・座標変換ポート（`ICoordTransform`。 `EsUtil.Platform.Core` 提供）を提供 |

### 2.3 反映経路

```text
SettingsPage.axaml（ColorPicker / CheckBox / NumericUpDown / ComboBox）
  → Settings（ObservableProperty・変更通知）
  → MainWindow.ApplyCaptureSessionSettings（CaptureSettingsMapper.From で CaptureSettings 生成）
  → CaptureSessionControl.AppearanceSettings（CaptureSettings・部分更新マージ）
  → CropViewControl.SelectionOverlayOptions（ToSelectionOverlayOptions で変換した SelectionOverlayOptions）+ SelectionOverlayMarqueeAppearance / SelectionOverlayLoupeAppearance（`Parts.CapturePreview.Core` の CapturePaintMapper で組み立てた外観）
  → SelectionOverlayControl.Options（設定値の分配）/ .MarqueeAppearance / .LoupeAppearance
  → Options.Marquee / Options.Loupe / Options.Labels と外観（MarqueeAppearance）→ 内包コントロールの各設定値
  → MarqueeControl.Appearance / LoupeControl.Appearance（外観）
```

- 設定画面の変更は `Settings` の `PropertyChanged` で **即時反映** される。
- Parts.CapturePreview.ControlAvaloniaUI への反映は `CaptureSettings`（nullable record・部分更新）を介して行い、`null` のメンバーは現在値を維持する。
- **色はコアの設定値（`SelectionOverlayOptions`）に含まれない**。 UI 間で共有する `Parts.CapturePreview.Core`（`CapturePaintMapper`）が `CaptureSettings` から `MarqueeAppearance` / `LoupeAppearance` を組み立て、ホスト（`CropSession` / `CaptureOverlay`）がコントロールの `MarqueeAppearance` / `LoupeAppearance` プロパティへ設定する（写像は UI 非依存層が単一所有する）。
- テーマ・画像配置・下地色等、app 内で直接処理する項目は個別の購読で反映される。
- `EsUtil.Ui.AvaloniaUI.Interop` は共通基盤のため、外観設定の公開対象ではない（参考として記載）。

## 3. 下位コントロールが公開する外観プロパティと上位での公開有無

本節は、**各コントロールが公開する外観プロパティが、直接上位コントロールで公開されているか**を一覧化する。
下位コントロールの設定は、`SelectionOverlayControl`（→ `SelectionOverlayOptions`）→ `CropViewControl` → `Parts.CapturePreview.ControlAvaloniaUI`（→ `CaptureSettings`）→ `App.AvaloniaUI` の順に委譲して公開される。
各上位コントロールで「直接公開（個別プロパティ）」または「`Options` 経由で公開」かを示す。

### 3.1 MarqueeControl の公開外観プロパティと SelectionOverlayControl での公開有無

| MarqueeControl の公開プロパティ | SelectionOverlayControl での公開有無 | 設定画面で設定 | 備考 |
| --- | --- | --- | --- |
| `MarqueeAppearance.HandleBorderColor`（ハンドルの枠線色） | ✅ `MarqueeAppearance.HandleBorderColor` / `MarqueeAppearance.BorderColor`（同じ値） | ✅ | 描画にだけ必要な色は `MarqueeAppearance` が単一所有し、ホストが同じ値をハンドルの枠線と外枠へも割り当てる（選択枠線と暗転マスクの外枠は同じ矩形に重なる） |
| （枠線の太さ） | ✅ `MarqueeAppearance.BorderThickness` | ✅ | 枠線の太さは外観（`MarqueeAppearance`）が単一所有する。 ハンドルの枠線太さはコア内部の固定値（1.5。 `MarqueeHandles.BorderThickness` として描画計画へ渡る） |
| `MarqueeAppearance.HandleColor` | ✅ `MarqueeAppearance.HandleColor` | ✅ | |
| `HandleSize` | ✅ `Options.Marquee.HandleSize` | ✅ | |
| `HandleHitRadius` | ✅ `Options.Marquee.HandleHitRadius` | ✅ | |
| `MinSelectionSize` | ✅ `Options.Marquee.MinSelectionSize` | ✅ | |
| `ClampToSourceBounds` | ✅ `Options.Marquee.ClampToSourceBounds` | ✅ | |
| `MarqueeAppearance.MarkerColor` | ✅ `MarqueeAppearance.MarkerColor` | ✅ | |
| `MarkerLength` | ✅ `Options.Marquee.MarkerLength` | ✅ | |
| `MarqueeAppearance.ShowCoordLabel` | ✅ `MarqueeAppearance.ShowCoordLabel` | ✅ | カーソル座標ラベルの表示有無 |
| `MarqueeAppearance.CoordLabelColor` | ✅ `MarqueeAppearance.CoordLabelColor` | ✅ | |
| `MarqueeAppearance.CoordLabelBackgroundColor` | ✅ `MarqueeAppearance.CoordLabelBackgroundColor` | ✅ | |
| `CoordLabelFontSize` | ✅ `MarqueeAppearance.CoordLabelFontSize`（外観） | ✅ | |

- `SelectionOverlayControl` は MarqueeControl の公開設定を**全て** `Options.Marquee`（寸法・対話パラメータ）と `MarqueeAppearance`（色・枠線の太さ・表示可否）で公開する（枠線の太さと色は `MarqueeAppearance` が単一所有する）。
- MarqueeControl の外観プロパティは**全て**設定画面（`SettingsPage.axaml` の外観設定（キャプチャページ））で設定可能（✅）。

### 3.2 装飾・ラベル（`MarqueeAppearance` / `LoupeAppearance` / `SelectionOverlayLabelOptions`）の外観項目と SelectionOverlayControl での公開有無

| 外観項目（所有する型） | SelectionOverlayControl での公開有無 | 設定画面で設定 | 備考 |
| --- | --- | --- | --- |
| `ClientToSourceScaling` | ✅ `ClientToSourceScaling`（個別プロパティ） | —（コードから動的設定） | DPI スケーリング |
| `DisplayScaleScaling` | ✅ `DisplayScaleScaling`（個別プロパティ） | —（コードから動的設定） | マルチスクリーン補正 |
| `OuterMaskColor`（外観） | ✅ `MarqueeAppearance.OuterMaskColor` | ✅ | 暗転オーバーレイの色。 描画の可否は `MarqueeAppearance.ShowOuterMask` |
| `SizeLabelColor`（外観） | ✅ `MarqueeAppearance.SizeLabelColor` | ✅ | サイズラベル（1 行目）の文字色 |
| `SizeLabelBackgroundColor`（外観） | ✅ `MarqueeAppearance.SizeLabelBackgroundColor` | ✅ | サイズラベル（1 行目）の背景色 |
| `SizeLabelFontSize`（外観） | ✅ `MarqueeAppearance.SizeLabelFontSize` | ✅ | サイズラベルのフォントサイズ |
| `ShowSizeLabel`（`MarqueeAppearance`） | ✅ `MarqueeAppearance.ShowSizeLabel` | ✅ | サイズラベル表示 |
| `BorderColor`（外観） | ✅ `MarqueeAppearance.BorderColor` | ✅ | `MarqueeAppearance.HandleBorderColor` と共通適用（同じ矩形に重なるため）。 描画の可否は `MarqueeAppearance.ShowBorder` |
| `InnerMaskColor`（外観） | ✅ `MarqueeAppearance.InnerMaskColor` | —（設定なし） | 注目矩形の内側の塗り。 既定は透明で、描画の可否は `MarqueeAppearance.ShowInnerMask`（既定 false） |
| `BorderThickness`（`MarqueeAppearance`） | ✅ `MarqueeAppearance.BorderThickness` | ✅ | 枠線の太さ（外観が単一所有する） |
| `InfoColor` / `InfoBackgroundColor` / `InfoFontSize` / `ShowInfoLabel`（`SelectionOverlayLabelOptions`） | ✅ `Options.Labels.*` | ✅ | 情報ラベル（3 行目）。 **文言の生成と描画はホスト**が行う |
| `OperationColor` / `OperationFontSize` / `OperationBackgroundColor` / `ShowOperationLabel`（`SelectionOverlayLabelOptions`） | ✅ `Options.Labels.*` | ✅ | 操作ラベル（2 行目）。 **文言の生成と描画はホスト**が行う |
| `Mode` | —（`Mode` で公開） | —（セッションで決定） | 子コントロールの有効・無効と選択矩形の可視性（`SelectionOverlayMode`） |

- サイズラベルの表示可否は外観（`MarqueeAppearance.ShowSizeLabel`）が、装飾の太さと描画可否は同じ外観（`MarqueeAppearance`）が、操作・情報ラベルは `Options.Labels`（`SelectionOverlayLabelOptions`）が単一所有する。 **描画にだけ必要な設定（色・枠線の太さ・表示可否と、ラベルのフォントサイズ・角丸）は外観 `MarqueeAppearance` / `LoupeAppearance`（`SelectionOverlayControl.MarqueeAppearance` / `.LoupeAppearance`）が単一所有する**。
- `Mode` は `SelectionOverlayControl.Mode`（`SelectionOverlayMode`）として公開される（モードが決めるのは子コントロールの有効・無効と選択矩形の可視性のみ。 文言はホストがプロバイダで与える）。
- **例外**: `ClientToSourceScaling` / `DisplayScaleScaling` は設定（`Options`）の**対象外**の環境値で、`SelectionOverlayControl.ClientToSourceScaling` / `.DisplayScaleScaling`（個別プロパティ）として公開される。 DPI スケーリング・マルチスクリーン補正のため設定画面では設定不可（セッションがコードから動的設定）。

### 3.3 LoupeControl の公開外観と SelectionOverlayControl での公開有無

ルーペの**設定（基本サイズ・拡大率）**はコアの `LoupeOptions` が単一所有し、`LoupeControl` は `Options`（`LoupeOptions`）として公開します。 **外観（色・枠線の太さ・表示可否と、ラベルのフォントサイズ・角丸）**は提示層の `LoupeAppearance` が単一所有し、`LoupeControl.Appearance` として公開します。

| LoupeControl の公開プロパティ | SelectionOverlayControl での公開有無 | 設定画面で設定 | 備考 |
| --- | --- | --- | --- |
| `Options.RequestedSize` | ✅ `Options.Loupe.RequestedSize` | ✅ | ルーペの一辺サイズ |
| `Options.ZoomLevel` | ✅ `Options.Loupe.ZoomLevel` | ✅ | 拡大倍率 |
| `ClientToPixelScaling` | ✅ `LoupeClientToPixelScaling`（個別プロパティ） | —（DPI から自動取得） | DIP → 物理ピクセル倍率 |
| `Appearance.CrossColor` | ✅ `LoupeAppearance.CrossColor` | ✅ | 十字線色 |
| `Appearance.PasteboardColor` | ✅ `LoupeAppearance.PasteboardColor` | ✅ | 画像外（ペーストボード）の色 |
| `Appearance.BorderThickness` | ✅ `LoupeAppearance.BorderThickness` | ✅ | 枠の太さ |
| `PositionOffset` | ✅ `Options.LoupeOffset` | ✅ | カーソルからのオフセット（複合コントロール固有の設定） |
| `Appearance.ShowCoordLabel` | ✅ `LoupeAppearance.ShowCoordLabel` | ✅ | 座標ラベル表示 |
| `MarqueeAppearance.CoordLabelColor` | ✅ `LoupeAppearance.CoordLabelColor` | ✅ | |
| `MarqueeAppearance.CoordLabelBackgroundColor` | ✅ `LoupeAppearance.CoordLabelBackgroundColor` | ✅ | |
| `MarqueeAppearance.CoordLabelFontSize` | ✅ `LoupeAppearance.CoordLabelFontSize` | ✅ | |
| `Appearance.CoordLabelCornerRadius` | —（公開しない） | —（設定なし） | ラベル背景の角丸半径（外観の既定値 2 を使用） |
| —（破線色） | ✅ `Options.SelectionRectColorA / B` | ✅ | LoupeControl のプロパティではなく、ルーペ描画時（`LoupeRendered`）に破線オーバーレイを描くための色 |

- ルーペの設定も `SelectionOverlayControl.Options`（`SelectionOverlayOptions`）と `LoupeAppearance` 経由で公開され、コアの `LoupeOptions` と提示層の `LoupeAppearance` へ組み立てて一括設定される。
- `SelectionRectColorA / B` は `LoupeControl` には公開されず、`SelectionOverlayControl` がルーペ描画完了時に破線オーバーレイを描画する際に用いる（`Options` から参照）。
- **例外**: `ClientToPixelScaling` は設定（`Options`）の**対象外**の環境値で、`SelectionOverlayControl.LoupeClientToPixelScaling`（個別プロパティ）として公開される。 DPI スケーリング（`MainWindow.DesktopScaling`）から自動取得するため設定画面では設定不可。

### 3.4 SelectionOverlayControl の公開外観プロパティと CropViewControl での公開有無

`SelectionOverlayControl` は下位コントロール（Marquee / Loupe）の設定を「`Options`（`SelectionOverlayOptions`）」として一括公開する。
`CropViewControl` では、これを**そのまま `SelectionOverlayOptions` として委譲**し、DPI スケーリング（`ClientToSourceScaling` / `LoupeClientToPixelScaling`）は**個別プロパティとして委譲**する。

| SelectionOverlayControl の公開プロパティ | CropViewControl での公開有無 | 設定画面で設定 | 備考 |
| --- | --- | --- | --- |
| `Options`（`SelectionOverlayOptions`） | ✅ `SelectionOverlayOptions`（そのまま委譲） | ✅ | 下位 2 コントロールの設定（寸法・表示可否）を一括公開（全て設定画面で設定可能） |
| `MarqueeAppearance`（外観） | ✅ `SelectionOverlayMarqueeAppearance`（そのまま委譲） | ✅ | 描画にだけ必要な色（選択矩形・装飾） |
| `LoupeAppearance`（`LoupeAppearance` ） | ✅ `SelectionOverlayLoupeAppearance`（そのまま委譲） | ✅ | 描画にだけ必要な色（ルーペの画像外・枠線・十字線・中心座標ラベル） |
| `ClientToSourceScaling` | ✅ `ClientToSourceScaling`（個別プロパティ） | —（コードから動的設定） | DPI スケーリング |
| `DisplayScaleScaling` | —（公開しない） | — | マルチスクリーン補正。 Crop では使用しない（Crop のサイズラベルは `ClientToSourceScaling` と同値で動作する） |
| `LoupeClientToPixelScaling` | ✅ `LoupeClientToPixelScaling`（個別プロパティ） | —（DPI から自動取得） | ルーペ描画スケール |
| `Mode`（`SelectionOverlayMode`） | ✅ `SelectionMode`（`SelectionOverlayMode` をそのまま委譲） | — | |
| `SizeLabelOverrideProvider` / `OperationTextProvider` / `InfoTextProvider` | ✅ `SizeLabelOverrideProvider` / `OperationTextProvider` / `InfoTextProvider`（そのまま委譲） | — | ラベル文言プロバイダ（キャプチャセッションが `CaptureLabelTexts` から与える） |
| `ShowOuterMask` | —（公開しない） | — | 外観から導出される描画状態。 `SelectionOverlayControl` の公開面であり、`CropViewControl` は透過しない |

- `CropViewControl` は `SelectionOverlayControl` の `Options` / `MarqueeAppearance` / `LoupeAppearance` と DPI スケーリング個別プロパティをそのまま公開する（型を透過）。
- `ClientToSourceScaling` / `LoupeClientToPixelScaling` は `Options` には**含まれず**、個別プロパティで公開される（**コードから動的設定**のため設定画面では設定不可）。

### 3.5 CropViewControl の公開外観プロパティと Parts.CapturePreview.ControlAvaloniaUI での公開有無

`CropViewControl` は自身の公開設定として `SelectionOverlayOptions`（`SelectionOverlayOptions`）、`ClientToSourceScaling` / `LoupeClientToPixelScaling`、`Appearance`、`CenterAlign` 等を公開する。
`Parts.CapturePreview.ControlAvaloniaUI` は**`CaptureSettings`（`CaptureSessionControl.AppearanceSettings`）**を公開しており、Crop セッション開始時に `CaptureSettings` → `SelectionOverlayOptions`（`ToSelectionOverlayOptions`。 コアのマッパー。 **寸法・表示可否のみ**）と `MarqueeAppearance` / `LoupeAppearance`（`Parts.CapturePreview.Core` の `CapturePaintMapper`。 **外観（色・枠線の太さ・表示可否）**）へ変換して `CropViewControl.SelectionOverlayOptions` / `SelectionOverlayMarqueeAppearance` / `SelectionOverlayLoupeAppearance` へ設定する。
DPI スケーリング（`ClientToSourceScaling` / `LoupeClientToPixelScaling`）は `CaptureSettings` に含まれず、セッションが個別プロパティ （`cropView.ClientToSourceScaling` 等）で設定する。

| CropViewControl の公開プロパティ | Parts.CapturePreview.ControlAvaloniaUI での公開有無 | 設定画面で設定 | 備考 |
| --- | --- | --- | --- |
| `SelectionOverlayOptions`（`SelectionOverlayOptions`） | ✅ `CaptureSettings`（コアのマッパーで変換） | ✅ | `CaptureSettings` → `SelectionOverlayOptions`（寸法・表示可否。 全て設定画面で設定可能） |
| `SelectionOverlayMarqueeAppearance` / `SelectionOverlayLoupeAppearance` （`MarqueeAppearance` / `LoupeAppearance`） | ✅ `CaptureSettings`（`Parts.CapturePreview.Core` の `CapturePaintMapper` で組み立て） | ✅ | **色・枠線の太さ・表示可否はコアの設定マッパーでは写像しない**（写像は UI 非依存層が単一所有し、UI 層のホストが組み立てた外観を設定する） |
| `ClientToSourceScaling` | ✅ `cropView.ClientToSourceScaling`（セッションが設定） | —（コードから動的設定） | DPI スケーリング（Crop は 1.0 固 定） |
| `LoupeClientToPixelScaling` | ✅ `cropView.LoupeClientToPixelScaling`（セッションが設定） | —（DPI から自動取得） | ルーペ描画スケール（`CaptureSettings.LoupeClientToPixelScaling` 由来） |
| `Appearance`（`ZoomViewAppearance`） | — | — | プレビューの下地色（画像が無い部分）。 `App.AvaloniaUI` 側（`CapturePage`）は既定の外観を使う（本コントロールの背景がそのまま見える。 市松模様は描かない） |
| `CenterAlign` | — | ✅（`Settings.CenterAlign`） | `App.AvaloniaUI` 側（`CapturePage`）で直接設定 |
| `SelectionMode`（`SelectionOverlayMode`） | — | — | 選択モード。 `CaptureSettings` に含まれず、`CropViewControl` の既定（`Crop`）を使う（`CropSession` は読み取りのみ）。 他のモード（`AreaSelect` / `ScreenSelect` / `WindowSelect`）へ切り替えるホストは無い |

- `App.AvaloniaUI` の `Settings` → `CaptureSettingsMapper.From` → `CaptureSessionControl.AppearanceSettings`（`CaptureSettings`）が設定される。
- Capture セッション開始時に、`CaptureSettings` → `ToSelectionOverlayOptions` → `CropViewControl.SelectionOverlayOptions`（`SelectionOverlayOptions`）と、`CapturePaintMapper` → `SelectionOverlayMarqueeAppearance` / `SelectionOverlayLoupeAppearance`（外観）へ**変換**して設定する（`CaptureSettings` は 1 つの型だが、 反映先はコアの設定値と外観の 2 つに分かれる）。
- `ClientToSourceScaling` / `LoupeClientToPixelScaling` は `CaptureSettings` に含まれず、セッション（`CropSession`）が個別プロパティで設定する（コードから動的設定）。
- `Appearance`（`ZoomViewAppearance`） / `CenterAlign` / `SelectionMode` は `CaptureSettings` に含まれず、`App.AvaloniaUI`（`CapturePage`）が直接制御する。

## 4. 外観設定

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| テーマ（ライト / ダーク / システム） | `ThemeMode` | `App.RequestedThemeVariant`（アプリ全体） |

- `ThemeMode.System` は OS の設定に追従（`ThemeVariant.Default`）。

### 4.1 外観設定（キャプチャページ）の項目

下記の項目は設定画面の「外観設定（キャプチャページ）」セクションに配置される（キャプチャ設定 / ルーペ設定から移動）。 このセクションは初期表示を閉じたアコーディオンで、見出しを押すと開閉する。

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| 選択枠の色（不透明度含む） | `CaptureBorderColor` | `MarqueeControl.Appearance.HandleBorderColor` / `MarqueeControl.Appearance.BorderColor`（同じ値。 アルファ込み） |
| 選択枠の太さ | `CaptureBorderThickness` | `MarqueeAppearance.BorderThickness`（装飾の寸法が単一所有する。 ハンドルの枠線太さはコア内部の固定値 1.5） |
| 選択矩形の最小サイズ | `MinSelectionSize` | `Options.Marquee.MinSelectionSize` |
| 暗転オーバーレイの色（不透明度含む） | `CaptureOverlayColor` | `MarqueeControl.Appearance.OuterMaskColor`（アルファ込み） |
| ルーペの拡大率 | `LoupeZoomLevel` | `LoupeControl.Options.ZoomLevel` |
| ルーペのサイズ | `LoupeSize` | `LoupeControl.Options.RequestedSize` |
| ルーペのカーソルからのオフセット | `LoupeOffset` | `LoupeControl.PositionOffset` |

## 5. 保存設定

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| 保存先フォルダ | `SaveFolderPath` | 保存処理（SaveImageAsync）/ `FolderViewPage` / SaveButton ToolTip |
| ファイル名テンプレート | `FileNameTemplate` | 保存処理（SaveImageAsync）・CapturePage のテキストボックス |

## 6. 初期画像設定

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| スクロール不要時は中央に配置 | `CenterAlign` | `CropView.CenterAlign`（画像配置） |
| ルーペの画像外の色 | `LoupePasteboardColor` | `LoupeControl.Appearance.PasteboardColor`（ルーペの画像外は無地） |

- **画像が無い部分は下地色の単色で示す**（プレビューは本コントロールの背景、ルーペは設定の画像外の色。 市松模様は使わない）。

## 7. キャプチャ設定

> 色は不透明度を統合した `#AARRGGBB` 形式で保存し、設定反映時に `Color.Parse` してそのまま渡す（コントロール側も色のアルファに統合済み）。

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| キャプチャ時にメインウィンドウを隠す | `HideMainWindowOnCapture` | `CaptureSettings.HideOwnerWindow` |
| キャプチャ時にタスク バーを隠す | `HideTaskbarOnCapture` | `CaptureSettings.HideTaskbar`（撮影範囲からタスク バーの矩形を除く） |
| 画面の取得に Windows.Graphics.Capture を使う | `UseWindowsGraphicsCapture` | `CaptureSessionControl.CaptureMethod`（`CaptureSettingsMapper.ToCaptureMethod` が変換する。 実行環境で使えない場合は GDI） |
| 撮影中の枠を消す | `HideCaptureBorder` | `CaptureSessionControl.ShouldHideCaptureBorder`（**画面の取得に Windows.Graphics.Capture を使うときだけ効く**。 Windows 11 / ビルド 22000 未満では無視される） |
| キャプチャ枠の色（不透明度含む） | `CaptureBorderColor` | `MarqueeControl.Appearance.HandleBorderColor` / `MarqueeControl.Appearance.BorderColor`（同じ値。 アルファ込み） |
| キャプチャ枠の太さ | `CaptureBorderThickness` | `MarqueeAppearance.BorderThickness`（装飾の寸法が単一所有する。 ハンドルの枠線太さはコア内部の固定値 1.5） |
| 暗転オーバーレイの色（不透明度含む） | `CaptureOverlayColor` | `MarqueeControl.Appearance.OuterMaskColor`（アルファ込み） |

- 選択矩形の最小サイズ（`MinSelectionSize`）は「外観設定（キャプチャページ）」（§4）に配置。

## 8. ドラッグハンドル設定

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| 画像外の選択を禁止 | `ClampToSourceBounds` | `Options.Marquee.ClampToSourceBounds` |
| カーソル位置の座標を表示 | `MarqueeAppearance.ShowCoordLabel` | `MarqueeAppearance.ShowCoordLabel`（外観設定のラベル設定カテゴリに配置） |
| ハンドルの色 | `HandleColor` | `MarqueeControl.Appearance.HandleColor` |
| ハンドルのサイズ | `HandleSize` | `Options.Marquee.HandleSize` |
| ハンドル判定半径 | `HandleHitRadius` | `Options.Marquee.HandleHitRadius` |
| マーカーの色 | `MarkerColor` | `MarqueeControl.Appearance.MarkerColor` |
| マーカーの長さ | `MarkerLength` | `Options.Marquee.MarkerLength` |
| 座標ラベルのテキスト色 | `CoordLabelColor` | `MarqueeControl.Appearance.CoordLabelColor` |
| 座標ラベルの背景色（不透明度含む） | `CoordLabelBackgroundColor` | `MarqueeControl.Appearance.CoordLabelBackgroundColor`（アルファ込み） |
| 座標ラベルのフォントサイズ | `CoordLabelFontSize` | `MarqueeAppearance.CoordLabelFontSize`（外観の `MarqueeAppearance`） |

- 設定は複合コントロールの設定値（`SelectionOverlayOptions.Marquee`。 寸法・対話パラメータ）と外観（`MarqueeAppearance`）経由で子コントロールへ分配される（選択矩形コントロールは同じ項目の個別プロパティを公開しない）。

- 座標ラベルの外観（色・背景・フォント）は外観設定（キャプチャページ）の項目（§4.1）内に配置（不透明度は色のアルファに統合済み）。

## 9. ルーペ設定

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| ルーペの中心座標を表示 | `LoupeShowCoordLabel` | `LoupeControl.Appearance.ShowCoordLabel`（外観設定のラベル設定カテゴリに配置） |
| 枠色 | `LoupeFrameColor` | `LoupeControl.Appearance.BorderColor` |
| 枠の太さ | `LoupeFrameWidth` | `LoupeControl.Appearance.BorderThickness` |
| 十字線色（不透明度含む） | `LoupeCrossColor` | `LoupeControl.Appearance.CrossColor`（アルファ込みの色） |
| 選択矩形破線の色A（不透明度含む） | `LoupeSelectionRectColorA` | `SelectionOverlayOptions.SelectionRectColorA`（アルファ込み。 ルーペの Bitmap へ破線を描く `SelectionOverlayControl` が使用） |
| 選択矩形破線の色B（不透明度含む） | `LoupeSelectionRectColorB` | `SelectionOverlayOptions.SelectionRectColorB`（アルファ込み。 同上） |
| 座標ラベルのテキスト色 | `LoupeCoordLabelColor` | `LoupeControl.Appearance.CoordLabelColor` |
| 座標ラベルの背景色（不透明度含む） | `LoupeCoordLabelBackgroundColor` | `LoupeControl.Appearance.CoordLabelBackgroundColor`（アルファ込みの色） |
| 座標ラベルのフォントサイズ | `LoupeCoordLabelFontSize` | `LoupeControl.Appearance.CoordLabelFontSize` |

- 拡大率（`LoupeZoomLevel`）・サイズ（`LoupeSize`）・カーソルからのオフセット（`LoupeOffset`）は「外観設定（キャプチャページ）」（§4）に配置。
- ルーペは画像外を無地の色（`LoupePasteboardColor`）で示すため、プレビューの下地と独立に設定する。
- 座標ラベルの外観は詳細設定（Expander）内に配置。

### 9.1 描画スケール（自動設定・設定項目なし）

ルーペの描画スケール（`LoupeControl.ClientToPixelScaling`・DIP→物理ピクセル倍率）は、**ユーザー設定ではなくウィンドウの DPI スケーリングから自動取得**して反映する。

- 取得元: `MainWindow.DesktopScaling`（100% = 1.0 / 125% = 1.25 / 150% = 1.5 / 200% = 2.0）
- 反映: `CaptureSettings.LoupeClientToPixelScaling` に `MainWindow.DesktopScaling` を渡す
- DPI 変化への追従: `MainWindow.ScalingChanged` イベントで再反映（別モニタへの移動・ディスプレイ設定変更時）
- 設定画面のルーペ設定には表示しない（ユーザー設定不要のため）

## 10. ラベル設定

> 表示の ON/OFF チェックボックス（`SizeLabelVisible` / `ShowSubLines` / `InfoLabelVisible` / `ShowCoordLabel` / `LoupeShowCoordLabel`）は設定画面の「外観設定（キャプチャページ）」の先頭カテゴリ（ラベル設定）に配置。 テキスト色・背景色・フォントサイズは外観設定内の対応カテゴリ（選択矩形内のラベル / カーソル位置の座標ラベル / ルーペの中心座標ラベル）に配置。

### 10.1 1 行目: サイズラベル

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| 選択矩形のサイズを表示 | `SizeLabelVisible` | `MarqueeAppearance.ShowSizeLabel`（外観が単一所有する） |
| テキスト色 | `CaptureTextColor` | `MarqueeControl.Appearance.SizeLabelColor`（キャプチャのテキスト色と共用） |
| 背景色（不透明度含む） | `SizeLabelBackgroundColor` | `MarqueeControl.Appearance.SizeLabelBackgroundColor`（アルファ込み） |
| フォントサイズ | `SizeLabelFontSize` | `MarqueeAppearance.SizeLabelFontSize` |

### 10.2 2 行目: 操作ラベル

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| 矩形操作を矩形内に表示 | `ShowSubLines` | `SelectionOverlayOptions.Labels.ShowOperationLabel`（**ホストが描く**。 文言の生成は `CaptureLabelTexts` が単一所有する） |
| テキスト色 | `SubLineColor` | `SelectionOverlayOptions.Labels.OperationColor` |
| 背景色（不透明度含む） | `SubLineBackgroundColor` | `SelectionOverlayOptions.Labels.OperationBackgroundColor`（アルファ込み） |
| フォントサイズ | `SubLineFontSize` | `SelectionOverlayOptions.Labels.OperationFontSize` |

### 10.3 3 行目: 情報ラベル

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| 選択中のウィンドウのタイトルを表示 | `InfoLabelVisible` | `SelectionOverlayOptions.Labels.ShowInfoLabel`（**ホストが描く**。 文言はモードから `CaptureLabelTexts` が決める） |
| テキスト色 | `InfoLabelColor` | `SelectionOverlayOptions.Labels.InfoColor` |
| 背景色（不透明度含む） | `InfoLabelBackgroundColor` | `SelectionOverlayOptions.Labels.InfoBackgroundColor`（アルファ込み） |
| フォントサイズ | `InfoLabelFontSize` | `SelectionOverlayOptions.Labels.InfoFontSize` |

## 11. ホットキー設定

| 設定項目 | Settings プロパティ | 反映先コントロール / プロパティ |
| --- | --- | --- |
| 全画面キャプチャ | `SelectScreenHotKey` | `WinGlobalHotKeyService`（WM_HOTKEY 登録） |
| ウィンドウ選択キャプチャ | `WindowSelectHotKey` | `WinGlobalHotKeyService`（WM_HOTKEY 登録） |
| 範囲選択キャプチャ | `AreaSelectHotKey` | `WinGlobalHotKeyService`（WM_HOTKEY 登録） |

## 12. 設定外・自動保存（保存フォルダ / 履歴 / ウィンドウ状態）

設定画面には表示しないが、`Settings` に保存され起動時に復元される項目。

| 項目 | Settings プロパティ | 反映先 |
| --- | --- | --- |
| 保存フォルダの表示モード（特大 / 大 / 中） | `FolderViewModeIndex` | `FolderViewPage`（ToggleButton 選択状態） |
| 保存フォルダのソート順 | `FolderViewSortAscending` | `FolderViewPage`（ソート処理・ToggleButton） |
| 履歴の表示モード（特大 / 大 / 中） | `UndoViewModeIndex` | `UndoPage`（ToggleButton 選択状態） |
| ナビゲーションパネルの展開状態 | `IsNavigationExpanded` | `MainWindow`（ナビパネル幅は `NavPanelMetrics`（App.Core）が単一所有。 展開 136 / 収納 40 DIP） |
| ウィンドウの位置・サイズ | `MainWindowBounds` | `MainWindow`（起動時復元・終了時保存） |
| ウィンドウの状態 | `MainWindowState` | `MainWindow`（起動時復元・終了時保存） |

- `MainWindowBounds` は**画面物理ピクセルのウィンドウ外寸**（枠を含む）で、4 UI 版が同じ単位を使う。 Avalonia の `Position` は物理ピクセル、`Width` / `Height` はクライアント DIP のため、実際の枠を測定して保存・復元時に換算する（換算は `EsWindowPlacementMath`（EsUtil.Platform.Core）が単一所有する）
- 復元してよいか（画面外・最小化）の判定も `EsWindowPlacementMath` が単一所有し、復元できない場合は既定の配置で表示する

- 履歴のアイコンサイズは保存フォルダと同じ値（`FolderExtraLargeIconSize` / `FolderLargeIconSize` / `FolderMediumIconSize`）を使用する

## 13. 外観設定のデフォルト値への復元

設定画面「外観設定（キャプチャページ）」の中身の先頭（見出しの下）にある **「デフォルト値に戻す」** ボタンで、外観設定（選択枠・暗転・ハンドル・マーカー・ルーペ・選択矩形内ラベル・座標ラベル）をデフォルト値へ一括復元する。

- **見出しへ置かない理由**: 見出しは開閉のボタンであるため、中にボタンを置くとそのボタンを押したときにも開閉してしまう（開閉と操作を取り違えないよう、中身の先頭へ置く）

- 実装: `Settings.ResetAppearanceToDefaults()`（新規インスタンスのフィールド初期化子 = デフォルト値をコピー）
- デフォルト値は各コントロール（`MarqueeControl` / `LoupeControl` の `Options` と `Appearance` / 装飾の `MarqueeAppearance`）の既定値と一致させる
- 変更は `PropertyChanged` 購読により自動保存される
- 外観設定以外（テーマ・保存設定・ホットキー等）は変更されない

## 14. 外観設定（注釈）

設定画面「外観設定（注釈）」は、**新しく追加する注釈の既定値**を変える（既存の注釈は各注釈が持つ値のまま）。 初期表示は閉じたアコーディオンで、見出しを押すと開閉する。

| 設定項目 | `Settings` プロパティ | 反映先 |
| --- | --- | --- |
| 枠線の色 | `AnnotationFrameBorderColor` | `AnnotationDraftDefaults.FrameAppearance.Border` |
| 枠線の太さ | `AnnotationFrameBorderThickness` | `FrameAppearance.BorderThickness` / `BubbleAppearance.BorderThickness` |
| 枠線の内側の色 | `AnnotationFrameFillColor` | `FrameAppearance.Fill` |
| 角丸 | `AnnotationFrameCornerRadius` | `FrameAppearance.CornerRadius` / `BubbleAppearance.CornerRadius` |
| 吹き出しの枠線の色 | `AnnotationBubbleBorderColor` | `BubbleAppearance.Border` |
| 吹き出しの内側の色 | `AnnotationBubbleFillColor` | `BubbleAppearance.Fill` |
| 本文の文字サイズ | `AnnotationTextFontSize` | `TextStyle.FontSize` |
| 本文の文字色 | `AnnotationTextColor` | `TextStyle.Color` |
| 本文の余白 | `AnnotationBodyPadding` | `AnnotationDraftDefaults.BodyPadding` |
| しっぽの幅 | `AnnotationTailWidth` | `AnnotationDraftDefaults.TailWidth` |
| 選択時の枠線 | `AnnotationSelectionBorderColor` | `AnnotationLayerControl.SelectionAppearance.BorderColor`（**既存の注釈にも適用**） |

- 反映は各 UI 版の `CapturePage` が設定の変更通知で行う（4 つの UI 版とも起動時に 1 回適用し、以後は変更へ追随する）。 設定項目から既定値への対応付けは `AnnotationDraftSettings`（App.Core）が単一所有し、値の解釈は `AnnotationDraftDefaultsFactory.FromText`（`EsUtil.Feature.Annotation.Core`）が単一所有する（本アプリは値を渡すだけ）。 適用先は注釈レイヤーの `DraftDefaults` であり、**既存の注釈は変わらない**。
- **「選択時の枠線」だけは扱いが違う**: 新しく追加する注釈の既定値ではなく、注釈レイヤーが 1 つだけ持つ表示の設定であり、**既存の注釈（保存済みの注釈ファイルを開いた場合を含む）にも同じ色が適用される**（ハンドルの色は変えない）。 既定は `#00000000`（透明）で、色を選ぶまで選択枠の線は見えない。 文字列の解釈は `AnnotationSelectionColor`（App.Core）が単一所有する。
- 色の入力欄の表記は設定画面の「色の表記」（`ColorTextFormat`）に従う。
- 注釈の保存（`*.annotations.json` / `*.annotated.*`）と元に戻す / やり直しは [`../README.md`](../README.md) §8.3 を参照。
