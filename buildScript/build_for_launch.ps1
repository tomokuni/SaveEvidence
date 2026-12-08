<#
.SYNOPSIS
デバッグ実行（.vscode/launch.json）の起動前に、対象の UI をビルドする。

.DESCRIPTION
規則は EsUtil の `.github/検証手順.md` §14 に合わせる（本スクリプトはその実装で、規則を持たない）。

1. **ビルドを直列化する**（`VerifyCommon.ps1` の `Enter-BuildLock`。 リポジトリをまたいで同じ名前の
   Mutex `EsUtilBuildLock` を使う）。 隣のリポジトリの検証やサンプルのビルドと同じ `obj/` を
   書き合うと `MSB3026` / `CS2012` で落ちるため、重ならないように待つ。
2. **MSBuild のノードを残さない**（`-nodeReuse:false`）。
3. **出力をパイプラインへ通さない**（`| Out-Host` も通さない）。 `dotnet build` をそのまま実行する
   （MSBuild のターミナル ロガーが効き、工程ごとの進捗・色・所要時間がそのまま出る。 通すと標準出力が
   リダイレクト扱いになり、`-tl:auto` のターミナル ロガーが働かない。 実測 2026-12-08）。
   **終了コードは `$LASTEXITCODE` を直接読む**（出力を変数へ捕まえない）。 失敗の判定には
   **ファイル ロガー**（`-fl`）を併用し、端末の出力は変えない。
4. **ファイル ロックで落ちたときだけ 1 回やり直す**（`Test-TransientFileLock`。 待てば直る失敗の
   ため。 やり直したことは隠さず出力へ残す）。 それ以外の失敗はそのまま返す（古い成果物を
   デバッグさせないため）。

対象の UI 名と exe 名は `.github/release-config.json` の `uis[]` が単一所有する（本スクリプトへ直書きしない）。

.PARAMETER Ui
対象の UI（`.github/release-config.json` の `uis[].name`）。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('AvaloniaUI', 'MewUI', 'WinUI3', 'WinForms')]
    [string]$Ui
)

$ErrorActionPreference = 'Stop'

# 外部コマンド（dotnet）の出力は UTF-8 である。 復号の根拠は .github/検証手順.md §19。
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot ("src\App.{0}\src\App.{0}.csproj" -f $Ui)

if (-not (Test-Path -LiteralPath $project)) {
    throw "プロジェクトが見つかりません: $project"
}

# ビルドの直列化とファイル ロックの判定は検証スクリプトと同じ実装を使う（規則の所有者は EsUtil）。
. (Join-Path $repoRoot '.github\verify\VerifyCommon.ps1')

$lock = Enter-BuildLock
try {
    $logPath = Join-Path ([IO.Path]::GetTempPath()) ("se_build_" + [Guid]::NewGuid().ToString('N') + ".log")
    try {
        # 端末の出力をパイプラインへ通さない（通すと MSBuild のターミナル ロガーが働かない）。
        for ($attempt = 1; $attempt -le 2; $attempt++) {
            & dotnet build $project --nologo -nodeReuse:false -fl "-flp:LogFile=$logPath;Verbosity=minimal;Encoding=UTF-8"
            $exitCode = $LASTEXITCODE
            if ($exitCode -eq 0) {
                exit 0
            }

            $logText = if (Test-Path -LiteralPath $logPath) { [IO.File]::ReadAllText($logPath) } else { '' }
            if ($attempt -eq 2 -or -not (Test-TransientFileLock -Text $logText)) {
                exit $exitCode
            }

            Write-Warning 'ビルドがファイル ロックで失敗しました。 3 秒後に 1 回だけやり直します（EsUtil の検証手順 §14 と同じ規則）'
            Start-Sleep -Seconds 3
            Remove-Item -LiteralPath $logPath -Force -ErrorAction SilentlyContinue
        }
    }
    finally {
        Remove-Item -LiteralPath $logPath -Force -ErrorAction SilentlyContinue
    }
}
finally {
    Exit-BuildLock -Mutex $lock
}
