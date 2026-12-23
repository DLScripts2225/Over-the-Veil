# Plays the 16 against 16 test battle at 1x speed with no frame cap, films it, and records every frame's cost.
#   .\Tools\Perf\run_perf_capture.ps1                     the whole battle, filmed
#   .\Tools\Perf\run_perf_capture.ps1 -Name x -NoVideo    without the screen recorder, which costs a little speed itself
#   .\Tools\Perf\run_perf_capture.ps1 -Name x -Ablate 60  what each effect costs the GPU, on a battle frozen after 60 s
#   -Tests 'soldiers,MSAA' with -Ablate runs only the effect tests whose names contain one of these
#   -NoVideo -Look 'fr_cuirassiers,gb_mistwalkers' only takes a close-up of each of these units
#   -SkipBuild reuses the optimised build of the run before
# Results go to artifacts/perf_capture/NAME; read them with: python Tools/Perf/analyse.py artifacts/perf_capture/NAME
# Leave the computer alone meanwhile: the film is of the top left 1920 x 1080 of the main screen.
param([string]$Name = 'battle', [switch]$NoVideo, [int]$Ablate = 0, [int]$Seconds = 0, [switch]$SkipBuild, [string]$Tests = '', [string]$Look = '')
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$out = Join-Path $root "artifacts\perf_capture\$Name"
New-Item -ItemType Directory -Force $out | Out-Null
Set-Content (Join-Path $root 'artifacts\perf_capture\.gdignore') ''

$godot = @(
    (Get-Command godot -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source)
    'C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe'
    'C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'
) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
if (-not $godot) { throw 'Godot 4.8 .NET was not found (see AGENTS.md for its expected locations).' }

# Optimised C#, as in an exported game; otherwise the script timings would be those of a debug build.
if (-not $SkipBuild) {
    dotnet build (Join-Path $root 'OverTheVeil.csproj') --nologo -v q -p:Optimize=true --no-incremental | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'The game does not build.' }
}

$log = Join-Path $out 'game.log'
$options = @('--path', "`"$root`"", '--resolution', '1920x1080', '--position', '0,0', '--disable-vsync', '--', '--capture-perf-battle', "--perf-out=$Name")
if ($Ablate) { $options += "--perf-ablate=$Ablate" }
if ($Tests) { $options += "--perf-tests=`"$Tests`"" }
if ($Look) { $options += "--perf-look=$Look" }
if ($Seconds) { $options += "--perf-seconds=$Seconds" }
$game = Start-Process $godot -ArgumentList $options -RedirectStandardOutput $log -RedirectStandardError (Join-Path $out 'game.err.log') -PassThru -NoNewWindow
$null = $game.Handle # keeps the exit code readable

$film = $null
if (-not $NoVideo -and -not $Ablate) {
    while (-not $game.HasExited -and -not (Select-String $log -Pattern '\[Perf\] READY' -Quiet)) { Start-Sleep -Milliseconds 200 }
    $info = New-Object Diagnostics.ProcessStartInfo 'ffmpeg'
    $raw = Join-Path $out 'battle_raw.mkv'
    # Intel's encoder leaves the graphics card and nearly all of the processor to the game; other machines use Windows' own.
    $encoder = if (Get-CimInstance Win32_VideoController | Where-Object Name -Match 'Intel') { 'h264_qsv' } else { 'h264_mf' }
    $info.Arguments = "-y -hide_banner -loglevel warning -f lavfi -i ddagrab=output_idx=0:framerate=60:video_size=1920x1080:offset_x=0:offset_y=0:draw_mouse=0 -vf hwdownload,format=bgra,format=nv12 -c:v $encoder -bf 0 -b:v 16M -maxrate 24M `"$raw`""
    $info.UseShellExecute = $false
    $info.RedirectStandardInput = $true
    $filmedFrom = [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() / 1000
    $film = [Diagnostics.Process]::Start($info)
}
$game.WaitForExit()
if ($film) {
    if (-not $film.HasExited) { $film.StandardInput.Write('q'); $film.StandardInput.Close(); $film.WaitForExit() }
    ffmpeg -y -hide_banner -loglevel error -i (Join-Path $out 'battle_raw.mkv') -c copy -movflags +faststart (Join-Path $out 'battle.mp4')
    if ($LASTEXITCODE -eq 0) { Remove-Item (Join-Path $out 'battle_raw.mkv') } else { Write-Warning 'There is no film: the recorder failed.' }
    Set-Content (Join-Path $out 'filmed_from.txt') $filmedFrom
}
Select-String $log -Pattern '\[Perf\]' | ForEach-Object Line
"Exit code $($game.ExitCode)"
