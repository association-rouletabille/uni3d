# Films all the tricks into screenshots/tricks.mp4, replacing the previous one. See docs/video.md.
#
#   ./video/film.ps1                       The video
#   ./video/film.ps1 -Preview              Only pictures of it, every 0.5 s: screenshots/tricks_preview.png
#   ./video/film.ps1 -Preview -Every 0.1   Same, every 0.1 s

param([switch]$Preview, [double]$Every = 0.5)

$ErrorActionPreference = 'Stop'

# In the order of the video. Add new tricks here.
$tricks = @(
    @{ Key = 'I'; Name = 'Idle' }
    @{ Key = 'H'; Name = 'Hop' }
    @{ Key = 'S'; Name = 'Sad' }
    @{ Key = 'E'; Name = 'Excited' }
    @{ Key = 'P'; Name = 'Puzzled' }
    @{ Key = 'D'; Name = 'Dizzy' }
    @{ Key = 'B'; Name = 'Hard brake' }
)
$notTricks = @('R')   # other keys of the commands panel
$fps = 60
$atOnce = 4   # tricks filmed at the same time

$godot = 'Godot_v4.8-stable_mono_win64'
$repo = Split-Path $PSScriptRoot
$screenshots = Join-Path $repo 'screenshots'
$work = Join-Path ([IO.Path]::GetTempPath()) 'uni3d_video'   # kept, to build faster next time
$project = Join-Path $work 'game'
$takes = Join-Path $work "takes_$(Get-Date -Format 'yyyyMMdd_HHmmss')"

if ($PSVersionTable.PSVersion.Major -lt 7) { throw 'This script needs PowerShell 7 (pwsh).' }
foreach ($tool in $godot, 'dotnet', 'ffmpeg') {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) { throw "$tool not found. See docs/video.md." }
}

# The commands panel of the game lists all the keys.
$panel = Get-Content -Raw (Join-Path $repo 'game/scenes/ui/commands.tscn')
foreach ($match in [regex]::Matches($panel, 'text = "(\w)"')) {
    $key = $match.Groups[1].Value
    if ($key -notin $tricks.Key + $notTricks) { Write-Warning "Key $key of the commands panel is not in the video: add it to film.ps1." }
}

