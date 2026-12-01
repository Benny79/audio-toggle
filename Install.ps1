<#
  Builds AudioToggle.exe and makes it start at login.
  Run from this folder in Windows PowerShell (not PowerShell 7):
      powershell -ExecutionPolicy Bypass -File .\Install.ps1
  To remove it from startup:
      powershell -ExecutionPolicy Bypass -File .\Install.ps1 -Uninstall
#>
param([switch]$Uninstall, [string]$Version)
$ErrorActionPreference = 'Stop'

$dir     = $PSScriptRoot
$exe     = Join-Path $dir 'AudioToggle.exe'
$lnk     = Join-Path ([Environment]::GetFolderPath('Startup')) 'AudioToggle.lnk'

# Stop any running copies (the old PowerShell version or the app)
Get-Process AudioToggle -ErrorAction SilentlyContinue | Stop-Process -Force
Get-CimInstance Win32_Process -Filter "Name='powershell.exe'" |
    Where-Object { $_.CommandLine -like '*AudioToggle.ps1*' } |
    ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
Start-Sleep -Milliseconds 500

if ($Uninstall) {
    Remove-Item $lnk -ErrorAction SilentlyContinue
    Write-Host "AudioToggle removed from startup. Files in $dir were left in place."
    return
}

if ($PSVersionTable.PSEdition -eq 'Core') {
    throw "Run this with Windows PowerShell:  powershell -ExecutionPolicy Bypass -File .\Install.ps1"
}

if (-not (Test-Path (Join-Path $dir 'LogitechLedEnginesWrapper.dll'))) {
    Write-Warning "LogitechLedEnginesWrapper.dll isn't in $dir - the toggle will work but G1 won't light up."
}

# First install: create your settings file from the defaults (never overwritten later)
$ini = Join-Path $dir 'AudioToggle.ini'
if (-not (Test-Path $ini)) { Copy-Item (Join-Path $dir 'AudioToggle.default.ini') $ini }

# Headset power status: fetch HeadsetControl's portable exe (github.com/Sapd/HeadsetControl) if missing
$hc = Join-Path $dir 'headsetcontrol.exe'
if (-not (Test-Path $hc)) {
    try {
        Write-Host "Downloading HeadsetControl (for headset power status)..."
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
        $rel   = Invoke-RestMethod 'https://api.github.com/repos/Sapd/HeadsetControl/releases/latest' -Headers @{ 'User-Agent' = 'AudioToggle' }
        $asset = $rel.assets | Where-Object { $_.name -eq 'headsetcontrol-windows-x86_64.exe' } | Select-Object -First 1
        if (-not $asset) { throw "no portable Windows exe in release $($rel.tag_name)" }
        Invoke-WebRequest $asset.browser_download_url -OutFile $hc -UseBasicParsing -Headers @{ 'User-Agent' = 'AudioToggle' }
        Write-Host "  HeadsetControl $($rel.tag_name) installed."
    } catch {
        Write-Warning "Couldn't download HeadsetControl ($_). Headset power will show as unavailable."
    }
}

# Build the exe
Write-Host "Building AudioToggle.exe..."
if (Test-Path $exe) { Remove-Item $exe -Force }
$src = Get-Content (Join-Path $dir 'AudioToggle.cs') -Raw -Encoding UTF8
Add-Type -TypeDefinition $src `
         -ReferencedAssemblies System.Windows.Forms, System.Drawing `
         -OutputAssembly $exe -OutputType WindowsApplication

if ($Version) { Set-Content (Join-Path $dir 'version.txt') $Version }

# Start at login (shortcut in your Startup folder)
$ws = New-Object -ComObject WScript.Shell
$s  = $ws.CreateShortcut($lnk)
$s.TargetPath       = $exe
$s.WorkingDirectory = $dir
$s.Description      = 'Toggle audio between headset and speakers (G1)'
$s.Save()

Start-Process $exe
Write-Host "Done. AudioToggle is running (check the tray) and will start automatically at login."
