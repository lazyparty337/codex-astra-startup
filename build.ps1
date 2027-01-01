[CmdletBinding()]
param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'build'), [ValidateSet('App','Art','Test')] [string]$Target='App')
$ErrorActionPreference='Stop'
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc=Join-Path $fx 'csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw '需要 Windows x64 和 .NET Framework 4.8。'}
$refs=@('WindowsBase','PresentationCore','PresentationFramework','UIAutomationClient','UIAutomationTypes') |
    ForEach-Object { "/reference:$fx\WPF\$_.dll" }
$files=@('AstraLauncher','Orbit','Stage','SplashPlacement','CodexReady') |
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
Write-Output $exe
