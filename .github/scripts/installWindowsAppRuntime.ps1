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
`Directory.Packages.props` の固定版2.7.2を導入する。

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
$major = ($majorMinor -split '\.')[0]
$versionParts = @(($sdkVersion -split '\.') + @('0', '0', '0'))[0..3]
$required = [version]($versionParts -join '.')

function Get-AllRuntimePackages {
    $packages = @(Get-AppxPackage -Name 'Microsoft.WindowsAppRuntime.*')
    if ($packages.Count -eq 0) {
        $packages = @(Get-AppxPackage -Name 'Microsoft.WindowsAppRuntime.*' -AllUsers -ErrorAction SilentlyContinue)
    }
    return $packages
}

function Get-InstalledRuntimeVersions {
    return @(Get-AllRuntimePackages | Where-Object {
            $_.Name -eq "Microsoft.WindowsAppRuntime.$majorMinor" -or $_.Name -eq "Microsoft.WindowsAppRuntime.$major"
        } | Where-Object { $_.Version -ge $required } | ForEach-Object { $_.Version })
}

function Show-InstalledRuntimes([string]$label) {
    $all = @(Get-AllRuntimePackages)
    $list = if ($all.Count -eq 0) { '（なし）' } else { ($all | ForEach-Object { "$($_.Name) $($_.Version)" } | Sort-Object -Unique) -join ', ' }
    Write-Host "$label : $list"
}

$versions = @(Get-InstalledRuntimeVersions)
if ($versions.Count -gt 0) {
    Write-Host "Windows App Runtime $majorMinor 系の $required 以上が導入済みです（導入しません）"
    ($versions | Sort-Object -Unique | ForEach-Object { "Microsoft.WindowsAppRuntime.$major $($_)" }) | Write-Host
    return
}

Show-InstalledRuntimes '導入前の Windows App Runtime'

$installer = Join-Path ([IO.Path]::GetTempPath()) "windowsappruntimeinstall-$([guid]::NewGuid().ToString('N')).exe"
$uri = "https://aka.ms/windowsappsdk/$majorMinor/$sdkVersion/windowsappruntimeinstall-x64.exe"
Write-Host "Windows App Runtime $majorMinor 系を導入します: $uri"
Invoke-WebRequest $uri -OutFile $installer
try {
    & $installer --quiet --force
    Write-Host "インストーラーの終了コード: $LASTEXITCODE"
    if ($LASTEXITCODE -ne 0) { throw "Windows App Runtime の導入に失敗しました（exit $LASTEXITCODE）" }
}
finally {
    Remove-Item $installer -Force -ErrorAction SilentlyContinue
}

Show-InstalledRuntimes '導入後の Windows App Runtime'

$versions = @(Get-InstalledRuntimeVersions)
if ($versions.Count -eq 0) {
    throw "Windows App Runtime $majorMinor 系の $required 以上を導入できませんでした"
}
($versions | Sort-Object -Unique | ForEach-Object { "Microsoft.WindowsAppRuntime.$major $($_)" }) | Write-Host
