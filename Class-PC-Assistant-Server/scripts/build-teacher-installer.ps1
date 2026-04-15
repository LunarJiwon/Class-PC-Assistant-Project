param(
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

$projectRoot = Resolve-Path -LiteralPath (Join-Path $PSScriptRoot "..")
$projectPath = Join-Path $projectRoot.Path "Class-PC-Assistant-Server.csproj"
$issPath = Join-Path $projectRoot.Path "installer\ClassroomControlTeacher.iss"

dotnet build $projectPath -c $Configuration
if ($LASTEXITCODE -ne 0) {
    throw "dotnet build failed with exit code $LASTEXITCODE."
}

$iscc = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
if (-not $iscc) {
    $candidatePaths = @(
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe")
    )

    foreach ($candidatePath in $candidatePaths) {
        if (Test-Path -LiteralPath $candidatePath) {
            $iscc = [pscustomobject]@{ Source = $candidatePath }
            break
        }
    }
}

if (-not $iscc) {
    throw "ISCC.exe was not found. Install Inno Setup 6, then run this script again."
}

& $iscc.Source $issPath

Write-Host "Installer output: $(Join-Path $projectRoot.Path 'dist\ClassroomControlTeacherSetup.exe')"
