$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath $PSScriptRoot).Parent.FullName
$exe=& "$root\build.ps1" -Target Art
& $exe $root
if($LASTEXITCODE){throw 'WPF preview render failed'}
# Last 4.17 s are off-screen frames from the actual animated waiting scene.
$filter='[0:v]trim=start=8.416666:end=12.333333,setpts=PTS-STARTPTS,fps=12,scale=560:315:flags=lanczos,setsar=1,format=rgb24[film];[1:v]trim=end_frame=50,setpts=PTS-STARTPTS,scale=560:315:flags=lanczos,setsar=1,format=rgb24[tail];[film][tail]concat=n=2:v=1:a=0,split[a][b];[a]palettegen=stats_mode=full:max_colors=144[p];[b][p]paletteuse=dither=bayer:bayer_scale=4'
& ffmpeg -v error -y -i "$root\assets\Codex.mp4" -framerate 12 -i "$root\build\tail\%03d.png" -filter_complex $filter -an -loop 0 "$root\docs\preview.gif"
if($LASTEXITCODE){throw 'GIF encoding failed'}
