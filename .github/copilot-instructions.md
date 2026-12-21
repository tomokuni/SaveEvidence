# Custom Instructions

本リポジトリの規約は**主題ごとに 1 文書**へ分けている。 本ドキュメントは**索引**であり、規則を重複して記載しない（規則の所有者は各文書である）。

## 1. 規約の一覧（主題ごとの所有者）

| 主題 | 所有者 |
| --- | --- |
| コーディング（設計原則・記述スタイル・型設計・性能・非同期/UI・コメント・文章作法） | 汎用: [`.github/standards/coding.md`](standards/coding.md) / 固有: [`.github/コーディング規約.md`](コーディング規約.md) |
| 命名（名前空間・フォルダ・ファイル・型・メンバー・ログ名・テスト名・用語） | 汎用: [`.github/standards/naming.md`](standards/naming.md) / 固有: [`.github/命名規約.md`](命名規約.md) |
| テスト（xUnit v3 の 4 系・Microsoft Testing Platform・構造・網羅・ヘルパー・実行） | 汎用: [`.github/standards/testing.md`](standards/testing.md) / 固有: [`.github/テスト規約.md`](テスト規約.md) |
| ログ（レベル・接頭辞・所有者・書式・定義） | 汎用: [`.github/standards/logging.md`](standards/logging.md) / 固有: [`.github/ログ規約.md`](ログ規約.md) |
| ドキュメント（README / SPEC_API / SPEC_System の役割・配置・更新・記載範囲） | 汎用: [`.github/standards/documentation.md`](standards/documentation.md) / 固有: [`.github/ドキュメント規約.md`](ドキュメント規約.md) |
| 依存関係（プロジェクト参照の許可範囲） | [`.github/依存関係.md`](依存関係.md) |
| ビルド設定（MSBuild プロパティ・TFM） | 汎用: [`.github/standards/build.md`](standards/build.md) / 固有: [`.github/ビルド設定規約.md`](ビルド設定規約.md) |
| 例外処理（送出・捕捉・翻訳） | 汎用: [`.github/standards/exceptions.md`](standards/exceptions.md) / 固有: [`.github/例外処理規約.md`](例外処理規約.md) |
| 検証（ビルド・テスト・lint の手順と合否基準） | 汎用: [`.github/standards/verification.md`](standards/verification.md) / 固有: [`.github/検証規約.md`](検証規約.md) |
| コミット（メッセージ・ブランチ・タグ・版の上げ方） | 汎用: [`.github/standards/commits.md`](standards/commits.md) / 固有: [`.github/コミット規約.md`](コミット規約.md) |
| リファクタリングの指針（よくある指摘） | 汎用: [`.github/standards/refactoring.md`](standards/refactoring.md) / 固有: [`.github/リファクタリング指針.md`](リファクタリング指針.md) |
| リリース（CI・バージョン・配布物） | 汎用: [`.github/standards/release.md`](standards/release.md) / 固有: [`.github/リリース規約.md`](リリース規約.md) |
| 他のリポジトリへの流用 | [`.github/REUSING.md`](REUSING.md) |
| 層の帰属（Core / Presenter / UI のどれに置くか） | [`../src/README.md`](../src/README.md) |

**汎用の規則（複数のリポジトリで同じ内容を使う規範）は `.github/standards/` が所有者である**（正本は隣の共有リポジトリ。 規則は [`standards/README.md`](standards/README.md)）。 **スキル（手順だけを持つ。 規則は上表が持つ）**: `.github/skills/dotnet-app-verify` など。

## 2. GitHub Copilot の動作に関する指示

