#requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Check','Install','Verify','Uninstall')]
    [string]$Action='Check',
    # Integration tests redirect both the desktop and installation directory.
    [ValidatePattern('^[0-9a-f]{32}$')][string]$TestId
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 2.0
if([Environment]::OSVersion.Platform -ne 'Win32NT' -or ![Environment]::Is64BitProcess -or
   $env:PROCESSOR_ARCHITECTURE -ne 'AMD64'){throw '请使用 Windows x64 和 64 位 PowerShell。'}
$parent=[Environment]::GetFolderPath('LocalApplicationData')
$desktop=[Environment]::GetFolderPath('DesktopDirectory')
if($TestId){
    $parent=Join-Path ([IO.Path]::GetTempPath()) "AstraTest-$TestId"
    $desktop=Join-Path $parent 'Test Desktop'
    if(!(Test-Path -LiteralPath $desktop -PathType Container)){throw 'Test directory missing.'}
}
$root=Join-Path $parent 'CodexAstra'
$exe=Join-Path $root 'Astra.exe'
$link=Join-Path $desktop 'Codex Astra.lnk'
$state=Join-Path $root 'install.json'
$manager=Join-Path $root 'manage.ps1'
$config=Join-Path $root 'settings.json'
$media=Join-Path $root 'media'
$owner='CodexAstra.Windows.v1'
$assets=@('Codex.mp4','AstraHold.png','AstraPortrait.png')
$bundled=@($assets | ForEach-Object {Join-Path $root $_})
$utf8=New-Object System.Text.UTF8Encoding($false)
$defaultSettings='{"volume":0.86,"seconds":4.8,"fade":false}'
$mutex=New-Object System.Threading.Mutex($false,'Local\CodexAstraSetup')
$locked=$false

