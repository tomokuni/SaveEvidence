# 進捗は Write-Host で出す（ワークフローのログで読むためのもので、パイプラインへ返す値ではない）。
[Diagnostics.CodeAnalysis.SuppressMessageAttribute('PSAvoidUsingWriteHost', '', Justification = 'CI のログへ進捗を出すため、パイプラインへ返さず Write-Host を使う')]
<#
.SYNOPSIS
CI のランナーへ Windows App Runtime を導入する。

.DESCRIPTION
WinUI 3 版は Windows App Runtime へフレームワーク依存で動く（WinUI 3 版のプロジェクトの
`WindowsAppSDKSelfContained=false`）ため、テストと配布物の起動検証にはランナーへランタイムが要る。
ランナーのイメージには 1.6 / 1.8 しか無く、本アプリが使う版が無いため、公式のインストーラーで導入する。
規則は `.github/検証規約.md` §17。

**アプリ自身も起動時に確認して導入する**（`EsUtil.Ui.WinUI3.Interop` の `Bootstrapping.WindowsAppRuntimeBootstrap`。
無ければ利用者へ案内する）。 CI でここで導入するのは、テスト（アプリを起動しない）にランタイムが要ることと、
配布物の起動検証で案内 UI を出さずに済ませるためである。

導入する版は利用側アプリのロック済み解決版を優先し、無ければ
`Directory.Packages.props` の下限レンジから lower bound を導く（`[2.0.1,)` なら 2.0）。

.PARAMETER RepoRoot
リポジトリのルート。 既定は本スクリプトの 1 つ上の階層。

.EXAMPLE
pwsh -NoProfile -File .github/scripts/installWindowsAppRuntime.ps1
#>
[CmdletBinding()]
param(
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'

if (-not $RepoRoot) { $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path }

$propsPath = Join-Path $RepoRoot 'Directory.Packages.props'
if (-not (Test-Path -LiteralPath $propsPath)) { throw "パッケージの版の所有ファイルがありません: $propsPath" }

[xml]$props = Get-Content -LiteralPath $propsPath -Raw
$sdkVersion = (@($props.Project.ItemGroup.PackageVersion) |
    Where-Object { $_.Include -eq 'Microsoft.WindowsAppSDK' } |
    Select-Object -First 1).Version
if (-not $sdkVersion) { throw "Microsoft.WindowsAppSDK の版がありません: $propsPath" }

$resolvedSdkVersion = $null
$lockCandidates = @(
    (Join-Path $RepoRoot 'src\App.WinUI3\src\packages.win-x64.lock.json'),
    (Join-Path $RepoRoot 'src\App.WinUI3\src\packages.lock.json'),
    (Join-Path $RepoRoot 'src\App.WinUI3\tests\packages.win-x64.lock.json'),
    (Join-Path $RepoRoot 'src\App.WinUI3\tests\packages.lock.json')
) | Select-Object -Unique
foreach ($lockPath in $lockCandidates) {
    if (-not (Test-Path -LiteralPath $lockPath)) { continue }
    $lockText = [IO.File]::ReadAllText($lockPath)
    $match = [regex]::Match(
        $lockText,
        '(?s)"Microsoft\.WindowsAppSDK":\s*\{\s*"type"\s*:\s*"Direct",\s*"requested"[^\}]*?"resolved"\s*:\s*"(?<version>[0-9]+\.[0-9]+\.[0-9]+)')
    if ($match.Success) {
        $resolvedSdkVersion = $match.Groups['version'].Value
        break
    }
}

if (-not $resolvedSdkVersion) {
    $rangeMatch = [regex]::Match($sdkVersion, '^\[(?<major>\d+)\.(?<minor>\d+)(?:\.(?<build>\d+))?,')
    if ($rangeMatch.Success) {
        $resolvedSdkVersion = $rangeMatch.Groups['major'].Value + '.' + $rangeMatch.Groups['minor'].Value
        if ($rangeMatch.Groups['build'].Success) {
            $resolvedSdkVersion += '.' + $rangeMatch.Groups['build'].Value
        }
    }
    else {
        $resolvedSdkVersion = $sdkVersion
    }
}

$sdkVersion = $resolvedSdkVersion
$majorMinor = ($sdkVersion -split '\.')[0..1] -join '.'

$installer = Join-Path ([IO.Path]::GetTempPath()) "windowsappruntimeinstall-$([guid]::NewGuid().ToString('N')).exe"
$uri = "https://aka.ms/windowsappsdk/$majorMinor/latest/windowsappruntimeinstall-x64.exe"
Write-Host "Windows App Runtime $majorMinor 系を導入します: $uri"
Invoke-WebRequest $uri -OutFile $installer
try {
    & $installer --quiet
    if ($LASTEXITCODE -ne 0) { throw "Windows App Runtime の導入に失敗しました（exit $LASTEXITCODE）" }
}
finally {
    Remove-Item $installer -Force -ErrorAction SilentlyContinue
}

# 導入されたことを確かめる。 パッケージ名は 1.x が `Microsoft.WindowsAppRuntime.<major>.<minor>`、
# 2.x が `Microsoft.WindowsAppRuntime.<major>`（版は `2.6.5.0` のように minor まで持つ）である。
# 実測 2026-11-07: `Microsoft.WindowsAppRuntime.2.6*` では 2.6 を検出できない。
# **要求する版以上であればよい**（AKA.MS の `<major>.<minor>/latest` は、その系列より新しい minor を
# 入れることがある。 実測 2026-11-30: 2.6 の latest が `Microsoft.WindowsAppRuntime.2` の 2.7.0.0 を入れた）。
# 名前は `<major>` で始まるものに限る（`...CBS.1.6` のような別系統の版を拾わない）。
$major = ($majorMinor -split '\.')[0]
$requiredMinor = [int](($majorMinor -split '\.')[1])
$installed = @(Get-AppxPackage -Name "Microsoft.WindowsAppRuntime.$major*" | Where-Object {
        $_.Version -match '^(?<major>\d+)\.(?<minor>\d+)\.' -and
        [int]$Matches['major'] -eq [int]$major -and
        [int]$Matches['minor'] -ge $requiredMinor
    })
if ($installed.Count -eq 0) {
    # 何が入っているかを残す（導入できなかった原因を CI のログだけで判断できるようにする）
    Write-Host "導入されている Windows App Runtime（$majorMinor 以上を検出できませんでした）:"
    $all = @(Get-AppxPackage -Name 'Microsoft.WindowsAppRuntime*')
    if ($all.Count -eq 0) {
        Write-Host '  （Microsoft.WindowsAppRuntime.* のパッケージがありません）'
    }
    else {
        ($all | Select-Object Name, Version, Architecture | Sort-Object Name, Version | Format-Table | Out-String).Trim() | Write-Host
    }

    throw "Windows App Runtime $majorMinor 以上を導入できませんでした"
}
($installed | Select-Object Name, Version | Format-Table | Out-String).Trim() | Write-Host
