$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpf = Join-Path $fw "WPF"
$outExe = Join-Path $PSScriptRoot "FluxPlayer.exe"

if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$sources = @(
    (Join-Path $PSScriptRoot "src\WebplayerTheme.cs"),
    (Join-Path $PSScriptRoot "src\LibVlcInterop.cs"),
    (Join-Path $PSScriptRoot "src\Models.cs"),
    (Join-Path $PSScriptRoot "src\TmdbService.cs"),
    (Join-Path $PSScriptRoot "src\ThumbnailService.cs"),
    (Join-Path $PSScriptRoot "src\HoverAndSeekPreview.cs"),
    (Join-Path $PSScriptRoot "src\PipAndHud.cs"),
    (Join-Path $PSScriptRoot "src\MusicMetadataService.cs"),
    (Join-Path $PSScriptRoot "src\MusicPlayerView.cs"),
    (Join-Path $PSScriptRoot "src\MainWindow.cs"),
    (Join-Path $PSScriptRoot "src\App.cs")
)

$refs = @(
    (Join-Path $wpf "PresentationCore.dll"),
    (Join-Path $wpf "PresentationFramework.dll"),
    (Join-Path $wpf "WindowsBase.dll"),
    (Join-Path $wpf "WindowsFormsIntegration.dll"),
    (Join-Path $fw "System.Xaml.dll"),
    (Join-Path $fw "System.Windows.Forms.dll"),
    (Join-Path $fw "System.Drawing.dll"),
    (Join-Path $fw "System.Web.Extensions.dll"),
    (Join-Path $fw "Microsoft.VisualBasic.dll")
)

$assetsDir = Join-Path $PSScriptRoot "assets"
$iconIco = Join-Path $assetsDir "icon.ico"
$iconPng = Join-Path $assetsDir "icon.png"
$fontsDir = Join-Path $assetsDir "fonts"

$args = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/out:$outExe"
)

if (Test-Path $iconIco) {
    $args += "/win32icon:$iconIco"
    $args += "/resource:$iconIco,VeloPlayer.icon.ico"
}
if (Test-Path $iconPng) {
    $args += "/resource:$iconPng,VeloPlayer.icon.png"
}
if (Test-Path $fontsDir) {
    foreach ($ttf in (Get-ChildItem $fontsDir -Filter "*.ttf")) {
        $args += "/resource:$($ttf.FullName),VeloPlayer.fonts.$($ttf.Name)"
    }
}

foreach ($r in $refs) {
    $args += "/reference:$r"
}
foreach ($s in $sources) {
    $args += $s
}

Write-Host "Compiling FluxPlayer.exe (x64)..."
& $csc @args
if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Built successfully: $outExe"
