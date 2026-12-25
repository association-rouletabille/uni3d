# Exports the game to build/, replacing any previous build.
# It builds for the system it runs on (Windows, Linux or macOS): Native AOT can't compile for another one.
#
#   ./build.ps1            Release: C# compiled to machine code (Native AOT)
#   ./build.ps1 --debug    Debug: regular .NET with debug symbols, plus a console launcher

# No [CmdletBinding()]: it would reserve -Debug for PowerShell itself.
param([switch]$Debug)

$ErrorActionPreference = 'Stop'

# PowerShell only knows -Debug; "--debug" arrives as a plain argument.
foreach ($arg in $args) {
    if ($arg -eq '--debug') { $Debug = $true }
    else { throw "Unknown argument '$arg'. Usage: ./build.ps1 [--debug]" }
}

$game = Join-Path $PSScriptRoot 'game'
$build = Join-Path $PSScriptRoot 'build'
$mode = if ($Debug) { 'debug' } else { 'release' }

# $output is what Godot exports, and $expected what must be in build/ afterwards. The presets are in game/export_presets.cfg.
if ($IsLinux) {
    $godot = 'Godot_v4.8-stable_mono_linux.x86_64'
    $preset = 'Linux'
    $output = 'Uni3D.x86_64'
    $library = if ($Debug) { 'Uni3D.dll' } else { 'Uni3D.so' }
    $expected = $output, 'Uni3D.pck', "data_Uni3D_linuxbsd_x86_64/$library"
}
elseif ($IsMacOS) {
    $godot = 'Godot'
    $preset = 'macOS'
    $output = 'Uni3D.app'
    $library = if ($Debug) { 'Uni3D.dll' } else { 'Uni3D.dylib' }
    $resources = "$output/Contents/Resources"
    # One app for both kinds of Mac: each has its own C# code.
    $expected = "$output/Contents/MacOS/Uni3D", "$resources/Uni3D.pck",
        "$resources/data_Uni3D_macos_arm64/$library", "$resources/data_Uni3D_macos_x86_64/$library"
}
else {
    # Not $IsWindows: Windows PowerShell doesn't have it.
    $godot = 'Godot_v4.8-stable_mono_win64'
    $preset = 'Windows Desktop'
    $output = 'Uni3D.exe'
    $expected = $output, 'Uni3D.pck', 'data_Uni3D_windows_x86_64/Uni3D.dll'
}

if (-not (Get-Command $godot -ErrorAction SilentlyContinue)) {
    throw "$godot not found. Install Godot (see README.md), then open a new terminal."
}

if (Test-Path $build) { Remove-Item -Recurse -Force $build }
New-Item -ItemType Directory $build | Out-Null

$oldPath = $env:PATH
$oldNodeReuse = $env:MSBUILDDISABLENODEREUSE
try {
    if ($preset -eq 'Windows Desktop') {
        # Native AOT needs vswhere.exe to find the C++ linker.
        $env:PATH += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
    }
    # Don't leave background .NET build processes running.
    $env:MSBUILDDISABLENODEREUSE = '1'

    Write-Host "Building Uni3D for $preset ($mode)..."
    # Wait for Godot itself only. On Windows, its _console.exe, like Start-Process -Wait, also waits for the
    # processes it leaves behind, and the C++ linker's telemetry helper (vctip.exe) lingers for minutes.
    $process = Start-Process $godot -NoNewWindow -PassThru -ArgumentList @(
        '--headless', '--path', "`"$game`"", "--export-$mode", "`"$preset`"", "`"$(Join-Path $build $output)`"")
    $null = $process.Handle # Windows PowerShell loses the exit code without this.
    $process.WaitForExit()
    $exitCode = $process.ExitCode
}
finally {
    $env:PATH = $oldPath
    $env:MSBUILDDISABLENODEREUSE = $oldNodeReuse
}

if ($exitCode -ne 0) { throw "Export failed (exit code $exitCode): see the log above." }

# Godot reports success even when the C# build fails, so check that its output is there.
foreach ($file in $expected) {
    if (-not (Test-Path (Join-Path $build $file))) { throw "Build failed, build/$file is missing: see the log above." }
}

$size = (Get-ChildItem $build -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Done ({0}, {1:N0} MB): {2}" -f $mode, $size, (Join-Path $build $output)) -ForegroundColor Green