- 回答は日本語で行う。
- GitHub 操作の許可範囲は [`.github/コミット規約.md`](コミット規約.md) と [`.github/リリース規約.md`](リリース規約.md) が所有する。
- ファイルや出力を生成・編集する場合、文字コードは UTF-8 を使う。
- C# / .NET の専門家の視点で回答する。
- **提案が複数ある場合は、おすすめ順で並べて提示する**。
- コード変更は、Model / ViewModel / View の複数レイヤーを修正する必要がある場合でも実施する。
- **作業の前に、対象の規約（上表）を読む**。 規約と実装が食い違う場合は、**規約を先に更新してから**実装を直す。
- **実測してから書く**（推測でドキュメント・規約を書かない）。
- **検証は `pwsh -NoProfile -File .github/verify/verify.ps1` を 1 回実行する**（合否基準は [`.github/検証規約.md`](検証規約.md) が所有する。 手順を手作業で書き起こさない）。
- **手動確認書（`uitests/SPEC_ManualTest.md`）の実施は AI モデルを基本とする**（画面キャプチャとキー・ポインターの自動入力で実施し、AI では実施できない項目だけ人が実施する場合がある。 規則の所有者は [`.github/standards/documentation.md`](standards/documentation.md) §12）。
- **リリースできる状態に整えるときは、版の確定と `CHANGELOG.md` の更新だけでなく、各ドキュメントとコード中のドキュメント コメント・コード コメントが陳腐化していないかを AI にてチェックする**（[`リリース規約.md`](リリース規約.md) §1。 ドキュメントの直し方は [`ドキュメント規約.md`](ドキュメント規約.md)、コメントの直し方は [`コーディング規約.md`](コーディング規約.md)）。
- **GitHub の Pull Request レビューには `MAI Code 2 Flash` を指定する**（[`リファクタリング指針.md`](リファクタリング指針.md) §2。 レビュー用のエージェント定義はリポジトリへ置かない）。
- **PR レビューとローカル差分レビューには同じ観点を使う**（`.github/skills/dotnet-app-code-review/SKILL.md`。 GitHub の PR レビューは head ブランチのリポジトリ指示とスキルを読み、ローカルレビューは作業ツリーの差分へ同じ指示と規約を適用する）。
- **レビューは差分だけを対象にする**（変更のない既存コードへ指摘しない。 High / Medium / Low の重大度、影響、ファイルと行、最小の修正案を示す）。
- **指摘は再現可能な不具合に限定する**（推測、好み、経緯、修正前の形、微細なスタイルだけの指摘はしない。 指摘できる根拠がない項目は「未確認」とする）。
- **レビュー後の報告は指摘と未確認だけを持つ**（指摘なしの場合は「指摘なし」とする。 テストや検証を省略した場合は省略箇所を明示する）。

## 3. このワークスペース/ソリューションに固有の事項

**本節は「このリポジトリの事実（〜である）」だけを持つ**。 規範（〜する）は各規約が所有する（分担は [`ドキュメント規約.md`](ドキュメント規約.md) が定める）。

### 3.1 ソリューションの構成

SaveEvidence は Windows デスクトップの画面キャプチャ アプリである（実行ファイルは Avalonia UI 版・MewUI 版・WinUI 3 版・WinForms 版の 4 つ）。

**再利用可能な層（共通基盤と EsUtil 系のコントロール）は隣のリポジトリ [`EsUtil`](../../EsUtil/README.md) へ分離されている**。 本ソリューションは **隣の EsUtil のプロジェクトを `ProjectReference` で参照する**（版は `EsUtilVersion` が単一所有し、製品バージョンへ残す。 [`.github/依存関係.md`](依存関係.md) §2）。

| 区分 | プロジェクト | 所在 |
| --- | --- | --- |
| 共通基盤（可搬） | `EsUtil.Platform.Core` / `.Windows` | `../EsUtil` |
| 再利用可能なコントロール（可搬） | `EsUtil.Feature.Marquee.Core` / `EsUtil.Ui.<UI>.Marquee`、`EsUtil.Feature.Loupe.Core` / `EsUtil.Ui.<UI>.Loupe`、`EsUtil.Feature.AreaSelector.Core` / `EsUtil.Ui.<UI>.AreaSelector`、`EsUtil.Feature.CropView.Core` / `EsUtil.Ui.<UI>.CropView`、`EsUtil.Feature.ZoomView.Core` / `EsUtil.Ui.<UI>.ZoomView`、`EsUtil.Feature.Thumbnail.Core` / `EsUtil.Ui.<UI>.Thumbnail`、`EsUtil.Feature.Annotation.Core` / `EsUtil.Ui.<UI>.Annotation`（`<UI>` = `AvaloniaUI` / `MewUI` / `WinUI3` / `WinForms`）、`EsUtil.Feature.ColorSelector.Core` / `EsUtil.Ui.AvaloniaUI.ColorSelector` / `EsUtil.Ui.MewUI.ColorSelector` / `EsUtil.Ui.WinUI3.ColorSelector` | `../EsUtil` |
| 文字認識（OCR。 Windows の OCR と RapidOCR） | `EsUtil.Feature.TextRecognition.Core`（Core + Presenter。 UI を持たない）/ `EsUtil.Feature.TextRecognition.RapidOcr`（ONNX Runtime 版）/ `EsUtil.Platform.Core` の `Ocr.*` と `Native.Win.WinOcrTextRecognizer` | `../EsUtil` |
| ブリッジ（可搬） | `EsUtil.Ui.AvaloniaUI.Interop` / `EsUtil.Ui.MewUI.Interop` / `EsUtil.Ui.WinUI3.Interop` / `EsUtil.Ui.WinForms.Interop` | `../EsUtil` |
| 撮影スタック（製品固有） | `Parts.CapturePreview.Core` / `Parts.CaptureSelector.Core` / `Parts.CaptureSelector.ControlAvaloniaUI` / `Parts.CaptureSelector.ControlMewUI` / `Parts.CaptureSelector.ControlWinUI3` / `Parts.CaptureSelector.ControlWinForms` | 本リポジトリ |
| アプリ | `App.Core` / `App.AvaloniaUI` / `App.MewUI` / `App.WinUI3` / `App.WinForms` | 本リポジトリ |