# Runs Godot once per trick, several at a time.
function Invoke-Pass([string]$pass, [string[]]$options, [int]$seconds) {
    Write-Host "$pass..."
    $failures = 0..($tricks.Count - 1) | ForEach-Object -ThrottleLimit $atOnce -Parallel {
        $trick = ($using:tricks)[$_]
        $take = Join-Path $using:takes $_
        $log = "$take-$using:pass"
        $options = $using:options | ForEach-Object { $_.Replace('{take}', $take) }
        $arguments = @('--path', "`"$using:project`"", '--fixed-fps', $using:fps, '--disable-vsync') + $options +
            @('res://video.tscn', '--', $using:pass, $trick.Key, "`"$($trick.Name)`"", "`"$take.txt`"")
        if ($using:pass -eq 'preview') {
            New-Item -ItemType Directory $take | Out-Null
            $arguments += "`"$take`"", ([double]$using:Every).ToString([cultureinfo]::InvariantCulture)
        }
        $process = Start-Process $using:godot $arguments -PassThru -RedirectStandardOutput "$log.log" -RedirectStandardError "$log.err"
        $null = $process.Handle   # needed to get the exit code
        if (-not $process.WaitForExit($using:seconds * 1000)) {
            $process.Kill()
            "$($trick.Name): still running after $using:seconds s. $(Get-Content -Raw "$log.err")"
        }
        elseif ($process.ExitCode -ne 0) { "$($trick.Name): exit code $($process.ExitCode). $(Get-Content -Raw "$log.err")" }
    }
    if ($failures) { throw "The pass '$pass' failed.`n$($failures -join "`n")" }
}

# ---- A copy of the game, plus the recorder

Write-Host 'Building...'
robocopy (Join-Path $repo 'game') $project /MIR /XD .godot bin obj /NJH /NJS /NDL /NFL /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "Could not copy the game (robocopy: $LASTEXITCODE)." }
foreach ($file in 'Video.cs', 'video.tscn', 'override.cfg') { Copy-Item (Join-Path $PSScriptRoot $file) $project }
$log = dotnet build (Join-Path $project 'Uni3D.csproj') -c Debug -tl:off -nologo
if ($LASTEXITCODE -ne 0) { throw "Build failed.`n$($log -join "`n")" }
New-Item -ItemType Directory $takes, $screenshots -Force | Out-Null

# ---- Where each trick happens, and does it fit?

Invoke-Pass 'rehearse' @('--headless') 60
Invoke-Pass 'measure' @('--headless') 60
$room = foreach ($i in 0..($tricks.Count - 1)) {
    foreach ($line in (Get-Content (Join-Path $takes "$i-measure.log")) -like 'room;*') {
        $view, $sides = $line.Split(';')[1..5]
        $left, $right, $top, $bottom = $sides | ForEach-Object { [double]::Parse($_, [cultureinfo]::InvariantCulture) }
        [pscustomobject]@{ View = $view; Trick = $tricks[$i].Name; Left = $left; Right = $right; Top = $top; Bottom = $bottom }
    }
}
Write-Host 'Room left around each trick, in % of the height of the view:'
$room | Sort-Object View -Stable | Format-Table | Out-String | Write-Host
if (@($room).Count -ne 3 * $tricks.Count) { throw "Some measures are missing: see the logs in $takes." }
$cut = $room | Where-Object { ($_.Left, $_.Right, $_.Top, $_.Bottom | Measure-Object -Minimum).Minimum -lt 0 }
if ($cut) {
    $names = ($cut | ForEach-Object { "$($_.Trick) ($($_.View))" }) -join ', '
    throw "Cut off: $names. See 'When a trick doesn't fit' in docs/video.md."
}

# ---- Pictures only

if ($Preview) {
    Invoke-Pass 'preview' @('--resolution', '1920x1080') 300
    $pictures = @(0..($tricks.Count - 1) | ForEach-Object { Get-ChildItem (Join-Path $takes $_) -Filter *.jpg | Sort-Object Name })
    $list = Join-Path $takes 'pictures.txt'
    $pictures | ForEach-Object { "file '$($_.FullName.Replace('\', '/'))'" } | Set-Content $list
    $output = Join-Path $screenshots 'tricks_preview.png'
    $rows = [Math]::Ceiling($pictures.Count / 8)
    ffmpeg -v error -y -f concat -safe 0 -i $list -vf "scale=480:-1,tile=8x$rows" -frames:v 1 -update 1 $output
    if ($LASTEXITCODE -ne 0) { throw 'ffmpeg failed.' }
    Remove-Item -Recurse -Force $takes
    Write-Host "Done: $output" -ForegroundColor Green
    return
}

# ---- The video

Invoke-Pass 'film' @('--resolution', '1920x1080', '--write-movie', '"{take}.avi"') 900

Write-Host 'Encoding...'
$list = Join-Path $takes 'takes.txt'
0..($tricks.Count - 1) | ForEach-Object { "file '$_.avi'" } | Set-Content $list
$encoded = Join-Path $takes 'tricks.mp4'
ffmpeg -v error -y -f concat -safe 0 -i $list -an -vf 'scale=out_color_matrix=bt709:out_range=tv,format=yuv420p' `
    -c:v libx264 -preset medium -crf 16 -colorspace bt709 -color_primaries bt709 -color_trc bt709 -movflags +faststart $encoded
if ($LASTEXITCODE -ne 0) { throw 'ffmpeg failed.' }
$output = Join-Path $screenshots 'tricks.mp4'
Move-Item -Force $encoded $output
Remove-Item -Recurse -Force $takes   # large
Write-Host ('Done ({0:N0} MB): {1}' -f ((Get-Item $output).Length / 1MB), $output) -ForegroundColor Green
