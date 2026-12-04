# Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
if ($env:RELEASE_PRODUCT -eq 'native-v2') {
    & ./build/Stage-NativeV2Release.ps1 -Version $env:RELEASE_VERSION
    return
}
& ./build/Stage-DriverRelease.ps1 -Version $env:RELEASE_VERSION
if ($LASTEXITCODE -ne 0) { throw 'Driver release staging failed.' }
