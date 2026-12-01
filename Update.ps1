<#
  Pulls the latest AudioToggle from GitHub and reinstalls it.
  Normally started by the app's Update button. Your AudioToggle.ini is never touched.
#>
param([string]$Repo = 'Benny79/audio-toggle', [string]$Branch = 'main')
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$dir = $PSScriptRoot
$headers = @{ 'User-Agent' = 'AudioToggle' }

try {
    Write-Host "Checking $Repo for updates..."
    $sha   = (Invoke-RestMethod "https://api.github.com/repos/$Repo/commits/$Branch" -Headers $headers).sha
    $local = if (Test-Path "$dir\version.txt") { (Get-Content "$dir\version.txt" -Raw).Trim() } else { '' }
    if ($sha -eq $local) {
        Write-Host "Already up to date ($($sha.Substring(0,7)))." -ForegroundColor Green
        Start-Sleep 3; return
    }

    $tmp = Join-Path $env:TEMP 'audiotoggle-update'
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
    New-Item $tmp -ItemType Directory | Out-Null
    $zip = Join-Path $tmp 'src.zip'

    Write-Host "Downloading $($sha.Substring(0,7))..."
    Invoke-WebRequest "https://github.com/$Repo/archive/$sha.zip" -OutFile $zip -UseBasicParsing -Headers $headers
    Expand-Archive $zip -DestinationPath $tmp -Force
    $src = Get-ChildItem $tmp -Directory | Select-Object -First 1

    foreach ($f in 'AudioToggle.cs', 'AudioToggle.default.ini', 'Install.ps1', 'Update.ps1', 'README.md') {
        $p = Join-Path $src.FullName $f
        if (Test-Path $p) { Copy-Item $p $dir -Force }
    }

    Write-Host "Rebuilding..."
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $dir 'Install.ps1') -Version $sha
    if ($LASTEXITCODE -ne 0) { throw "Install.ps1 failed (exit code $LASTEXITCODE)" }

    Write-Host "Updated to $($sha.Substring(0,7))." -ForegroundColor Green
    Start-Sleep 3
}
catch {
    Write-Host "Update failed: $_" -ForegroundColor Red
    Read-Host 'Press Enter to close'
}