function Assert-AstraRegularPath([string]$Path){
    if(Test-Path -LiteralPath $Path){
        $entry=Get-Item -LiteralPath $Path -Force
        if($entry.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "请先检查符号链接或重解析点 $Path"}
    }
}
function Get-AstraDigest([string]$Path){
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash
}
function Assert-AstraClient {
    $release=(Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full').Release
    if($release -lt 528040){throw '请先安装 .NET Framework 4.8。'}
    if(!(Test-Path -LiteralPath "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe")){
        throw '缺少系统 C# 编译器。'
    }
    $app=Get-StartApps | Where-Object { $_.AppID -eq 'OpenAI.Codex_2p2nqsd0c76g0!App' }
    if(!$app){throw '未找到支持的商店版 Codex / ChatGPT，请先从开始菜单打开官方客户端。'}
    Write-Output "已识别 $($app.Name)  $($app.AppID)"
}
function Invoke-AstraCheck([string]$File,[string]$Mode){
    $proc=Start-Process -FilePath $File -ArgumentList $Mode -PassThru -WindowStyle Hidden -WorkingDirectory (Split-Path -Parent $File)
    try {
        if(!$proc.WaitForExit(155000)){$proc.Kill();throw "$Mode 超时。"}
        $proc.Refresh()
        if($proc.ExitCode -ne 0){throw "$Mode 失败，退出码 $($proc.ExitCode)。请参阅 INSTALL.md。"}
        Write-Output "$Mode OK"
    } finally {$proc.Dispose()}
}
function Read-AstraState {
    if(!(Test-Path -LiteralPath $state -PathType Leaf)){throw "没有找到本工具的安装记录，保留现有目录 $root"}
    $record=Get-Content -Raw -Encoding UTF8 -LiteralPath $state | ConvertFrom-Json
    if($record.owner -ne $owner){throw '此目录不属于 Codex Astra。'}
    foreach($file in @($exe,$manager)){
        $expected=if($file -eq $exe){$record.app}else{$record.manager}
        if((Get-AstraDigest $file) -ne $expected){throw "检测到文件变更，已停止操作 $file"}
    }
    # Version 1.0 did not own any of the three bundled media paths.
    if($record.PSObject.Properties['assets']){
        foreach($name in $assets){
            $path=Join-Path $root $name
            if((Get-AstraDigest $path) -ne $record.assets.$name){throw "发行素材变更，已停止操作 $path"}
        }
    }elseif($Action -in @('Check','Install')){
        foreach($file in $bundled){
            if(Test-Path -LiteralPath $file){throw "现有文件不会被覆盖 $file"}
        }
    }
    return $record
}
function Test-AstraLink($Record){
    if(!(Test-Path -LiteralPath $link -PathType Leaf)){return $false}
    $item=(New-Object -ComObject WScript.Shell).CreateShortcut($link)
    return ($item.TargetPath -eq $exe -and $item.Arguments -eq '' -and
        $item.WorkingDirectory -eq $root -and (Get-AstraDigest $link) -eq $Record.link)
}
function Confirm-AstraInstall {
    $record=Read-AstraState
    if(!(Test-AstraLink $record)){throw '桌面快捷方式缺失或已更改。'}
    Invoke-AstraCheck $exe '--check'
    Invoke-AstraCheck $exe '--verify'
    Write-Output "已验证 $link"
    Write-Output "本机程序 SHA-256  $($record.app)"
}

try {
    try{$locked=$mutex.WaitOne(0)}catch [Threading.AbandonedMutexException]{$locked=$true}
    if(!$locked){throw '另一个安装或还原任务正在运行。'}
    foreach($path in (@($root,$state,$exe,$manager,$config,$media,$link)+$bundled)){Assert-AstraRegularPath $path}
    if($Action -ne 'Uninstall'){Assert-AstraClient}
    if($Action -eq 'Check'){
        Write-Output "安装位置 $root"
        Write-Output "新增入口 $link"
        if(Test-Path -LiteralPath $state){
            $existing=Read-AstraState
            if((Test-Path -LiteralPath $link) -and !(Test-AstraLink $existing)){throw "快捷方式已修改，未覆盖 $link"}
        }else{
            if(Test-Path -LiteralPath $link){throw "桌面已有同名文件，将不会覆盖 $link"}
            if((Test-Path -LiteralPath $root) -and
               (Get-ChildItem -LiteralPath $root -Force | Where-Object {$_.Name -notin @('settings.json','media')})){
                throw "安装位置已有未知文件，未覆盖 $root"
            }
        }
        return
    }
    if($Action -eq 'Verify'){Confirm-AstraInstall;return}
    if(Get-Process -Name 'Astra' -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe }){
        throw '请等待开场结束，再重新操作。无需关闭官方客户端。'
    }
    if($Action -eq 'Uninstall'){
        if(!(Test-Path -LiteralPath $state)){Write-Output '未安装或已经移除。';return}
        $record=Read-AstraState
        if(Test-AstraLink $record){Remove-Item -LiteralPath $link}
        elseif(Test-Path -LiteralPath $link){Write-Warning "用户改过的快捷方式已保留 $link"}
        if((Test-Path -LiteralPath $config -PathType Leaf) -and
            ([IO.File]::ReadAllText($config) -ceq $defaultSettings)){Remove-Item -LiteralPath $config}
        $cache=Join-Path $root 'window.txt'
        Assert-AstraRegularPath $cache
        if((Test-Path -LiteralPath $cache -PathType Leaf) -and
            (Get-Item -LiteralPath $cache).Length -lt 160 -and
            [IO.File]::ReadAllText($cache) -match '^(-?\d+,){4}[01]$'){Remove-Item -LiteralPath $cache}
        if($record.PSObject.Properties['assets']){
            foreach($file in $bundled){Remove-Item -LiteralPath $file}
        }
        foreach($f in @($exe,$manager,$state)){Remove-Item -LiteralPath $f}
        foreach($d in @($media,$root)){
            if((Test-Path -LiteralPath $d -PathType Container) -and !(Get-ChildItem -LiteralPath $d -Force)){
                [IO.Directory]::Delete($d,$false)
            }
        }
        Write-Output '启动器已卸载。自定义配置、素材及其他文件均会保留。'
        return
    }

    if(!(Test-Path -LiteralPath "$PSScriptRoot\build.ps1")){throw '安装和更新请从完整源码目录执行。'}
    $updating=Test-Path -LiteralPath $state -PathType Leaf
    $hadLink=Test-Path -LiteralPath $link
    if($updating){
        $old=Read-AstraState
        if($hadLink -and !(Test-AstraLink $old)){throw "快捷方式已修改，未覆盖 $link"}
    }else{
        if($hadLink){throw "桌面已有同名文件，未覆盖 $link"}
        if(Test-Path -LiteralPath $root){
            # A previous uninstall may have left the user's own media and settings.
            $foreign=Get-ChildItem -LiteralPath $root -Force | Where-Object {$_.Name -notin @('settings.json','media')}
            if($foreign){throw "安装位置已有未知文件，未覆盖 $root"}
        }
    }
    $work=Join-Path ([IO.Path]::GetTempPath()) ('AstraBuild-'+[Guid]::NewGuid().ToString('N'))
    $null=[IO.Directory]::CreateDirectory($work)
    $touched=@()
    $newDirs=@()
    $success=$false
    try {
        $built=& "$PSScriptRoot\build.ps1" -OutputDirectory $work
        Invoke-AstraCheck $built '--check'
        foreach($d in @($root,$media)){
            if(!(Test-Path -LiteralPath $d)){$null=[IO.Directory]::CreateDirectory($d);$newDirs+=$d}
            elseif(!(Test-Path -LiteralPath $d -PathType Container)){throw "目标目录被文件占用 $d"}
        }
        $hadAssets=$updating -and ($null -ne $old.PSObject.Properties['assets'])
        foreach($file in (@($exe,$manager,$state)+$bundled)){
            if($updating -and ($file -notin $bundled -or $hadAssets)){[IO.File]::Copy($file,(Join-Path $work ("old-"+[IO.Path]::GetFileName($file))))}
            elseif(Test-Path -LiteralPath $file){throw "文件已存在 $file"}
        }
        foreach($file in @($exe,$manager)){
            $source=if($file -eq $exe){$built}else{$PSCommandPath}
            [IO.File]::Copy($source,$file,$updating)
            $touched+=$file
        }
        $assetHashes=@{}
        foreach($name in $assets){
            $source=Join-Path $work $name
            $dest=Join-Path $root $name
            $assetHashes[$name]=Get-AstraDigest $source
            [IO.File]::Copy($source,$dest,$hadAssets)
            $touched+=$dest
        }
        if(!(Test-Path -LiteralPath $config)){
            [IO.File]::WriteAllText($config,$defaultSettings,$utf8)
            $touched+=$config
        }
        if(!$hadLink){
            $tmpLink=Join-Path $work 'Astra.lnk'
            $shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut($tmpLink)
            $shortcut.TargetPath=$exe
            $shortcut.WorkingDirectory=$root
            $shortcut.IconLocation="$exe,0"
            $shortcut.Description='Astra 开场动画，同步打开官方客户端。空格、回车或 Esc 跳过。'
            $shortcut.Save()
            [IO.File]::Copy($tmpLink,$link,$false)
            $touched+=$link
        }
        $info=@{owner=$owner;assets=$assetHashes;app=(Get-AstraDigest $exe);manager=(Get-AstraDigest $manager);link=(Get-AstraDigest $link)}
        $next=Join-Path $work 'next.json'
        [IO.File]::WriteAllText($next,($info|ConvertTo-Json),$utf8)
        [IO.File]::Copy($next,$state,$updating)
        $touched+=$state
        Confirm-AstraInstall
        $success=$true
        Write-Output "安装成功。双击桌面 Codex Astra。还原脚本位于 $manager"
    } finally {
        if(!$success){
            [array]::Reverse($touched)
            foreach($file in $touched) {
                $original=Join-Path $work ("old-"+[IO.Path]::GetFileName($file))
                if(Test-Path -LiteralPath $original){[IO.File]::Copy($original,$file,$true)}
                elseif(Test-Path -LiteralPath $file){[IO.File]::Delete($file)}
            }
            [array]::Reverse($newDirs)
            foreach($d in $newDirs){if(!(Get-ChildItem -LiteralPath $d -Force)){[IO.Directory]::Delete($d,$false)}}
        }
        foreach($name in $assets){
            [IO.File]::Delete((Join-Path $work $name))
            [IO.File]::Delete((Join-Path $work ("old-"+$name)))
        }
        foreach($name in @('next.json','Astra.exe','Astra.lnk','old-Astra.exe','old-install.json','old-manage.ps1')){
            [IO.File]::Delete((Join-Path $work $name))
        }
        if(!(Get-ChildItem -LiteralPath $work -Force)){[IO.Directory]::Delete($work,$false)}
    }
} finally {
    if($locked){$mutex.ReleaseMutex()}
    $mutex.Dispose()
}
