$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcDir = Join-Path $Root "src"
$OutExe = Join-Path $Root "SwiftFinder.exe"
$IconPath = Join-Path $Root "swiftfinder.ico"
$LogoGen = Join-Path $Root "generate-logo.ps1"

# Close any running SwiftFinder before replacing exe
Get-Process -Name "SwiftFinder" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 200

if (!(Test-Path $IconPath)) {
    Write-Host "[1/2] Generating multi-resolution SwiftFinder icon..." -ForegroundColor Cyan
    powershell -STA -ExecutionPolicy Bypass -File $LogoGen
    if ($LASTEXITCODE -ne 0) { throw "Logo generation failed" }
}

$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$WpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
$NetDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"

$Sources = @(
    (Join-Path $SrcDir "NativeWin32.cs"),
    (Join-Path $SrcDir "Models.cs"),
    (Join-Path $SrcDir "ThemeManager.cs"),
    (Join-Path $SrcDir "IconFactory.cs"),
    (Join-Path $SrcDir "PortableDeviceService.cs"),
    (Join-Path $SrcDir "FileService.cs"),
    (Join-Path $SrcDir "LightningIndexService.cs"),
    (Join-Path $SrcDir "AnalyticsAndOrganizerService.cs"),
    (Join-Path $SrcDir "Dialogs.cs"),
    (Join-Path $SrcDir "PowerToolsDialogs.cs"),
    (Join-Path $SrcDir "MainWindow.cs"),
    (Join-Path $SrcDir "App.cs")
)

$ArgsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/utf8output",
    "/win32icon:$IconPath",
    "/out:$OutExe",
    "/r:$WpfDir\PresentationFramework.dll",
    "/r:$WpfDir\PresentationCore.dll",
    "/r:$WpfDir\WindowsBase.dll",
    "/r:$NetDir\System.Xaml.dll",
    "/r:$NetDir\System.Core.dll",
    "/r:$NetDir\System.Drawing.dll",
    "/r:$NetDir\System.Web.Extensions.dll",
    "/r:$NetDir\System.IO.Compression.dll",
    "/r:$NetDir\System.IO.Compression.FileSystem.dll",
    "/r:$NetDir\Microsoft.VisualBasic.dll"
) + $Sources

Write-Host "[2/2] Compiling SwiftFinder.exe (native x64 WPF)..." -ForegroundColor Cyan
& $Csc @ArgsList
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }

$info = Get-Item $OutExe
Write-Host ("SUCCESS! Built {0} ({1:N1} KB)" -f $info.FullName, ($info.Length / 1024.0)) -ForegroundColor Green
