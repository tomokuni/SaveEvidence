<#
.SYNOPSIS
ビルドの中間ファイル（bin と obj）をすべて削除する。

.DESCRIPTION
リポジトリ内のすべてのプロジェクト（*.csproj）のフォルダーから bin と obj を削除する。
publish_All.bat の実行の先頭と、.vscode/launch.json の先頭の起動構成から呼ばれる。
個別の publish スクリプトとデバッグ実行のビルドは削除しない（増分ビルドのまま）。

.PARAMETER RepoRoot
リポジトリのルート。 既定は本スクリプトの 1 つ上のフォルダー（buildScript の親）。

.EXAMPLE
pwsh -NoProfile -File buildScript\clean_intermediates.ps1
#>
[CmdletBinding()]
param(
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'

if (-not $RepoRoot) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
}

$projects = @(Get-ChildItem -LiteralPath $RepoRoot -Recurse -File -Filter '*.csproj' |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj|\.git|\.vs|publish|artifacts)[\\/]' })

$removed = 0
foreach ($project in $projects) {
    foreach ($name in @('bin', 'obj')) {
        $path = Join-Path $project.DirectoryName $name
        if (Test-Path -LiteralPath $path -PathType Container) {
            Remove-Item -LiteralPath $path -Recurse -Force
            $removed++
        }
    }
}

Write-Output ("中間ファイル（bin / obj）を削除しました: {0} フォルダー" -f $removed)
