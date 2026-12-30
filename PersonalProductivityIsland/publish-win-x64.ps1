$ErrorActionPreference = 'Stop'

Write-Host 'Publishing Personal Productivity Island for Windows x64...' -ForegroundColor Cyan

$projectPath = Join-Path $PSScriptRoot 'PersonalProductivityIsland.csproj'
dotnet publish "$projectPath" `
  -c Release `
  -r win-x64 `
  --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true

$exe = Join-Path $PSScriptRoot 'bin\Release\net8.0-windows10.0.19041.0\win-x64\publish\PersonalProductivityIsland.exe'
if (Test-Path $exe) {
    Write-Host "Done: $exe" -ForegroundColor Green
} else {
    throw 'Publish finished but the expected EXE was not found.'
}
