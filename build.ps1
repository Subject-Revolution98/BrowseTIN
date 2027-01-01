[CmdletBinding()]
param(
    [string]$SdkDirectory,
    [switch]$Test,
    [switch]$EngineTest,
    [switch]$DesktopTest,
    [switch]$IdleTest,
    [switch]$Benchmark
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = $PSScriptRoot
$version = '1.0.2365.46'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$out = Join-Path $root 'bin\BrowseTIN'
$obj = Join-Path $root 'obj'
New-Item -ItemType Directory -Force -Path $out,$obj | Out-Null

if ($SdkDirectory) {
    $core = Join-Path $SdkDirectory 'Microsoft.Web.WebView2.Core.dll'
    $loader = Join-Path $SdkDirectory 'WebView2Loader.dll'
} else {
    $package = Join-Path $root "packages\Microsoft.Web.WebView2.$version"
    $core = Join-Path $package 'lib\net45\Microsoft.Web.WebView2.Core.dll'
    $loader = Join-Path $package 'runtimes\win-x64\native\WebView2Loader.dll'
    if (!(Test-Path $core) -or !(Test-Path $loader)) {
        $archive = Join-Path $obj 'WebView2.zip'
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" -OutFile $archive
        Expand-Archive -LiteralPath $archive -DestinationPath $package -Force
    }
}

foreach ($dll in @($core, $loader)) {
    $signature = Get-AuthenticodeSignature -LiteralPath $dll
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,' -or
        (Get-Item -LiteralPath $dll).VersionInfo.FileVersion -ne $version) {
        throw "Expected a signed Microsoft WebView2 $version SDK file at $dll"
    }
    Copy-Item -LiteralPath $dll -Destination $out -Force
}
if ([Reflection.AssemblyName]::GetAssemblyName($core).Version.ToString() -ne $version) { throw 'Wrong SDK version' }
Copy-Item -LiteralPath (Join-Path $root 'THIRD-PARTY-NOTICES.txt') -Destination $out -Force
Copy-Item -LiteralPath (Join-Path $root 'START.txt') -Destination $out -Force
Copy-Item -LiteralPath (Join-Path $root 'PREVIEW.cmd') -Destination $out -Force

# Package the photograph once. Icons use the same artwork with a tighter frame.
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase
function Write-PngFrame($source, $stream) {
    $encoder = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($source))
    $encoder.Save($stream)
}
$asset = New-Object System.Windows.Media.Imaging.BitmapImage
$asset.BeginInit()
$asset.UriSource = [Uri](Join-Path $root 'assets\night.png')
$asset.DecodePixelWidth = 1080
$asset.CacheOption = [System.Windows.Media.Imaging.BitmapCacheOption]::OnLoad
$asset.EndInit()
$resource = Join-Path $obj 'night.jpg'
$file = [IO.File]::Create($resource)
try {
    $encoder = New-Object System.Windows.Media.Imaging.JpegBitmapEncoder
    $encoder.QualityLevel = 91
    $encoder.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($asset))
    $encoder.Save($file)
} finally { $file.Dispose() }

$icon = Join-Path $obj 'BrowseTIN.ico'
$writer = New-Object IO.BinaryWriter ([IO.File]::Create($icon))
try {
    $sizes = @(16,24,32,48,64,128,256)
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Length)
    $offset = 6 + 16 * $sizes.Length
    $images = New-Object 'System.Collections.Generic.List[byte[]]'
    foreach ($size in $sizes) {
        $drawing = New-Object System.Windows.Media.DrawingVisual
        [System.Windows.Media.RenderOptions]::SetBitmapScalingMode($drawing,'HighQuality')
        $context = $drawing.RenderOpen()
        $mask = [Windows.Media.RectangleGeometry]::new([Windows.Rect]::new(0,0,$size,$size),$size*0.22,$size*0.22)
        $context.PushClip($mask)
        $context.DrawRectangle([System.Windows.Media.Brushes]::Black,$null,[Windows.Rect]::new(0,0,$size,$size))
        $context.DrawImage($asset,[Windows.Rect]::new(-0.51*$size,-0.48*$size,$size*2.45,$size*1.63333))
        $context.Pop()
        $context.Close()
        $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
        $bitmap.Render($drawing)
        $stream = New-Object IO.MemoryStream
        Write-PngFrame $bitmap $stream
        $images.Add($stream.ToArray())
        $writer.Write([byte]($size % 256))
        $writer.Write([byte]($size % 256))
        $writer.Write([uint16]0)
        $writer.Write([uint16]1)
        $writer.Write([uint16]32)
        $writer.Write([uint32]$stream.Length)
        $writer.Write([uint32]$offset)
        $offset += $stream.Length
        $stream.Dispose()
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image) }
} finally { $writer.Dispose() }

$files = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object { $_.FullName })
$manifest = Join-Path $root 'src\App.manifest'
$common = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/warn:4','/warnaserror+',
    "/win32manifest:$manifest", "/win32icon:$icon", "/resource:$resource,night.jpg",
    "/resource:$root\src\Languages.txt,Languages.txt", '/r:System.Security.dll', '/r:Microsoft.VisualBasic.dll', '/r:System.Web.Extensions.dll', '/r:System.IO.Compression.dll',"/r:$core")
& $compiler @common /target:winexe "/out:$out\BrowseTIN.exe" @files
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test -or $EngineTest) {
    Copy-Item -LiteralPath $core,$loader -Destination $obj -Force
    $testFile = Join-Path $root 'tests\Checks.cs'
    & $compiler @common /target:exe /main:BrowseTIN.Checks "/out:$obj\Checks.exe" @files $testFile
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & "$obj\Checks.exe"
    if ($LASTEXITCODE) { throw 'Tests failed' }
    if ($EngineTest) {
        & "$obj\Checks.exe" --engine
        if ($LASTEXITCODE) { throw 'WebView2 smoke test failed' }
        & "$obj\Checks.exe" --private-engine
        if ($LASTEXITCODE) { throw 'Private WebView2 smoke test failed' }
    }
}
if ($DesktopTest) {
    Copy-Item -LiteralPath $core,$loader -Destination $obj -Force
    & $compiler @common /target:winexe /main:BrowseTIN.DesktopCheck "/out:$obj\DesktopCheck.exe" @files "$root\tests\Checks.cs" "$root\tests\DesktopCheck.cs"
    if ($LASTEXITCODE) { throw 'Desktop test compilation failed' }
}
if ($IdleTest) {
    Copy-Item -LiteralPath $core,$loader -Destination $obj -Force
    & $compiler @common /target:exe /main:BrowseTIN.Browser "/out:$obj\IdleCheck.exe" @files "$root\tests\IdleCheck.cs"
    if ($LASTEXITCODE) { throw 'Idle test compilation failed' }
    & "$obj\IdleCheck.exe"
    $result = $LASTEXITCODE
    Get-Content -LiteralPath "$obj\idle-report.txt"
    if ($result) { throw 'Startup allocated an engine or left an animation running' }
}
if ($Benchmark) {
    Copy-Item -LiteralPath $core,$loader -Destination $obj -Force
    $bench = Join-Path $root 'tests\RenderBench.cs'
    & $compiler @common /target:exe /main:BrowseTIN.Browser "/out:$obj\RenderBench.exe" @files $bench
    if ($LASTEXITCODE) { throw 'Benchmark compilation failed' }
    & "$obj\RenderBench.exe"
    if ($LASTEXITCODE) { throw 'Benchmark failed' }
}
Write-Host "Built $out\BrowseTIN.exe"
