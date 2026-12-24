Param(
    [string]$Configuration = "Release"
)
$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$Src = Join-Path $Root "src"
$Assets = Join-Path $Root "assets"
$OutDir = Join-Path $Root "dist"
New-Item -ItemType Directory -Force $OutDir | Out-Null

$Csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $Csc)) { $Csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe" }

# 优先使用 .NET Framework 4.8 引用程序集；缺省时回退到运行时自带程序集
$RefDirs = @(
    "C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8",
    "C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2",
    (Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319")
)

$refNames = @(
    "mscorlib.dll", "System.dll", "System.Core.dll", "System.Xml.dll", "System.Data.dll",
    "System.Drawing.dll", "System.Windows.Forms.dll", "System.Runtime.Serialization.dll",
    "WindowsBase.dll", "PresentationCore.dll", "PresentationFramework.dll", "System.Xaml.dll"
)

# 先选定一套引用程序集目录，再从同一目录补齐全部引用，
# 避免引用程序集与运行时目录的 mscorlib 混用导致 CS1703
$RefDir = $null
foreach ($d in $RefDirs) {
    if (Test-Path (Join-Path $d "mscorlib.dll")) { $RefDir = $d; break }
}
if (-not $RefDir) { throw "找不到 .NET Framework 引用程序集目录" }

$refs = @()
foreach ($n in $refNames) {
    $p = Join-Path $RefDir $n
    if (-not (Test-Path $p)) { throw "找不到引用程序集: $n" }
    $refs += $p
}

$sources = Get-ChildItem $Src -Filter *.cs | Sort-Object Name | ForEach-Object { $_.FullName }
$icon = Join-Path $Assets "app.ico"
$target = Join-Path $OutDir "FlipClock.exe"

Write-Host "==> 编译 $target"
$cargs = @(
    "/nologo", "/noconfig", "/nostdlib+", "/target:winexe", "/platform:anycpu", "/optimize+", "/codepage:65001",
    "/out:$target"
)
if (Test-Path $icon) {
    $cargs += "/win32icon:$icon"
    # 同时嵌成清单资源，App.LoadIcon() 靠它给托盘图标取图
    $cargs += "/resource:$icon,app.ico"
    $cargs += "/win32manifest:" + (Join-Path $Assets "app.manifest")
}
$cargs += ($refs | ForEach-Object { "/r:$_" })
$cargs += $sources

& $Csc $cargs
if ($LASTEXITCODE -ne 0) { throw "编译失败 (exit $LASTEXITCODE)" }

Write-Host "==> 完成"
Get-Item $target | Select-Object Name, @{n='KB';e={[math]::Round($_.Length/1KB,1)}}, LastWriteTime | Format-Table -AutoSize
