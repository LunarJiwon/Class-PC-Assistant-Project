param(
    [string]$RuntimeIdentifier = "win-x64",
    [string]$OutputDirectory = (Join-Path $PSScriptRoot "..\publish")
)

$ErrorActionPreference = "Stop"

$projectPath = Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "..\Class-PC-Assistant-Client.csproj")
dotnet publish $projectPath.Path `
    -c Release `
    -r $RuntimeIdentifier `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:EnableCompressionInSingleFile=true `
    -o $OutputDirectory

Write-Host "Published portable student agent to $OutputDirectory"
Write-Host "Copy CCS.exe and install-student-service.ps1 to the student PC, or copy the whole publish folder."
