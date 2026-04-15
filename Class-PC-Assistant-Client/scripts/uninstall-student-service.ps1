param(
    [string]$ServiceName = "ClassroomControlStudent"
)

$ErrorActionPreference = "Stop"

$existing = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if (-not $existing) {
    return
}

try {
    & sc.exe stop $ServiceName | Out-Null
}
catch {
}

& sc.exe delete $ServiceName | Out-Null
