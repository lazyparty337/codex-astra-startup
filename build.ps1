[CmdletBinding()]
param([string]$OutputDirectory, [ValidateSet('App','Art','Test')] [string]$Target='App')
$ErrorActionPreference='Stop'
if(!$OutputDirectory){$OutputDirectory=Join-Path $PSScriptRoot 'build'}
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $fx 'csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw '需要 Windows x64 和 .NET Framework 4.8。'}
$refs=@('WindowsBase','PresentationCore','PresentationFramework','UIAutomationClient','UIAutomationTypes') |
    ForEach-Object { "/reference:$fx\WPF\$_.dll" }
$files=@('AstraLauncher','AstraScene','AstraPortrait','AstraTail','ShellLayout','SplashPlacement','CodexReady') |
    ForEach-Object { Join-Path $PSScriptRoot "src\$_.cs" }
$compiler=@('/nologo','/codepage:65001','/platform:x64','/optimize+','/reference:System.Xaml.dll',
    '/reference:System.Web.Extensions.dll',"/win32manifest:$PSScriptRoot\src\app.manifest")
switch ($Target) {
    App  { $name='Astra'; $compiler+='/target:winexe'; $compiler+="/win32icon:$PSScriptRoot\src\Astra.ico" }
    Art  { $name='Render'; $compiler+='/main:Render'; $files+=Join-Path $PSScriptRoot 'tools\Render.cs' }
    Test { $name='Regression'; $compiler+='/main:Regression'; $files+=Join-Path $PSScriptRoot 'tests\Regression.cs' }
}
$folder=[IO.Directory]::CreateDirectory($OutputDirectory)
$exe=Join-Path $folder.FullName "$name.exe"
& $csc @compiler @refs "/out:$exe" @files | Out-Host
if($LASTEXITCODE -ne 0){throw "编译失败，退出码 $LASTEXITCODE"}
# All three files are required. Use the same layout for development and installation.
foreach($asset in 'Codex.mp4','AstraHold.png','AstraPortrait.png'){
    $inputPath=Join-Path "$PSScriptRoot\assets" $asset
    $targetPath=Join-Path $folder.FullName $asset
    if(!(Test-Path -LiteralPath $inputPath -PathType Leaf)){throw "缺少发行素材 $asset"}
    if($inputPath -ne $targetPath){[IO.File]::Copy($inputPath,$targetPath,$true)}
}
Write-Output $exe
