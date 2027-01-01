# 安装、验证和卸载

本指南供用户和代为安装的 Codex 使用。只想了解项目时无需运行命令。用户明确要求安装后，再在用户自己的 Windows 桌面环境操作。无需关闭正在运行的客户端。v1.1.0 已包含龙娘主片、两张底图和人物动效代码。安装前确认系统可以播放 H.264 和 AAC，使用完整源码包。

## 1　取得源码

在 [正式发布页](https://github.com/lazyparty337/codex-astra-startup/releases/latest) 找到同一版本的 `codex-astra-startup-v1.1.0.zip` 和 `SHA256SUMS.txt`。文件名随版本变化。请选带版本号的附件，GitHub 自动生成的 Source code 压缩包字节不同。

在下载目录用 64 位 PowerShell 检查文件。以下以 v1.1.0 为例。请使用空的解压目录，避免覆盖其他内容。

```powershell
$zip = 'codex-astra-startup-v1.1.0.zip'
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
$expected = (Get-Content -LiteralPath .\SHA256SUMS.txt -Raw).Trim()
if ($expected -ine "$hash  $zip") { throw 'SHA-256 mismatch' }
$dest = Join-Path $env:TEMP ('AstraSource-' + [guid]::NewGuid().ToString('N'))
Expand-Archive -LiteralPath $zip -DestinationPath $dest
Set-Location -LiteralPath (Join-Path $dest 'codex-astra-startup-v1.1.0')
```

摘要用于检查下载内容是否一致，无法独立证明发布者身份。有 Git 也可直接检出正式标签，从空目录运行以下命令，跳过 ZIP 步骤。

```powershell
git clone --depth 1 --branch v1.1.0 https://github.com/lazyparty337/codex-astra-startup.git
Set-Location -LiteralPath .\codex-astra-startup
```

核实仓库及标签，阅读 `install.ps1`、`build.ps1` 和 `src`。使用普通用户权限。若组织策略禁止运行脚本或应用，请停止，不修改系统策略。若 Windows 将下载的文件标记为来自互联网，优先使用上面的 Git 方式，或在确认信任并审查后仅解除本次下载文件的锁定。

## 2　检查再安装

需要 Windows x64、64 位 Windows PowerShell 5.1 或 PowerShell 7、.NET Framework 4.8、WPF、Windows Script Host 和可交互的桌面。从包含 `install.ps1` 的目录逐步执行。以下命令的 RemoteSigned 仅用于本次 PowerShell 进程。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\install.ps1 -Action Check
```

检查应识别商店应用 `OpenAI.Codex_2p2nqsd0c76g0!App`，打印安装位置和计划新增的快捷方式。若找不到应用或出现同名文件冲突，停止并说明原因。仅在检查成功后执行安装。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\install.ps1 -Action Install
```

- 安装器调用本机 C# 编译器，在临时目录构建。写入当前用户的 `%LOCALAPPDATA%\CodexAstra` 和桌面 `Codex Astra.lnk`。不修改原版入口。再次用完整源码运行 Install 即可更新。
- 安装目录含 `Astra.exe`、`manage.ps1`、`install.json`、`settings.json` 和 `media`。实际启动后可能多出窗口位置缓存 `window.txt`。保留安装记录供检查和卸载使用。随附的 `Codex.mp4`、`AstraHold.png` 和 `AstraPortrait.png` 安装在程序旁，单独校验和卸载。
- 成功时应看到 `--check OK`、`--verify OK` 和安装成功提示，进程退出码为 0。程序检查官方入口是否可解析，静音运行开场和模拟就绪转场，核对程序、随附素材与快捷方式。失败时检查具体错误，避免强制覆盖。

## 3　使用与复查

双击桌面的 **Codex Astra**。在开场窗口有焦点时，空格、回车或 Esc 都可跳过。点击画面不会跳过。原版入口一直可用。从 v1.0.0 更新时无需先卸载。若已存在自定义视频或图片，保留原件并告知用户如何移出 `media` 以恢复龙娘版。自定义媒体和参数见 [README](README.md)。

安装后无需保留解压目录。可以随时静默复查。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "$env:LOCALAPPDATA\CodexAstra\manage.ps1" -Action Verify
```

若官方工作区已打开且没有最小化，还可验证真实窗口匹配。此项不会启动、退出或重启官方客户端。

```powershell
$p = Start-Process -FilePath "$env:LOCALAPPDATA\CodexAstra\Astra.exe" -ArgumentList '--verify-live' -WindowStyle Hidden -Wait -PassThru
$p.ExitCode
```

`0` 表示通过。以上检查无法代替用户亲自体验冷启动。向用户报告安装结果、实际检查范围和还原方法。

## 4　卸载

等开场结束后在任意目录执行一次。

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "$env:LOCALAPPDATA\CodexAstra\manage.ps1" -Action Uninstall
```

卸载器会移除自己的程序、未改动的随包素材、管理脚本、安装记录、默认配置、有效位置缓存和未改动的快捷方式。修改过的配置、用户素材及其他文件保留。若程序、随包素材或管理脚本的校验值已变更，卸载会停止，请先核对变更来源。

## 排查

| 现象或退出码 | 处理 |
|---|---|
| 未找到商店应用、5 | 从开始菜单正常打开官方客户端，检查应用标识。单装 CLI 无法使用 |
| 2、8 | 主片或底图不完整，请重新核对发行包 |
| 3、4 | 检查图形环境、H.264 和 AAC 解码支持。确认在已登录的本机桌面，等其他开场结束后单独复查 |
| 7、9 | 检查视频是否能由 Windows 解码，暂时移出自定义媒体后验证默认动画 |
| 10、12 | 等官方工作区可见且未最小化后复查。客户端版本和控件布局可能影响判断 |
| 11 | 系统未能切换鼠标穿透，先使用官方入口 |
| 快捷方式冲突 | 保留原文件，确认用途后由用户决定是否改名，勿自动替换 |
