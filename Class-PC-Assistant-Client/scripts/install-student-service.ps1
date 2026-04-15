param(
    [string]$ServiceName = "ClassroomControlStudent",
    [string]$ExecutablePath = "",
    [string]$InstallDirectory = (Join-Path $env:ProgramFiles "ClassroomControlStudent"),
    [string]$DisplayName = "Classroom Control Student Agent",
    [string]$Description = "Classroom Control student agent hosted as a native Windows service.",
    [switch]$ForceReinstall
)

$ErrorActionPreference = "Stop"
$legacyServiceNames = @("CCS")
$logDirectory = Join-Path $env:ProgramData "ClassroomControl\Student\logs"
$logPath = Join-Path $logDirectory "install-service.log"

function Write-InstallLog {
    param([string]$Message)
    New-Item -ItemType Directory -Force -Path $logDirectory | Out-Null
    Add-Content -LiteralPath $logPath -Encoding UTF8 -Value ((Get-Date -Format "yyyy-MM-dd HH:mm:ss") + " " + $Message)
}

function Invoke-Native {
    param(
        [string]$FileName,
        [string[]]$Arguments,
        [switch]$IgnoreExitCode
    )

    Write-InstallLog ("RUN: " + $FileName + " " + ($Arguments -join " "))
    $output = & $FileName @Arguments 2>&1
    foreach ($line in $output) {
        Write-InstallLog ("  " + $line)
    }

    if (-not $IgnoreExitCode -and $LASTEXITCODE -ne 0) {
        throw "$FileName exited with code $LASTEXITCODE. See $logPath"
    }
}

function Assert-Administrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw "Run this script from an elevated PowerShell prompt."
    }
}

function Resolve-ExistingPath {
    param([string]$Path)

    if ([string]::IsNullOrWhiteSpace($Path)) {
        return $null
    }

    $resolved = Resolve-Path -LiteralPath $Path -ErrorAction SilentlyContinue
    if ($resolved) {
        return $resolved.Path
    }

    return $null
}

function Resolve-StudentExecutable {
    $candidates = @(
        $ExecutablePath,
        (Join-Path $PSScriptRoot "CCS.exe"),
        (Join-Path $PSScriptRoot "..\CCS.exe"),
        (Join-Path (Get-Location) "CCS.exe"),
        (Join-Path $PSScriptRoot "publish\CCS.exe"),
        (Join-Path $PSScriptRoot "..\bin\Release\net8.0-windows10.0.19041.0\CCS.exe"),
        (Join-Path $PSScriptRoot "..\bin\Debug\net8.0-windows10.0.19041.0\CCS.exe")
    )

    foreach ($candidate in $candidates) {
        $resolved = Resolve-ExistingPath $candidate
        if ($resolved) {
            return $resolved
        }
    }

    throw "CCS.exe was not found. Put this script next to CCS.exe, pass -ExecutablePath, or run it from a release/publish folder."
}

