# Codex Astra · 龙娘启动动画

**双击桌面的 Codex Astra，13 秒开场与官方客户端一起启动。** 片尾的 CODEX 字标移到左侧，右侧龙娘抬头、睁眼。工作区就绪后，光圈从字母 O 展开，露出真实的 Codex 窗口。

![龙娘片尾与动态等待演示](docs/preview.gif)

*动图节选主片末段和动态等待，循环仅用于演示。实际启动时主片只播一次，带立体声音效。*

[下载 v1.1.0](https://github.com/lazyparty337/codex-astra-startup/releases/tag/v1.1.0) · [安装和还原](INSTALL.md) · [实现原理](docs/architecture.md) · [素材来源](THIRD_PARTY.md)

## 复制给自己的 Codex

```text
请帮我安装或升级 https://github.com/lazyparty337/codex-astra-startup 的最新正式版，使用默认的龙娘启动动画。阅读 README 和 INSTALL.md，审查脚本、核对下载校验值，确认 Windows 兼容后安装并静默验证。保留官方入口、当前会话和个人文件。若已有自定义动画，请先说明如何切回龙娘版。完成后告诉我如何启动和卸载。
```

## 运行环境

- Windows x64，已安装 Microsoft Store 版 Codex。开始菜单中可能显示为 **ChatGPT**。先用 `Check` 检查应用标识。
- 需要 64 位 Windows PowerShell 5.1 或 PowerShell 7、.NET Framework 4.8，以及系统 H.264 / AAC 解码支持。安装时用系统 C# 编译器在本机构建。无需 Node.js、Python、FFmpeg 或 API Key。
- 已在 Windows 11 x64 验证。其他发行渠道、单独的 Codex CLI、macOS、Linux 和 ARM64 不在本版支持范围内。

## 使用

| 操作 | 效果 |
|---|---|
| 双击桌面 **Codex Astra** | 播放龙娘版开场并跟随实际窗口大小 |
| 开场时按 **空格、回车或 Esc** | 跳过动画。鼠标点击不会跳过 |
| 客户端仍在加载 | 字标继续转动，右侧人物有眨眼、视线和发丝动作。片尾最多额外等待 25 秒 |
| 原来的开始菜单或任务栏图标 | 直接进入官方应用 |

默认主片为 1920 × 1080、24 帧/秒。结尾的动态人物和工作区过渡由 WPF 实时绘制，单独打开 `assets/Codex.mp4` 只能看到主片。识别到首页后，人物在工作区右侧短暂保留，最长约 90 秒。切换到对话后淡出。

## 更新与自定义

已装 v1.0.0 的用户可直接按 [安装指南](INSTALL.md) 更新。升级保留已有设置和 `media` 内的自定义文件。**首次安装已带完整龙娘动画，无需另找素材。**

打开 `%LOCALAPPDATA%\CodexAstra`，修改 `settings.json` 后，下次启动生效。想静音时将 `volume` 设为 `0`。

```json
{
  "volume": 0.86,
  "seconds": 4.8,
  "fade": false
}
```

- `volume` 范围为 0 到 1。`fade` 设为 `true` 可改用淡出。`seconds` 只控制单独使用自定义静态图时的时长，范围为 3 到 20 秒。
- 放入 `media\intro.mp4` 可替换默认开场，建议 H.264、时长 2–120 秒，可带 AAC 音轨。`media\portrait.png` 是自定义静态右侧配图。可单独使用其中一个，也可组合。
- 自定义文件优先。将它们移出 `media` 即可恢复完整龙娘版。请保留安装目录中随包发布的主片和两张底图，卸载和升级时会校验这些文件。

## 隐私和开发

启动器独立运行，保留官方入口，不修改客户端、打开调试端口或添加常驻服务。它检查窗口与控件的布局，不读取聊天正文、令牌、日志或 Codex 数据库。安装器和启动器没有联网下载、遥测或上传逻辑。

```powershell
.\build.ps1
.\build\Astra.exe --preview
.\tests\run.ps1
```

源代码按 [MIT](LICENSE) 发布。**视频、音轨、角色图片与预览动图单独标注来源，不包含在源码 MIT 授权内。** 详见 [许可与来源](THIRD_PARTY.md)。本项目与 OpenAI 无隶属关系。