**層の帰属（Core / Presenter / UI のどれに置くか）・ラベルと装飾の分担・名前空間とフォルダの関係は [`../src/README.md`](../src/README.md) が所有する**（本節は要約しない）。 EsUtil 側の層の帰属は [`../../EsUtil/EsUtil/README.md`](../../EsUtil/EsUtil/README.md) が所有する。

| 知りたいこと | 所有者 |
| --- | --- |
| プロジェクト間の参照の許可 | [`依存関係.md`](依存関係.md) |
| 名前空間・フォルダ・アセンブリ名の対応 | [`命名規約.md`](命名規約.md) |
| ログの接頭辞 | [`ログ規約.md`](ログ規約.md) |
| 対象フレームワークの割り当て | [`ビルド設定規約.md`](ビルド設定規約.md) |

### 3.2 このリポジトリ固有の事実

- **リポジトリは 2 つで、ワークスペースへ両方を載せる**（[`../SaveEvidence.code-workspace`](../SaveEvidence.code-workspace) が `../EsUtil` を含む）。 ライブラリ側の規約は [EsUtil の作業指示](../../EsUtil/.github/copilot-instructions.md) が所有する。
- **EsUtil は隣のリポジトリのプロジェクトを `ProjectReference` で参照する**（版は [`Directory.Build.props`](../Directory.Build.props) の `EsUtilVersion`。 規則は [`依存関係.md`](依存関係.md) §1）。
- **パッケージの版は [`Directory.Packages.props`](../Directory.Packages.props) が単一所有し、復元は `packages.lock.json` で固定する**（**コミットする**）。 取得元は [`NuGet.config`](../NuGet.config) の `nuget.org` だけ（`<clear />` でユーザー単位の取得元を打ち消す）。
- **SBOM（CycloneDX）をリリースへ添付する**（`.github/scripts/generateSbom.ps1`。 ツールの版は [`.config/dotnet-tools.json`](../.config/dotnet-tools.json)）。 配布物から依存を辿れるようにするため。
- **アプリの製品バージョンは `<Version>+esutil.<EsUtilVersion>`**（使った EsUtil の版を exe から辿れるようにする。 SourceLink のコミットは SDK が後ろへ足す）。
- **実行ファイルは 4 つ**（`App.AvaloniaUI` / `App.MewUI` / `App.WinForms` / `App.WinUI3`）で、**設定ファイルを共有する**（`%LOCALAPPDATA%\SaveEvidence\settings.json`）。 **ログは実行ファイルごとに分かれる**（`%LOCALAPPDATA%\SaveEvidence\logs\` 配下の `<アセンブリ名>.<yyyyMMdd>.log`。 例: `SaveEvidence.WinUI3.20261109.log`）。
- **保存先フォルダのパスで使える別名（`{名前}` / `{別名}`）は 18 件が既定**で（`My Pictures` = `MyPictures` など。 `FolderAliasDefaults`）、**設定ファイルの `FolderAliases` と設定ページの「フォルダの別名」の表で追加・編集・削除できる**。 別名は **shell コマンド**（`shell:My Pictures` など。 既定の 18 件もこの表記）で書く。 解決の規則は `App.Core` の `FolderAliasResolver` が単一所有する（shell コマンドを優先し、無効・空なら既定パスの目安を使う。 `shell:` 名 → 環境変数の展開 → 既知フォルダ名 / `Environment.SpecialFolder` 名 → OneDrive などへ移動したフォルダの実際の場所への解決・名前 + サブフォルダ）。 設定ページは 3 列（名前 / shell コマンド / 既定パスの目安）で、shell コマンドが有効なときは 3 列目を入力不可にして解決結果を出し（設定ファイルへも記録しない）、無効・空のときだけ入力を許可する。
- **配布用の zip の名前は `<アセンブリ名>.v<版数>.zip`**（例: `SaveEvidence.WinForms.v0.1.4.zip`。 `release-config.json` の `uis[].asset` が `{version}` を持ち、`publish.yml` が置き換える）。
- **実行ファイルの名前はプロジェクト名と一致しない**（`App.AvaloniaUI` → `SaveEvidence.AvaloniaUI.exe` / `App.MewUI` → `SaveEvidence.MewUI.exe` / `App.WinForms` → `SaveEvidence.WinForms.exe` / `App.WinUI3` → `SaveEvidence.WinUI3.exe`。 `<AssemblyName>` で製品名を明示する。 配布名は [`.github/release-config.json`](release-config.json) が単一所有する）。
- **文字コードは UTF-8（BOM なし）**で統一する（[`.editorconfig`](../.editorconfig) の `charset = utf-8`。 既存の `.cs` / `.md` / `.ps1` はすべて BOM なし）。
- **作業ツリーの改行コードは CRLF**（[`.editorconfig`](../.editorconfig) の `end_of_line = crlf`。 リポジトリのブロブは [`.gitattributes`](../.gitattributes) が LF へ正規化する）。
- **4 つの UI 版は 4 値モード（`Crop` / `AreaSelect` / `ScreenSelect` / `WindowSelect`）の `CaptureSelectorControl`（`Parts.CaptureSelector.Control<UI>`）を使う**。 切り出しでは EsUtil の `CropViewControl`、キャプチャ選択では EsUtil の `AreaSelectorControl` を使い分け、外部提供矩形・切り出しの強調・周囲描画の付加物を `CaptureSelectorControl` が重ねる。 **アプリ（ホスト）は `CaptureSelectorControl` の `Source` を設定し、`ZoomChanged` を購読してズーム率・可否を同期する**（切り出しビューが内包する `ZoomViewControl` へ委譲される）。
- **注釈のコントロールは EsUtil リポジトリが所有する**（`EsUtil.Feature.Annotation.Core` / `EsUtil.Ui.<UI>.Annotation`）。 本リポジトリは公開パッケージとして参照し、コントロールの実装・仕様・テストを本リポジトリへ置かない（仕様は EsUtil の各プロジェクトの `README.md` / `docs/SPEC_*.md` が持つ）。
- **文字認識（OCR）の計算と重ね表示の計画は EsUtil が所有する**（`EsUtil.Feature.TextRecognition.Core`。 認識の実行は `EsUtil.Platform.Core` の `WinOcrTextRecognizer`）。 本リポジトリは「いつ認識するか・結果をどこへ残すか」だけを持つ（状態・コマンド・文言は `App.Core`）。 **重ね表示のコントロールは `EsUtil.Ui.<UI>.TextRecognition` の `TextRecognitionOverlayControl` を参照して使う**（本リポジトリに重ね表示のコントロールを置かない）。 結果は画像の上の同じ位置へ文字を重ねて表示し（**画像の位置以外は覆わない**。 右側のパネルは持たない）、保存済みの画像では `<画像名>.ocr.json` へ残す（開き直したら読み込んで再現する）。 認識言語は Windows の OCR 言語（言語オプションの光学式文字認識）に依存する。 **エンジンは 3 つあり、設定（`Settings.TextRecognitionEngine`）で選ぶ**（選択とフォールバックは EsUtil の `TextRecognizerFactory` が単一所有する。 本リポジトリはエンジンを作らない）。 **既定は自動**で、OneOCR → RapidOCR → Windows の OCR の順に利用できるものを試す（EsUtil の `OcrEngineChain`。 可用性は各エンジンがキャッシュする）。 **モデルと DLL はリポジトリにも配布物にも含めない**: RapidOCR は設定画面の「RapidOCR のモデルと DLL を取得」で `%LOCALAPPDATA%\SaveEvidence\ocr\rapidocr` へ取得し、OneOCR は Snipping Tool のファイルを使う（DLL だけ `%LOCALAPPDATA%\EsUtil\ocr\oneocr` へ 1 回コピーする）。
- **注釈は 4 つの UI 版すべてで使える**（`App.AvaloniaUI` は `EsUtil.Ui.AvaloniaUI.Annotation`、`App.MewUI` は `EsUtil.Ui.MewUI.Annotation`、`App.WinUI3` は `EsUtil.Ui.WinUI3.Annotation`、`App.WinForms` は `EsUtil.Ui.WinForms.Annotation` を参照する）。 キャプチャ ページの「注釈」トグルで編集モードへ入り、`Ctrl+S` の保存時に元画像へ加えて `<画像名>.annotations.json` と `<画像名>.annotated.<拡張子>` を書き出す（注釈が 1 件以上のときだけ）。 注釈の元に戻す・やり直すは `Ctrl+Z` / `Ctrl+Y` と注釈ツールバーのボタンで行う（画像の Undo / Redo とは別の履歴）。 設定画面の「外観設定（注釈）」セクションは**新しく追加する注釈の既定値**を変える（既存の注釈は変わらない）。 「外観設定（キャプチャページ）」「外観設定（注釈）」「初期画像設定」「矩形選択範囲の制限」「ログ」は初期表示を閉じたアコーディオンで、見出しを押すと開閉する（設定ファイルへは保存しない）。
- **`AVLN3001` は `App.AvaloniaUI` だけが抑止する**（理由は csproj のコメントに記載。 [`検証規約.md`](検証規約.md) §1）。
- **CI は GitHub Actions で実行する**（`main` 向け PR と手動実行。 **push では実行しない**）。 [`workflows/build.yml`](workflows/build.yml) は `.github/verify/verify.ps1` を Release 構成で実行する（ローカルの既定は Debug 構成。 合否基準は [`検証規約.md`](検証規約.md)）。
- **`EsUtil` 側の検証は EsUtil リポジトリで実行する**（本リポジトリの走査は `src/` 配下だけを対象にし、EsUtil の文書は走査しない）。

### 3.3 EsUtil との共通化（規約・スクリプト）

**規約と検証スクリプトは、可能な限り EsUtil リポジトリと同一の内容にする**（2 つのリポジトリを行き来しても、同じ規則・同じ検査で動けるようにするため）。 共通化できない差は**ライブラリとアプリの違いに由来するものだけ**とする（例: 層の帰属、配布物、リリースの手順、ログの出力先）。

| 対象 | 揃え方 |
| --- | --- |
| 規約（[`コーディング規約.md`](コーディング規約.md) / [`命名規約.md`](命名規約.md) / [`テスト規約.md`](テスト規約.md) / [`ログ規約.md`](ログ規約.md) / [`ドキュメント規約.md`](ドキュメント規約.md) / [`ビルド設定規約.md`](ビルド設定規約.md) / [`依存関係.md`](依存関係.md) / [`例外処理規約.md`](例外処理規約.md) / [`リファクタリング指針.md`](リファクタリング指針.md)） | **EsUtil の同じ名前の文書と突き合わせ、共通の規則は同じ文面にする**。 差を残すのはライブラリとアプリで意味が変わる箇所だけ（プロジェクト名・層・配布・ログの出力先など） |
| 検証（[`verify.ps1`](verify/verify.ps1) / [`verifyDocs.ps1`](verify/verifyDocs.ps1) / [`verifyInfoStyle.ps1`](verify/verifyInfoStyle.ps1) / [`VerifyCommon.ps1`](verify/VerifyCommon.ps1)） | **共通の走査は同じ実装にする**（`verifyInfoStyle.ps1` / `VerifyCommon.ps1` は同一）。 走査の対象（`uitests/` の扱いなど）も揃える |
| 陳腐化パターン（[`verify-stale-patterns.txt`](verify-stale-patterns.txt)） | 書式と共通のパターン（`MarqueeCore.ResolveContent` など）を揃え、**リポジトリ固有のパターンだけを足す** |
| ワークフロー（[`workflows/`](workflows) / [`dependabot.yml`](dependabot.yml) / [`rulesets/`](rulesets)） | 共通のジョブ構成・設定を揃え、**配布（nuget とアプリの zip）とリリース手順だけを分ける** |
| コメント・文面 | 「実測」の日付と根拠を残す書式を揃える（推測で書かない） |

- **EsUtil の文書を直したときは、本リポジトリの同じ文書へ反映できるかを確かめる**（逆も同じ。 片方だけを育てると、同じ規則が 2 通りになる）。
- **反映できない差を残したときは、その理由を文書へ書く**（例: 「本 UI 版はダークテーマを使用しない」）。
