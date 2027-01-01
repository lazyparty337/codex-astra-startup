# Codex Astra

**给 Windows 商店版 Codex 的开场动画。** 双击桌面的 **Codex Astra**，星轨开始转动，官方客户端同时加载。工作区就绪后，光圈向外展开，露出真实窗口。

![Astra 默认开场，由 WPF 实时绘制](docs/preview.gif)

*上图循环演示默认开场。实际启动只播一次，等待时星轨继续转动。*

## 把这句话复制给自己的 Codex

```text
请检查 https://github.com/lazyparty337/codex-astra-startup 的最新正式版，阅读 README 和 INSTALL.md 并审查脚本。如果我的 Windows 电脑兼容，请帮我安装默认开场动画，保留原版入口，完成静默验证，告诉我从哪里启动以及如何卸载。不要关闭当前客户端。
```

[下载正式版源码包](https://github.com/lazyparty337/codex-astra-startup/releases/latest) · [安装和还原](INSTALL.md) · [实现原理](docs/architecture.md) · [许可和来源](THIRD_PARTY.md)

## 适用于谁

- 使用 **Windows x64**，已安装 Microsoft Store 版 Codex。开始菜单中可能显示为 **ChatGPT**。安装前用 `Check` 检查应用标识。
- 需要 64 位 Windows PowerShell 5.1 或 PowerShell 7，以及 .NET Framework 4.8。使用系统 C# 编译器在本机生成程序，无需 Node.js、Python、FFmpeg 或 API Key。
- 已在 Windows 11 x64 验证。其他发行渠道、单独的 Codex CLI、macOS、Linux 和 ARM64 不在本版支持范围内。

## 使用

| 操作 | 效果 |
|---|---|
| 双击桌面 **Codex Astra** | 动画和客户端一起启动，随后跟随窗口位置和尺寸 |
| 按 **空格、回车或 Esc** | 提前进入。鼠标点击不会跳过 |
| 使用原来的开始菜单或任务栏图标 | 直接打开官方应用 |
| 启动较慢 | 保持动态等待，最多再等 25 秒，超时也会让出窗口 |

默认开场约 4.8 秒，随后有约 0.94 秒的转场。默认静音，无需下载额外媒体。

## 换成自己的动画

在资源管理器地址栏输入 `%LOCALAPPDATA%\CodexAstra\media`。仅使用你有权使用的素材。

| 可选文件 | 用途 |
|---|---|
| `intro.mp4` | 自定义开场，建议 H.264、时长 2–120 秒，可带 AAC 音轨。使用本机媒体解码器 |
| `portrait.png` | 静态右侧配图，适合单人竖幅。字标移至左侧，在星轨画面和等待阶段显示 |

移走对应文件即可恢复默认效果。要调节视频音量、默认动画长度或改为淡出，编辑安装目录的 `settings.json`。下次从桌面启动时生效。

```json
{
  "volume": 0.8,
  "seconds": 4.8,
  "fade": false
}
```

`volume` 在 0 到 1 之间，`seconds` 在 3 到 20 秒之间，仅影响默认开场时长。`fade` 设为 `true` 使用淡出。配置无效时使用默认值。

## 隐私与还原

- 独立的 Windows 启动器，不修改官方安装包，不注入页面，不打开调试端口，不添加登录启动项或常驻服务。
- 启动期间检查窗口与可见控件状态。不读取聊天正文、令牌、日志或 Codex 数据库。安装器和启动器没有联网下载、遥测或上传逻辑。官方客户端独立运行。
- 卸载时保留自定义媒体和修改过的设置。详细行为及边界见 [INSTALL.md](INSTALL.md)。

## 参与开发

```powershell
.\build.ps1
.\build\Astra.exe --preview
.\tests\run.ps1
```

使用 [MIT 许可证](LICENSE)。这是独立项目，与 OpenAI 无隶属关系。
