$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath $PSScriptRoot).Parent.FullName
$exe=& "$root\build.ps1" -Target Art
& $exe $root
if($LASTEXITCODE){throw 'WPF preview render failed'}
& ffmpeg -v error -y -framerate 15 -i "$root\build\frames\%03d.png" -filter_complex "split[a][b];[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=3" -loop 0 "$root\docs\preview.gif"
if($LASTEXITCODE){throw 'GIF encoding failed'}
