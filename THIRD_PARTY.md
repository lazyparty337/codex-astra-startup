# 许可与来源

## 代码和文档

仓库源代码、文档文字和工具绘制的程序图标按 [MIT](LICENSE) 发布。安装器和启动器均无需外部素材服务。

## 龙娘版媒体

下列媒体单独列示，源码的 MIT 许可不涵盖这些文件及其中的画面、角色设计或声音。项目不代表原视频作者，也不向第三方授予素材的再许可。若要另行使用、改编或发布，请自行核实相应权利。

| 文件 | 来源与用途 |
|---|---|
| `assets/Codex.mp4` | 13 秒启动剪辑。画面取自 [《【AI大模型数据雷达图】是Astra大人赢了吗？｜强度大排名 TOP15 2026.12.21》](https://www.bilibili.com/video/BV18XScz8EfT/) 03:24–03:47，按启动画面重新剪辑和编排。使用项目另配的立体声音效，未沿用原视频背景音乐 |
| `assets/AstraPortrait.png`、`assets/AstraHold.png` | 启动剪辑对应的人物和片尾画面，供程序实时绘制等待和转场 |
| `docs/preview.gif` | 主片节选与离屏渲染的片尾画面，由 `tools/render.ps1` 生成 |

若有署名、来源或移除请求，可通过 [项目 Issues](https://github.com/lazyparty337/codex-astra-startup/issues) 联系维护者。请勿在公开页面提交个人证件或联系方式。

## 其他

- Windows、.NET Framework、WPF 和系统字体由运行设备提供。FFmpeg 仅用于制作仓库预览。
- 设计参考包括 [codex-splash-animation](https://github.com/Alex-Blue-ice/codex-splash-animation) 的窗口衔接思路和 [ChatGPT-Ink-Code-Startup-Animation](https://github.com/bcatruirui/ChatGPT-Ink-Code-Startup-Animation) 的快捷方式思路。未打包这些项目的程序、补丁或媒体。
- OpenAI、Codex、ChatGPT、Windows 等名称归各自权利人所有，仅用于说明兼容性。本项目独立开发，未经 OpenAI 或 Microsoft 背书。
