param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = $PSScriptRoot
$out = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $out | Out-Null
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$source = @((Join-Path $root 'Html.cs'),(Join-Path $root 'Layout.cs'),(Join-Path $root 'Lab.cs'))
$common = @('/nologo','/platform:x64','/optimize+','/codepage:65001','/warn:4','/warnaserror+','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Net.Http.dll')
& $compiler @common /target:winexe /main:TinEngine.Lab "/out:$out\TinEngine.exe" @source
if ($LASTEXITCODE) { throw 'Engine build failed' }
if ($Test) {
    & $compiler @common /target:exe /main:TinEngine.Tests "/out:$out\TinEngineTests.exe" @source (Join-Path $root 'Tests.cs')
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & "$out\TinEngineTests.exe"
    if ($LASTEXITCODE) { throw 'Engine tests failed' }
    Remove-Item "$out\TinEngineTests.exe"
}
Copy-Item (Join-Path $root 'START.txt') $out -Force
Write-Host "Built $out\TinEngine.exe"
