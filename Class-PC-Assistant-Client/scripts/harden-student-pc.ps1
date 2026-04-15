param(
    [string]$ServiceName = "ClassroomControlStudent",
    [string[]]$StudentUserNames = @(),
    [switch]$InstallService
)

$ErrorActionPreference = "Stop"

function Assert-Administrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw "Run this script from an elevated PowerShell prompt."
    }
}

Assert-Administrator

if ($InstallService) {
    & (Join-Path $PSScriptRoot "install-student-service.ps1") -ServiceName $ServiceName
}

$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($service) {
    & sc.exe config $ServiceName start= delayed-auto | Out-Null
    & sc.exe failure $ServiceName reset= 86400 actions= restart/5000/restart/5000/restart/5000 | Out-Null
    & sc.exe failureflag $ServiceName 1 | Out-Null
    & sc.exe sidtype $ServiceName unrestricted | Out-Null
}

foreach ($studentUserName in $StudentUserNames) {
    if ([string]::IsNullOrWhiteSpace($studentUserName)) {
        continue
    }

    try {
        Remove-LocalGroupMember -Group "Administrators" -Member $studentUserName -ErrorAction SilentlyContinue
        Add-LocalGroupMember -Group "Users" -Member $studentUserName -ErrorAction SilentlyContinue
        Write-Host "Ensured standard-user membership for $studentUserName"
    }
    catch {
        Write-Warning "Failed to adjust local group membership for $studentUserName`: $($_.Exception.Message)"
    }
}

Write-Host "Hardening completed. Use domain Group Policy for stronger controls: remove student admin rights, block service control tools for student accounts, and restrict software installation."
