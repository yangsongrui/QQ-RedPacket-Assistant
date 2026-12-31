# QQ 红包助手

[![Windows 构建与离线测试](https://github.com/yangsongrui/QQ-RedPacket-Assistant/actions/workflows/windows.yml/badge.svg?branch=main)](https://github.com/yangsongrui/QQ-RedPacket-Assistant/actions/workflows/windows.yml)
[![最新版本](https://img.shields.io/github/v/release/yangsongrui/QQ-RedPacket-Assistant)](https://github.com/yangsongrui/QQ-RedPacket-Assistant/releases/latest)
[![MIT](https://img.shields.io/badge/license-MIT-286055)](LICENSE)

在 Windows 原生 QQ 的中文消息界面识别红包卡片和会话预览。可先只观察，再按需开启自动领取、托盘巡检或聊天保护。项目与腾讯无隶属关系。

**[下载 Windows 免安装版](https://github.com/yangsongrui/QQ-RedPacket-Assistant/releases/latest) · [使用指南](docs/USAGE.md) · [反馈兼容问题](https://github.com/yangsongrui/QQ-RedPacket-Assistant/issues/new?template=compatibility.yml)**

> 第三方自动化可能引发账号限制。助手默认停止，不会自动登录 QQ。请只在本人授权的账号上使用，开启前阅读模式提示。按 **Ctrl + Alt + F8** 可请求停止。

## 首次使用

1. 在 Releases 下载名称以 `-windows.zip` 结尾的压缩包，解压到本机。普通用户只需运行 `QQNative.exe`。发布包未做代码签名，可用同页的 SHA-256 文件核对下载。
2. 让 QQ 和助手都以普通权限运行，只保留一个登录账号，把 QQ 停留在消息页。点助手右上角的 **兼容检查**，确认 QQNT 版本、窗口状态和可读取的会话数。
3. QQ 正展开时，先取消「托盘静默模式」，点 **只观察**。要检查托盘状态，先停止，勾回静默模式，把 QQ 收进右下角系统托盘后再检查。
4. 确认能读到会话后，点「停止」，选择需要的模式，再点「开始自动抢」并核对提示。想跳过首次加载的历史卡片，可勾选「忽略启动时已加载的卡片和预览」。

![1.5.0 启动界面。默认停止，右上角提供兼容检查，底部提供只观察和停止按钮。](docs/dashboard.png)

## 1.5.0 的速度和聊天保护

打开「托盘静默模式」「聊天保护」「自动打开出现红包预览的会话」和「抢包优先」后，可在主窗口选择切群策略。请先停止运行再调整策略。

| 策略 | QQ 在前台 | 适合的场景 |
| --- | --- | --- |
| 操作时暂缓（默认） | 检测到正在输入、拖动、点击、组字或有未完成的消息时暂缓主窗口操作，空闲后重新核对 | 想兼顾速度和聊天 |
| QQ 前台暂缓 | 保留当前主窗口，切到其他软件后再检查待处理的预览 | 阅读聊天时也想保持当前会话 |
| 始终优先切群 | 即使正在打字也允许切换会话，仍有控件与鼠标检查 | 接受输入被打断的风险 |

三种策略都允许后台检查。默认关闭「允许前台巡检」，避免前台列表被自动翻动。抢包优先模式只在已核对的 QQ 窗口上订阅界面变化提示，收到后重新扫描。没有提示时按定时策略继续工作。操作前还会复核窗口、会话、卡片和弹窗。助手不移动系统鼠标、不用剪贴板、不模拟键盘回车。QQ 自身仍可能弹窗或改变焦点。

连续出现不同红包的会话会被优先复查，普通会话保留处理机会。热点只在本次运行中学习。统计栏显示确认到账比例、平均耗时和未确认原因，悬停可查看未开卡、未确认和预览超时的分类。

![合成演示。开启抢包优先后，可以选择切群策略。金额、统计、时间和日志均不来自真实聊天。](docs/activity.png)

图中数据为模拟示例。详见 [可复现的速度对比和限制](docs/PERFORMANCE.md)。

## 适用范围

| 功能 | 行为与限制 |
| --- | --- |
| 普通、拼手气、专属 | 核对钱包卡片及弹窗后尝试拆领，资格与到账以 QQ 钱包为准。 |
| 免打扰与托盘 | 读取已加载的会话预览，不依赖系统通知。最小化到任务栏时可能读不到消息。 |
| 全列表与群助手 | 可分段翻页检查更多会话。入口折叠、预览被覆盖、QQ 暂停渲染时会有遗漏。 |
| 聊天保护 | 单独启用时保护展开的主窗口，可处理符合条件的后台独立聊天窗口和托盘主窗口。开启抢包优先后按所选策略运行。 |
| 文字口令、画图、接龙 | 默认关闭。开启后可能以你的身份发送内容。画图和接龙限展开模式，识别范围有限。 |
| 语音、手机限定、支付和验证 | 不录音、不代做手机操作、不输入密码或验证码。无法确认时跳过或留给用户。 |

## 兼容情况

- **建议环境**为 Windows 10 或 11 x64、.NET Framework 4.8 或更新版本、原生简体中文 QQNT。已在 Windows 11 x64 上读取到 QQNT `9.9.38-55173` 的托盘消息列表。其他版本须用「兼容检查」和「只观察」验证。
- **无需固定目录**。按当前 Windows 会话中的 QQ 进程及其已加载的 QQNT 核心识别安装位置。检测到不同安装、版本冲突或多个可读消息主窗口时停止本次运行。无法识别所有多开情形，暂不支持多账号并用。
- **显示缩放**采用系统 DPI 和可滚动布局。已模拟 100%、125%、150%、200% 布局，真实混合缩放多屏尚未全面验证。
- **未验证环境**包括 32 位 Windows 实机和 ARM64。macOS、Linux、网页版、旧版非 NT 客户端不在支持范围。单次检查能读到列表，不代表每个实际领取动作都会成功。

## 从源码构建

在本地可信的源码目录打开终端。应用构建和基础测试无需联网、Visual Studio、Python、Node 或 QQ 账号。

```powershell
.\build.cmd                   # 生成 Source\QQNative.exe
.\RunSimulation.ps1 -Pure     # 无界面、无 QQ 的 439 项测试
```

也可直接运行 `.\Source\Build.ps1`。脚本兼容 Windows PowerShell 5.1 和 PowerShell 7。若脚本受策略限制，请遵守所在设备的管理策略。`build.cmd` 只在构建子进程使用 RemoteSigned，不修改系统策略。

| 开发入口 | 用途 |
| --- | --- |
| `.\Get-WebViewSDK.ps1` | 仅完整模拟需要。从 NuGet 获取固定版本 SDK 并核对包和文件的 SHA-256。 |
| `.\RunSimulation.ps1` | 在 x64 Windows 交互式会话运行 520 项合成测试，需要 WebView2 Runtime 和上一步 SDK。 |
| `.\MeasureSimulation.ps1` | 使用相同合成数据测量连续红包帧数、翻页次数与预览解析耗时。 |
| `.\Package.ps1` | 重新构建，通过基础测试后只把 EXE、说明和许可证打入 `dist`，同时生成校验文件。 |
| `.\Source\Build.ps1 -Diag` | 可选的本机只读诊断，会读取正在运行的 QQ。正常构建、自动测试和 CI 都不执行此项。 |

完整模拟使用自行创建的窗口和合成内容。测试通过不代表实际红包到账。详细步骤见 [贡献指南](CONTRIBUTING.md)。

## 隐私和许可

主程序使用 Windows UI Automation 和 MSAA 在本机读取并复核控件。不会向 QQ 进程注入代码，不读取聊天数据库，不包含私有协议客户端、遥测或在线更新器。仅将开关和切群策略保存到 `%LOCALAPPDATA%\QQNative\settings.ini`，重启后默认停止。热点记录、统计和日志留在内存中。选择发送玩法时，QQ 本身会把内容发送给聊天对象。

[隐私与安全报告](SECURITY.md) · [MIT 许可证](LICENSE)。QQ 相关名称及商标归其权利人所有。测试用 WebView2 SDK 适用微软提供的许可，未随程序分发。
