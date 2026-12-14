# Downloads free CC0 2K PBR terrain textures from Poly Haven into Assets/Textures/Terrain/
# Usage: powershell -ExecutionPolicy Bypass -File Tools\AssetPipeline\download_pbr_textures.ps1
$ErrorActionPreference = "Stop"

$outDir = Join-Path $PSScriptRoot "..\..\Assets\Textures\Terrain"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

function Get-PolyHavenPbr($assetId, $prefix) {
    Write-Host "Fetching Poly Haven CC0 asset '$assetId'..."
    $api = Invoke-RestMethod -Uri "https://api.polyhaven.com/files/$assetId"
    $diffUrl = $api.Diffuse."2k".png.url
    if (-not $diffUrl) { $diffUrl = $api.Diffuse."2k".jpg.url }
    $normUrl = $api.nor_gl."2k".png.url
    if (-not $normUrl) { $normUrl = $api.nor_gl."2k".jpg.url }

    $aPath = Join-Path $outDir "${prefix}_albedo.png"
    $nPath = Join-Path $outDir "${prefix}_normal.png"
    Invoke-WebRequest -Uri $diffUrl -OutFile $aPath
    Invoke-WebRequest -Uri $normUrl -OutFile $nPath
    Write-Host "Saved $aPath and $nPath"
}

Get-PolyHavenPbr "brown_mud_02" "mud"
Get-PolyHavenPbr "forest_ground_04" "grass"
Write-Host "Done! Battlefield terrain shader will auto-load these 2K CC0 PBR textures on next launch."
