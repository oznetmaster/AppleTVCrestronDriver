# Copyright (c) 2026 Neil Colvin.
# Licensed under the repository license. See LICENSE.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RegisterPath,
    [Parameter(Mandatory)][string]$DriverVersion
)
$ErrorActionPreference = 'Stop'
if ($DriverVersion -cnotmatch '^\d+\.\d+\.\d+\.\d+$') { throw 'Use a four-part driver version.' }
$target = [version]$DriverVersion
$register = Get-Content -LiteralPath $RegisterPath -Raw | ConvertFrom-Json
if ($register.schemaVersion -ne 1 -or @($register.allocations).Count -eq 0) { throw 'Invalid driver distribution register.' }
$seen = [Collections.Generic.HashSet[version]]::new()
foreach ($allocation in $register.allocations) {
    if ($allocation.driverVersion -cnotmatch '^\d+\.\d+\.\d+\.\d+$') { throw 'Invalid registered driver version.' }
    $allocated = [version]$allocation.driverVersion
    if (!$seen.Add($allocated)) { throw "Duplicate allocated driver version: $allocated" }
    if ($allocated -eq $target -and $allocation.purpose -eq 'public-beta' -and $allocation.status -eq 'prepared') { continue }
    if ($allocated -ge $target) { throw "Public driver version must exceed allocated version $allocated." }
}
Write-Output "Public driver version $DriverVersion exceeds every prior known allocation."
