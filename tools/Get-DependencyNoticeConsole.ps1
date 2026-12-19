# Copyright (c) 2026 Neil Colvin. MIT with Commons Clause; see LICENSE.
param([string]$ConsolePath, [Parameter(Mandatory)][string]$ToolDirectory)
$ErrorActionPreference = 'Stop'
if ($ConsolePath) { return (Resolve-Path -LiteralPath $ConsolePath).Path }
$version = '1.33.0'
$expected = 'A2757659FF82D8598883507374FD1755117A234E51A63AAA6669D8E2D3A9E0C9'
$null = [IO.Directory]::CreateDirectory($ToolDirectory)
$archive = Join-Path $ToolDirectory 'CrestronHomeDevTools.Console-win-x64.zip'
if (!(Test-Path -LiteralPath $archive)) {
    Invoke-WebRequest -Uri "https://github.com/oznetmaster/CrestronHomeDevTools/releases/download/v$version/CrestronHomeDevTools.Console-win-x64.zip" -OutFile $archive
}
if ((Get-FileHash -LiteralPath $archive).Hash -ine $expected) { throw 'DevTools archive checksum mismatch.' }
$destination = Join-Path $ToolDirectory ([Guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $archive -DestinationPath $destination
return (Join-Path $destination 'CrestronHomeDevTools.Console.exe')
