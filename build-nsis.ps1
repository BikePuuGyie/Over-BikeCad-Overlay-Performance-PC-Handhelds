param([string]$MakeNSIS = "${env:ProgramFiles(x86)}\NSIS\makensis.exe")
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    if (!(Test-Path -LiteralPath $MakeNSIS)) { throw 'Supply -MakeNSIS with the path to makensis.exe (NSIS 3.11).' }
    New-Item -ItemType Directory -Path .\dist -Force | Out-Null
    & dotnet publish .\src\OverBikeCad.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    & $MakeNSIS .\installer\Setup.nsi
    if ($LASTEXITCODE -ne 0) { throw 'NSIS failed.' }
    Get-FileHash .\dist\overbikecadv1-4-2.exe -Algorithm SHA256
} finally { Pop-Location }
