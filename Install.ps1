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
