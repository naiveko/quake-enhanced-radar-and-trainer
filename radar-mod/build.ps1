param(
    [string]$CscPath = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe',
    [string]$Source = (Join-Path $PSScriptRoot 'src\QuakeRadar.cs'),
    [string]$OutDir = (Join-Path $PSScriptRoot 'bin')
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $CscPath)) { throw "找不到 csc.exe：$CscPath" }
if (-not (Test-Path -LiteralPath $Source)) { throw "找不到源文件：$Source" }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

# Roslyn/旧版 csc 对含空格和中文的路径有时解析异常，先复制到无空格临时目录编译。
$work = Join-Path $env:TEMP 'QuakeRadarBuild'
New-Item -ItemType Directory -Force -Path $work | Out-Null
$srcCopy = Join-Path $work 'QuakeRadar.cs'
$outExe = Join-Path $work 'QuakeRadar.exe'
Copy-Item -LiteralPath $Source -Destination $srcCopy -Force

$argsList = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    '/platform:anycpu',
    "/out:$outExe",
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll'
)
if ($CscPath -match 'roslyn|tasks') {
    $argsList += '/nostdlib+'
    $fx = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
    $argsList += "/r:$fx\mscorlib.dll"
    $argsList += "/r:$fx\System.dll"
    $argsList += "/r:$fx\System.Core.dll"
    $argsList += "/r:$fx\System.Drawing.dll"
    $argsList += "/r:$fx\System.Windows.Forms.dll"
}
$argsList += $srcCopy

& $CscPath @argsList
if ($LASTEXITCODE -ne 0) { throw "编译失败（csc exit $LASTEXITCODE）" }
Copy-Item -LiteralPath $outExe -Destination (Join-Path $OutDir 'QuakeRadar.exe') -Force
$ini = Join-Path $PSScriptRoot 'bin\QuakeRadar.ini'
if (-not (Test-Path -LiteralPath $ini)) {
    @'
; Quake Enhanced 雷达 Mod 配置文件（UTF-8）
[General]
Enabled=true
ShowEnemies=true
ShowSecrets=true
ShowKeys=true
ShowDistance=true
ShowSummary=true
MarkerScale=1.00
ToggleKey=F8
Fov=90
PlayerOriginRva=0x16BC1E0
MapNameRva=0x168C500

[Diagnostics]
VerboseLog=false
'@ | Set-Content -LiteralPath $ini -Encoding UTF8
}
Write-Host "已编译： $(Join-Path $OutDir 'QuakeRadar.exe')"