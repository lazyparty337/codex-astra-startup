#requires -Version 5.1
param([switch]$Integration,[switch]$Live)
$ErrorActionPreference='Stop'
$root=(Get-Item -LiteralPath $PSScriptRoot).Parent.FullName
$app=& "$root\build.ps1"
$tests=& "$root\build.ps1" -Target Test
& $tests
if($LASTEXITCODE){throw 'Off-screen tests failed'}
$modes=@('--verify','--verify-wait')
if($Live){$modes+='--verify-live'}
foreach($mode in $modes){
    $p=Start-Process -FilePath $app -ArgumentList $mode -WindowStyle Hidden -PassThru
    if(!$p.WaitForExit(55000)){$p.Kill();throw "Timeout $mode"}
    $p.Refresh()
    if($p.ExitCode -ne 0){throw "$mode returned $($p.ExitCode)"}
    Write-Output "PASS $mode"
}
if(!$Integration){return}
$id=[Guid]::NewGuid().ToString('N')
$temp=Join-Path ([IO.Path]::GetTempPath()) "AstraTest-$id"
$desk=Join-Path $temp 'Test Desktop'
$folder=Join-Path $temp 'CodexAstra'
$lnk=Join-Path $desk 'Codex Astra.lnk'
$inst=Join-Path $root 'install.ps1'
$manage=Join-Path $folder 'manage.ps1'
$cfg=Join-Path $folder 'settings.json'
$media=Join-Path $folder 'media'
$null=New-Item -ItemType Directory -Path $desk
Write-Output "Isolated directory $temp"
# Reserve a name belonging to somebody else. The installer must not replace it.
[IO.File]::WriteAllText($lnk,'sentinel')
$blocked=$false
try {& $inst -Action Install -TestId $id} catch {$blocked=$true}
if(!$blocked -or [IO.File]::ReadAllText($lnk) -ne 'sentinel'){throw 'Shortcut conflict'}
Remove-Item -LiteralPath $lnk
& $inst -Action Install -TestId $id
foreach($asset in 'Codex.mp4','AstraHold.png','AstraPortrait.png'){
    $installed=Join-Path $folder $asset
    if((Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath "$root\assets\$asset").Hash){throw "Incorrect media $asset"}
}
$note=Join-Path $media 'keep.txt'
[IO.File]::WriteAllText($note,'keep me')
[IO.File]::WriteAllText($cfg,'{"seconds":3,"fade":true}')
$hash=(Get-FileHash -LiteralPath $cfg).Hash
& $inst -Action Install -TestId $id
& $manage -Action Uninstall -TestId $id
& $inst -Action Uninstall -TestId $id
foreach($asset in 'Codex.mp4','AstraHold.png','AstraPortrait.png'){
    if(Test-Path -LiteralPath (Join-Path $folder $asset)){throw "Unexpected media $asset"}
}
if((Test-Path -LiteralPath $lnk) -or (Test-Path -LiteralPath $manage) -or
   (Test-Path -LiteralPath (Join-Path $folder 'Astra.exe')) -or
   $hash -ne (Get-FileHash -LiteralPath $cfg).Hash -or [IO.File]::ReadAllText($note) -ne 'keep me'){
    throw 'Restore failed'
}
& $inst -Action Check -TestId $id
Remove-Item -LiteralPath $note,$cfg
foreach($d in @($media,$desk,$folder,$temp)){[IO.Directory]::Delete($d,$false)}
Write-Output 'PASS: conflict, install, update, uninstall, repeated uninstall, media preservation'
