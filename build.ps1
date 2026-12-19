#Requires -Version 5.1
$ErrorActionPreference = 'Stop'

$RootDir    = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcDir     = Join-Path $RootDir 'src'
$OutExe     = Join-Path $RootDir 'Koma.exe'
$IcoPath    = Join-Path $SrcDir 'app.ico'
$Manifest   = Join-Path $SrcDir 'app.manifest'
$ReleaseDir = Join-Path $RootDir 'Release'

$FrameworkDir = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$CscExe       = Join-Path $FrameworkDir 'csc.exe'
$WpfDir       = Join-Path $FrameworkDir 'WPF'

if (-not (Test-Path $CscExe)) {
    throw "Compiler not found: $CscExe"
}
if (-not (Test-Path $Manifest)) {
    throw "Manifest not found: $Manifest"
}

Write-Host '[1/4] Generating Koma manga-panel multi-resolution app.ico...' -ForegroundColor Cyan
$IconGenExe = Join-Path $env:TEMP 'Koma_IconGen.exe'
$IconSrc    = Join-Path $SrcDir 'IconFactory.cs'

& $CscExe /nologo /utf8output /codepage:65001 /target:exe /platform:x64 /optimize+ `
    /define:ICON_GEN_TOOL `
    "/out:$IconGenExe" `
    "/r:System.Drawing.dll" `
    "$IconSrc"
if ($LASTEXITCODE -ne 0) {
    throw "Icon generator compilation failed with exit code $LASTEXITCODE"
}

& $IconGenExe "$IcoPath"
if ($LASTEXITCODE -ne 0) {
    throw "Icon generation failed with exit code $LASTEXITCODE"
}
Remove-Item -Path $IconGenExe -Force -ErrorAction SilentlyContinue

if (-not (Test-Path $IcoPath)) {
    throw "Expected icon was not created: $IcoPath"
}
Write-Host "      Created $IcoPath ($((Get-Item $IcoPath).Length) bytes)" -ForegroundColor Gray

Write-Host '[2/4] Packing embedded Inter font resources...' -ForegroundColor Cyan
$FontRegPath      = Join-Path $SrcDir 'fonts\Inter-Regular.ttf'
$FontMedPath      = Join-Path $SrcDir 'fonts\Inter-Medium.ttf'
$FontSemiBoldPath = Join-Path $SrcDir 'fonts\Inter-SemiBold.ttf'
if (-not (Test-Path $FontRegPath) -or -not (Test-Path $FontMedPath) -or -not (Test-Path $FontSemiBoldPath)) {
    throw "Embedded Inter font files missing in $(Join-Path $SrcDir 'fonts'). Run scripts/extract_inter_fonts.js first."
}
$GResPath = Join-Path $env:TEMP 'Koma.g.resources'
if (Test-Path $GResPath) {
    Remove-Item -Path $GResPath -Force
}
$ResWriter = New-Object System.Resources.ResourceWriter($GResPath)
try {
    $RegStream      = New-Object System.IO.MemoryStream(,[System.IO.File]::ReadAllBytes($FontRegPath))
    $MedStream      = New-Object System.IO.MemoryStream(,[System.IO.File]::ReadAllBytes($FontMedPath))
    $SemiBoldStream = New-Object System.IO.MemoryStream(,[System.IO.File]::ReadAllBytes($FontSemiBoldPath))
    $ResWriter.AddResource('fonts/inter-regular.ttf', $RegStream)
    $ResWriter.AddResource('fonts/inter-medium.ttf', $MedStream)
    $ResWriter.AddResource('fonts/inter-semibold.ttf', $SemiBoldStream)
    $ResWriter.Generate()
}
finally {
    $ResWriter.Close()
}
Write-Host "      Packed $GResPath ($((Get-Item $GResPath).Length) bytes)" -ForegroundColor Gray

Write-Host '[3/4] Compiling Koma.exe (x64, .NET Framework 4.8 WPF)...' -ForegroundColor Cyan
$CsFiles = Get-ChildItem -Path $SrcDir -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName }
if ($CsFiles.Count -eq 0) {
    throw "No C# source files found in $SrcDir"
}

$CscArgs = @(
    '/nologo',
    '/utf8output',
    '/codepage:65001',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/out:$OutExe",
    "/win32icon:$IcoPath",
    "/win32manifest:$Manifest",
    "/resource:$GResPath,Koma.g.resources",
    "/r:$(Join-Path $WpfDir 'PresentationCore.dll')",
    "/r:$(Join-Path $WpfDir 'PresentationFramework.dll')",
    "/r:$(Join-Path $WpfDir 'WindowsBase.dll')",
    '/r:System.Xaml.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Drawing.dll',
    '/r:Microsoft.CSharp.dll',
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Xml.dll'
) + $CsFiles

