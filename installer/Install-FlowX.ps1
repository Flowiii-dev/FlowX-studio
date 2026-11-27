$ErrorActionPreference = 'Stop'
$installRoot = Join-Path $env:LOCALAPPDATA 'Programs\FlowX'
$sourceRoot = Join-Path $PSScriptRoot 'FlowX'
if (-not (Test-Path (Join-Path $sourceRoot 'FlowX.exe'))) { throw 'FlowX files were not found. Extract the complete setup ZIP and run Install-FlowX.cmd.' }
$answer = Read-Host 'Start FlowX automatically when you sign in? (Y/N, default N)'
$startWithWindows = $answer -match '^(Y|YES)$'
$running = Get-CimInstance Win32_Process -Filter "Name='FlowX.exe'" | Where-Object { $_.ExecutablePath -like "$installRoot*" }
foreach ($process in $running) { Stop-Process -Id $process.ProcessId -Force -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force -Path $installRoot | Out-Null
Copy-Item -Path (Join-Path $sourceRoot '*') -Destination $installRoot -Recurse -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Uninstall-FlowX.ps1') -Destination (Join-Path $installRoot 'Uninstall-FlowX.ps1') -Force
$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\FlowX'
New-Item -ItemType Directory -Force -Path $startMenu | Out-Null
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut((Join-Path $startMenu 'FlowX.lnk'))
$shortcut.TargetPath = Join-Path $installRoot 'FlowX.exe'
$shortcut.WorkingDirectory = $installRoot
$shortcut.IconLocation = (Join-Path $installRoot 'FlowX.exe') + ',0'
$shortcut.Description = 'FlowX desktop customization studio'
$shortcut.Save()
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
if ($startWithWindows) { Set-ItemProperty -Path $runKey -Name FlowX -Value ('"' + (Join-Path $installRoot 'FlowX.exe') + '"') }
else { Remove-ItemProperty -Path $runKey -Name FlowX -ErrorAction SilentlyContinue }
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\FlowX'
New-Item -Path $uninstallKey -Force | Out-Null
Set-ItemProperty -Path $uninstallKey -Name DisplayName -Value 'FlowX'
Set-ItemProperty -Path $uninstallKey -Name DisplayVersion -Value '1.0.0'
Set-ItemProperty -Path $uninstallKey -Name Publisher -Value 'FlowX Studio'
Set-ItemProperty -Path $uninstallKey -Name InstallLocation -Value $installRoot
Set-ItemProperty -Path $uninstallKey -Name UninstallString -Value ('powershell.exe -NoProfile -ExecutionPolicy Bypass -File "' + (Join-Path $installRoot 'Uninstall-FlowX.ps1') + '"')
Write-Host "FlowX installed. Its Start Menu shortcut can be found from Windows Search." -ForegroundColor Green
Start-Process (Join-Path $installRoot 'FlowX.exe')
