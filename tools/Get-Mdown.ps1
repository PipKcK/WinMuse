# Downloads the song downloader, mdown (github.com/PipKcK/mdown), into external/mdown/<arch>/mdown.exe.
# The app ships it as Tools\mdown.exe. Run once; the build also runs it when the file for its CPU is missing.
# The version and each file's SHA-256 are pinned here, so a build never picks up a changed file.
param(
    [ValidateSet('x64', 'arm64')] [string]$Arch = 'x64',
    [string]$Dest = (Join-Path $PSScriptRoot "..\external\mdown\$Arch")
)
$ErrorActionPreference = 'Stop'
$Version = '1.0.0'
$Sha256 = @{
    x64   = 'BB0A58F1652A2FFD135FC196C7AE4CF714172D012B23EFE0BBA7069503E72ED8'
    arm64 = '36E8C9D73ED9D3802EC4854E47C78EDDCECF14CBFE31F850B94F6B44E46B2938'
}
# .NET's SHA256 rather than Get-FileHash: Windows PowerShell started by the build can see PowerShell 7's modules first
# (when PSModulePath lists both, as on GitHub's runners) and then can't load Get-FileHash.
function Get-Sha256([string]$Path) {
    $stream = [IO.File]::OpenRead($Path)
    try { [BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash($stream)).Replace('-', '') }
    finally { $stream.Dispose() }
}

$target = Join-Path $Dest 'mdown.exe'
if ((Test-Path $target) -and (Get-Sha256 $target) -eq $Sha256[$Arch]) { Write-Host "mdown $Version already present."; return }

$url = "https://github.com/PipKcK/mdown/releases/download/v$Version/mdown-$Arch.exe"
New-Item -ItemType Directory -Force $Dest | Out-Null
$part = "$target.part"
Write-Host "Downloading mdown $Version for $Arch..."
$ProgressPreference = 'SilentlyContinue'
Invoke-WebRequest $url -OutFile $part -UseBasicParsing
$hash = Get-Sha256 $part
if ($hash -ne $Sha256[$Arch]) { Remove-Item $part -Force; throw "mdown-$Arch.exe doesn't match its pinned SHA-256 (got $hash)." }
Move-Item $part $target -Force
Write-Host "mdown installed to $target"
