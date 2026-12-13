<#
.SYNOPSIS
デバッグ実行（.vscode/launch.json）の起動前に、対象の UI をビルドする。

.DESCRIPTION
ファイル ロックで起動が失敗し続けないよう、次の 5 つを行う（規則は EsUtil の `.github/検証手順.md` §14 に
合わせる。 本スクリプトはその実装で、規則を持たない）。

1. **前回の実行が終わるまで待つ**。 上書きする `bin/` の exe と DLL を、前回起動したアプリ自身が開いたままだと
   `MSB3026` → `MSB3027` / `MSB3021`（別のプロセスが使用中）で必ず落ちる。 MSBuild の再試行（10 回・約 55 秒）
   を待つより先に、**アプリが終わるのを待つ**（既定 20 秒。 終わらなければ理由を出して止める）。
2. **ビルドを直列化する**（`VerifyCommon.ps1` の `Enter-BuildLock`。 リポジトリをまたいで同じ名前の
   Mutex `EsUtilBuildLock` を使う）。 隣のリポジトリの検証やサンプルのビルドと同じ `obj/` を書き合うと
   `MSB3026` / `CS2012` で落ちるため、重ならないように待つ。
3. **MSBuild のノードを残さない**（`-nodeReuse:false` と環境変数 `MSBUILDDISABLENODEREUSE`）。 残したノードは
   `obj/` と `bin/` を 15 分開いたままにし、次のビルドが `MSB3026` / `CS2012` で落ちる（EsUtil の実測 2026-12-04）。
   **共有コンパイル（`VBCSCompiler`）は切らない**（切るとコールド ビルドが 6 倍遅い）。
4. **出力をパイプラインへ通さない**（`| Out-Host` も通さない）。 `dotnet build` をそのまま実行する
   （MSBuild のターミナル ロガーが効き、工程ごとの進捗・色・所要時間がそのまま出る。 通すと標準出力が
   リダイレクト扱いになり、`-tl:auto` のターミナル ロガーが働かない。 実測 2026-12-08）。
   **終了コードは `$LASTEXITCODE` を直接読む**（出力を変数へ捕まえない）。 失敗の判定には
   **ファイル ロガー**（`-fl`）を併用し、端末の出力は変えない（ファイル ロガーはターミナル ロガーを止めない。
   実測 2026-12-13）。
5. **ファイル ロックで落ちたときだけ、待ってからやり直す**（`Test-TransientFileLock`。 待てば直る失敗の
   ため。 1 回目 3 秒・2 回目 8 秒）。 それ以外の失敗はそのまま返す（古い成果物をデバッグさせないため）。
   やり直したことは隠さず出力へ残す。

対象の UI 名と exe 名は `.github/release-config.json` の `uis[]` が単一所有する（本スクリプトへ直書きしない）。

.PARAMETER Ui
対象の UI（`.github/release-config.json` の `uis[].name`）。

.PARAMETER AppExitWaitSeconds
前回のアプリが終わるのを待つ秒数（既定 20 秒）。
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('AvaloniaUI', 'MewUI', 'WinUI3', 'WinForms')]
    [string]$Ui,

    [ValidateRange(0, 600)]
    [int]$AppExitWaitSeconds = 20
)

$ErrorActionPreference = 'Stop'

# 外部コマンド（dotnet）の出力は UTF-8 である。 復号の根拠は .github/検証手順.md §19。
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)

$repoRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repoRoot ("src\App.{0}\src\App.{0}.csproj" -f $Ui)

if (-not (Test-Path -LiteralPath $project)) {
    throw "プロジェクトが見つかりません: $project"
}

# 対象の exe 名は配布物の構成が単一所有する（tasks.json とスクリプトへ書き分けない）
$configPath = Join-Path $repoRoot '.github\release-config.json'
$config = [IO.File]::ReadAllText($configPath) | ConvertFrom-Json
$exeName = ($config.uis | Where-Object { $_.name -eq $Ui }).exe
$processName = [IO.Path]::GetFileNameWithoutExtension($exeName)

# ビルドの直列化とファイル ロックの判定は検証スクリプトと同じ実装を使う（規則の所有者は EsUtil）。
. (Join-Path $repoRoot '.github\verify\VerifyCommon.ps1')

# 1) 前回の実行が終わるまで待つ（上書きする exe / DLL を開いたままだと必ず落ちる）
$deadline = [DateTime]::UtcNow.AddSeconds($AppExitWaitSeconds)
$announced = $false
while ($true) {
    $running = @(Get-Process -Name $processName -ErrorAction SilentlyContinue)
    if ($running.Count -eq 0) {
        break
    }

    if (-not $announced) {
        Write-Output ("{0} が実行中です。 終了を待っています（最大 {1} 秒）…" -f $processName, $AppExitWaitSeconds)
        $announced = $true
    }

    if ([DateTime]::UtcNow -ge $deadline) {
        [Console]::Error.WriteLine(("{0} が実行中です。 実行中の exe は上書きできないため、ビルドを中止しました。 アプリを終了してから、もう一度デバッグ実行してください。" -f $exeName))
        exit 1
    }

    Start-Sleep -Milliseconds 500
}

# MSBuild のノードを残さない（`-nodeReuse:false` と同じ意味。 参照先のプロジェクトにも効かせる）
$env:MSBUILDDISABLENODEREUSE = '1'

$lock = Enter-BuildLock
try {
    $logPath = Join-Path ([IO.Path]::GetTempPath()) ("se_build_" + [Guid]::NewGuid().ToString('N') + ".log")
    try {
        # 端末の出力をパイプラインへ通さない（通すと MSBuild のターミナル ロガーが働かない）。
        $waitSeconds = @(3, 8)
        for ($attempt = 0; $attempt -le $waitSeconds.Count; $attempt++) {
            & dotnet build $project --nologo -nodeReuse:false -fl "-flp:LogFile=$logPath;Verbosity=minimal;Encoding=UTF-8"
            $exitCode = $LASTEXITCODE
            if ($exitCode -eq 0) {
                exit 0
            }

            $logText = if (Test-Path -LiteralPath $logPath) { [IO.File]::ReadAllText($logPath) } else { '' }
            if ($attempt -eq $waitSeconds.Count -or -not (Test-TransientFileLock -Text $logText)) {
                exit $exitCode
            }

            $wait = $waitSeconds[$attempt]
            Write-Warning ("ビルドがファイル ロックで失敗しました。 {0} 秒後にやり直します（{1} / {2}。 EsUtil の検証手順 §14 と同じ規則）" -f $wait, ($attempt + 1), $waitSeconds.Count)
            Start-Sleep -Seconds $wait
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
