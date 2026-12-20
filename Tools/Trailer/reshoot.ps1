# Films the current build of the game and cuts the 60-second trailer. See README.md.
#   .\Tools\Trailer\reshoot.ps1                        film everything, record narration, edit
#   .\Tools\Trailer\reshoot.ps1 -Shots central,defeat  refilm only those shots, then edit
#   .\Tools\Trailer\reshoot.ps1 -EditOnly              re-edit existing footage (new voice, labels or script)
param(
    [ValidateSet('campaign', 'entente', 'central', 'defeat', 'endcampaign')]
    [string[]]$Shots = @('campaign', 'entente', 'central', 'defeat', 'endcampaign'),
    [switch]$EditOnly,
    [string]$PiperDir = 'C:\Game Screenshots\voice',
    [string]$OutFile = "C:\Game Screenshots\over_the_veil_trailer_$(Get-Date -Format 'yyyyMMdd_HHmm').mp4"
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$work = Join-Path $root 'artifacts\trailer'
$raw = Join-Path $work 'raw'
$voice = Join-Path $work 'voice'
New-Item -ItemType Directory -Force $raw, $voice | Out-Null
Set-Content (Join-Path $work '.gdignore') '' # keep Godot from importing footage

if (-not $EditOnly) {
    $godot = @(
        (Get-Command godot -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source)
        'C:\Godot_dotnet\Godot_v4.8-stable_mono_win64_console.exe'
        'C:\Users\My computer\Desktop\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64\Godot_v4.8-stable_mono_win64_console.exe'
    ) | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $godot) { throw 'Godot 4.8 .NET was not found (see AGENTS.md for its expected locations).' }

    dotnet build (Join-Path $root 'OverTheVeil.csproj') --nologo -v q
    if ($LASTEXITCODE -ne 0) { throw 'The game does not build; fix that before filming.' }

    # Movie size follows the window override, so film at 1080p through a temporary override.cfg.
    $override = Join-Path $root 'override.cfg'
    if (Test-Path $override) { throw "$override already exists; move it away before filming." }
    try {
        [IO.File]::WriteAllText($override, "[display]`nwindow/size/window_width_override=1920`nwindow/size/window_height_override=1080`n")
        foreach ($shot in $Shots) {
            Write-Host "Filming $shot..."
            $log = Join-Path $raw "$shot.log"
            & $godot --path $root --fixed-fps 30 --write-movie (Join-Path $raw "$shot.avi") -- "--trailer-shot=$shot" | Out-File $log -Encoding utf8
            if ($LASTEXITCODE -ne 0 -or -not (Select-String $log -Pattern 'MARK end' -Quiet)) { throw "Filming '$shot' failed; see $log" }
        }
    }
    finally { Remove-Item $override -ErrorAction SilentlyContinue }
}

# Narration: Piper when it has been downloaded, otherwise the built-in Windows voice.
$lines = Get-Content (Join-Path $PSScriptRoot 'lines.json') -Raw -Encoding utf8 | ConvertFrom-Json
$model = Join-Path $PiperDir 'alan.onnx'
$piper = Get-ChildItem $PiperDir -Recurse -Filter piper.exe -ErrorAction SilentlyContinue | Select-Object -First 1
if ($piper -and (Test-Path $model)) {
    Write-Host 'Recording narration with Piper...'
    for ($i = 0; $i -lt $lines.Count; $i++) {
        $lines[$i] | & $piper.FullName --model $model --length_scale 1.05 --output_file (Join-Path $voice ('{0:00}.wav' -f $i))
        if ($LASTEXITCODE -ne 0) { throw "Piper failed on line $i" }
    }
}
else {
    Write-Host 'Piper not found; recording narration with the built-in Windows voice...'
    Add-Type -AssemblyName System.Speech
    $synth = New-Object System.Speech.Synthesis.SpeechSynthesizer
    try {
        for ($i = 0; $i -lt $lines.Count; $i++) {
            $synth.SetOutputToWaveFile((Join-Path $voice ('{0:00}.wav' -f $i)))
            $synth.Speak($lines[$i])
        }
    }
    finally { $synth.Dispose() }
}

node (Join-Path $PSScriptRoot 'build.js') $voice $OutFile
if ($LASTEXITCODE -ne 0) { throw 'Editing failed.' }
Write-Host "Trailer saved to $OutFile"
