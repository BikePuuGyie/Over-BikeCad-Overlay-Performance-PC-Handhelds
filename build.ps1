[CmdletBinding()]
param(
    [string]$IsccPath = ''
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $version = '1.4.2'
    $installer = ".\dist\overbikecadv1-4-2.exe"
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install .NET 8 x64 SDK.' }
    if (!$IsccPath) {
        $IsccPath = @(
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
            "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
            "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
            (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
        ) | Where-Object { $_ -and (Test-Path -LiteralPath $_ -PathType Leaf) } | Select-Object -First 1
    }
    if (!$IsccPath -or !(Test-Path -LiteralPath $IsccPath -PathType Leaf)) { throw 'Install Inno Setup 6 (6.3+) or specify -IsccPath.' }
    if (Test-Path .\publish) { Remove-Item -LiteralPath .\publish -Recurse -Force }
    if (Test-Path $installer) { Remove-Item -LiteralPath $installer -Force }
    Write-Host "Publishing Over BikeCad v$version..." -ForegroundColor Magenta
    & dotnet publish .\src\OverBikeCad.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o .\publish
    if ($LASTEXITCODE -ne 0 -or !(Test-Path .\publish\OverBikeCad.exe)) { throw 'Publish failed.' }
    & $IsccPath .\installer\OverBikeCad.iss
    if ($LASTEXITCODE -ne 0 -or !(Test-Path $installer)) { throw 'Installer build failed.' }
    Write-Host "DONE: $installer" -ForegroundColor Green
}
finally {
    Pop-Location
}
