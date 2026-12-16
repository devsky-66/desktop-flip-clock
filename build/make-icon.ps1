$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$Csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$exe = Join-Path $env:TEMP "make-icon.exe"
& $Csc /nologo /target:exe "/out:$exe" /codepage:65001 (Join-Path $Root "assets\make-icon.cs")
if ($LASTEXITCODE -ne 0) { throw "icon builder compile failed" }
& $exe (Join-Path $Root "assets\app.ico")
if ($LASTEXITCODE -ne 0) { throw "icon generation failed" }