function Copy-AgentFiles {
    param(
        [string]$SourceExe,
        [string]$DestinationDirectory
    )

    $sourceDirectory = Split-Path -Parent $SourceExe
    $resolvedSourceDirectory = (Resolve-Path -LiteralPath $sourceDirectory).Path.TrimEnd('\')
    New-Item -ItemType Directory -Force -Path $DestinationDirectory | Out-Null
    $resolvedDestinationDirectory = (Resolve-Path -LiteralPath $DestinationDirectory).Path.TrimEnd('\')

    if ([string]::Equals($resolvedSourceDirectory, $resolvedDestinationDirectory, [StringComparison]::OrdinalIgnoreCase)) {
        return Join-Path $DestinationDirectory "CCS.exe"
    }

    $payloadFiles = Get-ChildItem -LiteralPath $sourceDirectory -File | Where-Object {
        $_.Name -like "CCS*" -or
        $_.Name -eq "Microsoft.Windows.SDK.NET.dll" -or
        $_.Name -eq "WinRT.Runtime.dll" -or
        $_.Name -eq "System.Diagnostics.EventLog.dll" -or
        $_.Name -eq "System.ServiceProcess.ServiceController.dll"
    }

    if (-not ($payloadFiles | Where-Object { $_.Name -eq "CCS.exe" })) {
        throw "The source folder does not contain CCS.exe."
    }

    foreach ($file in $payloadFiles) {
        Copy-Item -LiteralPath $file.FullName -Destination (Join-Path $DestinationDirectory $file.Name) -Force
    }

    $runtimeDirectory = Join-Path $sourceDirectory "runtimes"
    if (Test-Path -LiteralPath $runtimeDirectory) {
        $destinationRuntime = Join-Path $DestinationDirectory "runtimes"
        if (Test-Path -LiteralPath $destinationRuntime) {
            Remove-Item -LiteralPath $destinationRuntime -Recurse -Force
        }

        Copy-Item -LiteralPath $runtimeDirectory -Destination $DestinationDirectory -Recurse -Force
    }

    return Join-Path $DestinationDirectory "CCS.exe"
}

function Remove-ServiceIfExists {
    param([string]$Name)

    $service = Get-Service -Name $Name -ErrorAction SilentlyContinue
    if (-not $service) {
        return
    }

    Write-InstallLog "Removing service $Name"
    Invoke-Native -FileName "sc.exe" -Arguments @("stop", $Name) -IgnoreExitCode
    Start-Sleep -Seconds 2
    Invoke-Native -FileName "sc.exe" -Arguments @("delete", $Name)
    Start-Sleep -Seconds 2
}

try {
    Write-InstallLog "Install started. ScriptRoot=$PSScriptRoot ExecutablePath=$ExecutablePath InstallDirectory=$InstallDirectory"
    Assert-Administrator

    $sourceExe = Resolve-StudentExecutable
    Write-InstallLog "Resolved source executable: $sourceExe"
    $installedExe = Copy-AgentFiles -SourceExe $sourceExe -DestinationDirectory $InstallDirectory
    Write-InstallLog "Installed executable: $installedExe"

    if (-not (Test-Path -LiteralPath $installedExe)) {
        throw "Installed executable was not found: $installedExe"
    }

    $existing = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
    if ($existing -and -not $ForceReinstall) {
        throw "Service '$ServiceName' already exists. Re-run with -ForceReinstall to replace it."
    }

    if ($existing) {
        Remove-ServiceIfExists -Name $ServiceName
    }

    foreach ($legacyServiceName in $legacyServiceNames) {
        if (-not [string]::Equals($legacyServiceName, $ServiceName, [StringComparison]::OrdinalIgnoreCase)) {
            Remove-ServiceIfExists -Name $legacyServiceName
        }
    }

    $binPath = '"' + $installedExe + '" --service'
    Invoke-Native -FileName "sc.exe" -Arguments @("create", $ServiceName, "binPath=", $binPath, "start=", "auto", "DisplayName=", $DisplayName)
    Invoke-Native -FileName "sc.exe" -Arguments @("description", $ServiceName, $Description)
    Invoke-Native -FileName "sc.exe" -Arguments @("sidtype", $ServiceName, "unrestricted")
    Invoke-Native -FileName "sc.exe" -Arguments @("failure", $ServiceName, "reset=", "86400", "actions=", "restart/5000/restart/5000/restart/5000")
    Invoke-Native -FileName "sc.exe" -Arguments @("failureflag", $ServiceName, "1")
    Invoke-Native -FileName "sc.exe" -Arguments @("privs", $ServiceName, "SeChangeNotifyPrivilege/SeShutdownPrivilege/SeBackupPrivilege/SeRestorePrivilege") -IgnoreExitCode

    Set-ItemProperty -Path "HKLM:\SYSTEM\CurrentControlSet\Services\$ServiceName" -Name DelayedAutoStart -Type DWord -Value 1
    Start-Service -Name $ServiceName

    $createdService = Get-Service -Name $ServiceName -ErrorAction Stop
    Write-InstallLog "Installed and started $ServiceName. Status=$($createdService.Status) Path=$installedExe"
    Write-Host "Installed and started $ServiceName from $installedExe"
}
catch {
    Write-InstallLog ("ERROR: " + $_.Exception.ToString())
    throw
}
