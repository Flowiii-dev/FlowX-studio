$ErrorActionPreference = 'Stop'
$payload = Join-Path $env:TEMP ('FlowX-Setup-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $payload | Out-Null
try {
    Expand-Archive -LiteralPath (Join-Path $PSScriptRoot 'flowx-setup-payload.zip') -DestinationPath $payload -Force
    & (Join-Path $payload 'Install-FlowX.ps1')
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally {
    Remove-Item -LiteralPath $payload -Recurse -Force -ErrorAction SilentlyContinue
}
