# Exports the Windows game to build/, replacing any previous build.
#
#   ./build.ps1            Release: C# compiled to machine code (Native AOT)
#   ./build.ps1 --debug    Debug: regular .NET with debug symbols, plus Uni3D.console.exe

# No [CmdletBinding()]: it would reserve -Debug for PowerShell itself.
param([switch]$Debug)

$ErrorActionPreference = 'Stop'

# PowerShell only knows -Debug; "--debug" arrives as a plain argument.
foreach ($arg in $args) {
    if ($arg -eq '--debug') { $Debug = $true }
    else { throw "Unknown argument '$arg'. Usage: ./build.ps1 [--debug]" }
}

$godot = 'Godot_v4.8-stable_mono_win64'
$game = Join-Path $PSScriptRoot 'game'
$build = Join-Path $PSScriptRoot 'build'
$mode = if ($Debug) { 'debug' } else { 'release' }

if (-not (Get-Command $godot -ErrorAction SilentlyContinue)) {
    throw "$godot not found. Install Godot (see README.md), then open a new terminal."
}

if (Test-Path $build) { Remove-Item -Recurse -Force $build }
New-Item -ItemType Directory $build | Out-Null

$oldPath = $env:Path
$oldNodeReuse = $env:MSBUILDDISABLENODEREUSE
try {
    # Native AOT needs vswhere.exe to find the C++ linker.
    $env:Path += ";${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer"
    # Don't leave background .NET build processes running.
    $env:MSBUILDDISABLENODEREUSE = '1'

    Write-Host "Building Uni3D ($mode)..."
    # Wait for Godot itself only. Its _console.exe, like Start-Process -Wait, also waits for the
    # processes it leaves behind, and the C++ linker's telemetry helper (vctip.exe) lingers for minutes.
    $process = Start-Process $godot -NoNewWindow -PassThru -ArgumentList @(
        '--headless', '--path', "`"$game`"", "--export-$mode", '"Windows Desktop"', "`"$(Join-Path $build 'Uni3D.exe')`"")
    $null = $process.Handle # Windows PowerShell loses the exit code without this.
    $process.WaitForExit()
    $exitCode = $process.ExitCode
}
finally {
    $env:Path = $oldPath
    $env:MSBUILDDISABLENODEREUSE = $oldNodeReuse
}

if ($exitCode -ne 0) { throw "Export failed (exit code $exitCode): see the log above." }

# Godot reports success even when the C# build fails, so check that its output is there.
foreach ($file in 'Uni3D.exe', 'Uni3D.pck', 'data_Uni3D_windows_x86_64/Uni3D.dll') {
    if (-not (Test-Path (Join-Path $build $file))) { throw "Build failed, build/$file is missing: see the log above." }
}

$size = (Get-ChildItem $build -Recurse -File | Measure-Object Length -Sum).Sum / 1MB
Write-Host ("Done ({0}, {1:N0} MB): {2}" -f $mode, $size, (Join-Path $build 'Uni3D.exe')) -ForegroundColor Green
