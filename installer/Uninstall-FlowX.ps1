$ErrorActionPreference = 'SilentlyContinue'
$installRoot = Join-Path $env:LOCALAPPDATA 'Programs\FlowX'
$startMenu = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\FlowX'
Get-CimInstance Win32_Process -Filter "Name='FlowX.exe'" | Where-Object { $_.ExecutablePath -like "$installRoot*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name FlowX
Remove-Item -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\FlowX' -Recurse -Force
Remove-Item -LiteralPath $startMenu -Recurse -Force
Remove-Item -LiteralPath $installRoot -Recurse -Force
