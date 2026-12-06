# Rebuilds the pet from src/ using the C# compiler that ships with .NET Framework.
# No SDK required: Windows already has csc.exe and .NET Framework 4.8.

param(
    [switch]$Run,
    [switch]$ToolsOnly,
    [switch]$Test
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
$wpf = Join-Path $fx 'WPF'
$tools = Join-Path $root 'tools'

if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}
New-Item -ItemType Directory -Force -Path $tools | Out-Null

function Invoke-Csc {
    param([string[]]$Arguments)
    & $csc /nologo /platform:anycpu /codepage:65001 @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "csc failed with exit code $LASTEXITCODE"
    }
}

# Compile in the project root, then move the finished binary into place. csc's
# temporary Win32 resource step can reject a non-ASCII tools/ subdirectory.
function Move-WithRetry {
    param([string]$Source, [string]$Destination)
    for ($attempt = 1; $attempt -le 8; $attempt++) {
        try {
            Write-Host ("move: [{0}] -> [{1}] exists={2}" -f $Source, $Destination, [IO.File]::Exists($Source))
            (New-Object IO.FileInfo($Source)).MoveTo($Destination)
            return
        } catch {
            if ($attempt -eq 8) {
                throw
            }
            Start-Sleep -Milliseconds 350
        }
    }
}

function Install-Built {
    param([string]$Name, [string]$Destination)
    $staged = Join-Path $root ".build-$Name"
    $target = if (Test-Path -LiteralPath $Destination -PathType Container) {
        Join-Path $Destination $Name
    } else {
        $Destination
    }
    $targetFull = [IO.Path]::GetFullPath($target)
    $rootFull = [IO.Path]::GetFullPath($root)
    if (-not $targetFull.StartsWith($rootFull, [StringComparison]::OrdinalIgnoreCase)) {
        throw "unsafe build output path: $targetFull"
    }

    $backup = "$target.last-build"
    if (Test-Path -LiteralPath $backup) {
        [IO.File]::Delete($backup)
    }
    if (Test-Path -LiteralPath $target) {
        Move-WithRetry $target $backup
    }
    try {
        Move-WithRetry $staged $target
    } catch {
        if ((Test-Path -LiteralPath $backup) -and -not (Test-Path -LiteralPath $target)) {
            Move-WithRetry $backup $target
        }
        throw "Could not install $Name. Close the running pet and try again. $($_.Exception.Message)"
    }
}

Invoke-Csc @(
    '/target:exe', "/out:$root\.build-DbCheck.exe",
    "$root\src\UsageSource.cs", "$root\src\DbCheck.cs", "$root\src\UsageExport.cs",
    "$root\src\AppPaths.cs", "$root\src\PeakClock.cs", "$root\src\HolidayCalendar.cs"
)
Install-Built 'DbCheck.exe' $tools
Write-Host "built tools\DbCheck.exe"

Invoke-Csc @(
    '/target:exe', "/out:$root\.build-ChatProbe.exe",
    '/main:WhaleGirl.ChatProbe',
    '/r:System.Web.Extensions.dll',
    "$root\src\UsageSource.cs", "$root\src\HttpJson.cs",
    "$root\src\AppPaths.cs", "$root\src\PeakClock.cs", "$root\src\HolidayCalendar.cs",
    "$root\src\ChatClient.cs", "$root\src\BalanceClient.cs", "$root\src\ChatProbe.cs"
)
Install-Built 'ChatProbe.exe' $tools
Write-Host "built tools\ChatProbe.exe"

Invoke-Csc @(
    '/target:exe', "/out:$root\.build-SelfTest.exe",
    '/main:WhaleGirl.SelfTest',
    "$root\src\UsageSource.cs", "$root\src\UsageExport.cs",
    "$root\src\AppPaths.cs", "$root\src\PeakClock.cs", "$root\src\HolidayCalendar.cs",
    "$root\src\SelfTest.cs"
)
Install-Built 'SelfTest.exe' $tools
Write-Host "built tools\SelfTest.exe"

if (-not $ToolsOnly) {
    Invoke-Csc @(
        '/target:winexe',
        "/out:$root\.build-WhaleGirlPet.exe",
        "/win32icon:$root\assets\app.ico",
        "/win32manifest:$root\app.manifest",
        "/r:$wpf\PresentationFramework.dll",
        "/r:$wpf\PresentationCore.dll",
        "/r:$wpf\WindowsBase.dll",
        "/r:$fx\System.Xaml.dll",
        '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll',
        '/r:System.Web.Extensions.dll',
        '/main:WhaleGirl.Program',
        "$root\src\UsageSource.cs",
        "$root\src\Palette.cs",
        "$root\src\PeakClock.cs",
        "$root\src\AppPaths.cs",
        "$root\src\HolidayCalendar.cs",
        "$root\src\UsageExport.cs",
        "$root\src\DetailsWindow.cs",
        "$root\src\Memory.cs",
        "$root\src\HttpJson.cs",
        "$root\src\ChatClient.cs",
        "$root\src\BalanceClient.cs",
        "$root\src\InteractionOptions.cs",
        "$root\src\Tone.cs",
        "$root\src\SettingsWindow.cs",
        "$root\src\ChatWindow.cs",
        "$root\src\PetApp.cs"
    )
    Install-Built 'WhaleGirlPet.exe' $root
    Write-Host "built WhaleGirlPet.exe"

    Invoke-Csc @(
        '/target:exe',
        "/out:$root\.build-RenderHarness.exe",
        '/main:WhaleGirl.RenderHarness',
        "/r:$wpf\PresentationFramework.dll",
        "/r:$wpf\PresentationCore.dll",
        "/r:$wpf\WindowsBase.dll",
        "/r:$fx\System.Xaml.dll",
        '/r:System.Drawing.dll',
        '/r:System.Windows.Forms.dll',
        '/r:System.Web.Extensions.dll',
        "$root\src\UsageSource.cs",
        "$root\src\Palette.cs",
        "$root\src\PeakClock.cs",
        "$root\src\AppPaths.cs",
        "$root\src\HolidayCalendar.cs",
        "$root\src\UsageExport.cs",
        "$root\src\DetailsWindow.cs",
        "$root\src\Memory.cs",
        "$root\src\HttpJson.cs",
        "$root\src\ChatClient.cs",
        "$root\src\BalanceClient.cs",
        "$root\src\InteractionOptions.cs",
        "$root\src\Tone.cs",
        "$root\src\SettingsWindow.cs",
        "$root\src\ChatWindow.cs",
        "$root\src\PetApp.cs",
        "$root\src\RenderHarness.cs"
    )
    Install-Built 'RenderHarness.exe' $tools
    Write-Host "built tools\RenderHarness.exe"
}

if ($Test) {
    & (Join-Path $tools 'SelfTest.exe')
    if ($LASTEXITCODE -ne 0) {
        throw "self-test failed"
    }
}

if ($Run) {
    Start-Process -FilePath (Join-Path $root 'WhaleGirlPet.exe') -WorkingDirectory $root
}