try {
    & $CscExe @CscArgs
    if ($LASTEXITCODE -ne 0) {
        throw "Koma compilation failed with exit code $LASTEXITCODE"
    }
}
finally {
    Remove-Item -Path $GResPath -Force -ErrorAction SilentlyContinue
}

$ExeInfo = Get-Item $OutExe
Write-Host ("      Built {0} ({1:N1} KB)" -f $OutExe, ($ExeInfo.Length / 1KB)) -ForegroundColor Green

Write-Host '[4/4] Packaging portable Release folder...' -ForegroundColor Cyan
if (-not (Test-Path $ReleaseDir)) {
    New-Item -Path $ReleaseDir -ItemType Directory | Out-Null
}
Copy-Item -Path $OutExe -Destination (Join-Path $ReleaseDir 'Koma.exe') -Force

$ReadmePath = Join-Path $ReleaseDir '使用说明.txt'
$ReadmeContent = @"
============================================================
  Koma（コマ · 屏幕分镜）— 多屏美学分区 & 无极吸附工作台
============================================================

「Koma」取自日语「コマ（漫画分镜）」，像排版一页精致的日漫分镜一样，
优雅驯服你的双屏、竖屏副屏与三屏环绕桌面。

【核心亮点】
• 多屏独立分镜拓扑：自动识别横屏 / 竖屏空间排布，每块屏幕独立开关与配置
• 双分镜布局模式：
  - 上下分镜（SplitRows）：专为竖屏副屏打造，顶部安全留空防仰头 + 中/下独立左右分栏
  - 单层分栏（SingleRow）：专为横屏与三屏工作流打造，清爽全高左右分栏
• 零门槛手势交互：
  1. 直拖即吸附 —— 拖动窗口至已启用屏幕的任意分镜区，毛玻璃预览精准落位
  2. 拖动中点右键 —— 拖动过程中轻点鼠标右键，临时开关本次吸附，自由停靠不弹菜单
  3. 拉边框无极联动 —— 拉动相邻两窗中间边框，对面窗口双向无缝跟随缩放
• 跨屏一键接力：Win + Alt + `（Tab 上方波浪键）瞬间将窗口抛至下一块已启用屏幕
• 游戏 / 专业软件防冲突：一键暂停窗口分区快捷键（保留 Win+Alt+S 随时唤出面板）
• 定制高颜值托盘菜单：右键托盘弹出 Cloud Dancer 浅色 / Obsidian 深色主题浮层，随时秒切各屏开关
• 单文件绿色便携：仅需一个 Koma.exe，零安装、零运行库依赖，配置保存在同目录 config.ini

------------------------------------------------------------
【快速上手】
1. 双击运行 Koma.exe（首次运行自动弹出可视化分镜面板）
2. 随时按 Win + Alt + S，或点击任务栏右下角 Koma 托盘图标打开 / 隐藏面板
3. 右键点击托盘图标，可在弹出菜单中直接开关任意一块屏幕或切换深浅主题
4. 顶部导航栏一键切换「分镜布局」与「快捷键与玩法」，内置图解随时查阅

------------------------------------------------------------
【全局快捷键速查】
  Win + Alt + 1      移至当前屏「中区」（单层模式下为全主区）
  Win + Alt + 2      移至当前屏「下区」
  Win + Alt + 3      铺满当前屏「主可用区」
  Win + Alt + 0      移至「顶部安全区」
  Win + Alt + ← / →  当前分区左 / 右半屏（智能补齐剩余空位）
  Win + Alt + `      抛至下一块已启用屏幕（跨屏接力）
  Win + Alt + S      打开 / 收起 Koma 分镜面板与参考线（常驻）

------------------------------------------------------------
【安全退出】
右键点击系统托盘 Koma 图标 ->「退出 Koma（恢复屏幕工作区）」，
程序会自动清理所有屏幕顶部工作区锁定，干干净净零残留。
"@

$Utf8Bom = New-Object System.Text.UTF8Encoding($true)
[System.IO.File]::WriteAllText($ReadmePath, $ReadmeContent, $Utf8Bom)

Write-Host "      Release ready at $ReleaseDir" -ForegroundColor Green
Get-ChildItem -Path $ReleaseDir | Format-Table Name, Length, LastWriteTime -AutoSize
