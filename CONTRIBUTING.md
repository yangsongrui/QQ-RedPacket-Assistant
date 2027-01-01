# 贡献指南

欢迎报告兼容问题或提交修复。请优先提供能在没有 QQ 账号、没有真实红包时运行的最小测试。

## 本地验证

在 Windows 上从仓库根目录运行以下命令。构建使用 .NET Framework 4.8 自带的 C# 编译器，源码请保持 C# 5 语法和 UTF-8 编码。

```powershell
.\Source\Build.ps1
.\RunSimulation.ps1 -Pure
.\MeasureSimulation.ps1
```

涉及窗口、托盘或翻页行为的改动还应在 x64 Windows 的交互式会话中运行完整模拟。需要安装 Microsoft Edge WebView2 Runtime。首次运行以下第一条命令会下载固定版本的 SDK 并核对 SHA-256，之后可离线复用。

```powershell
.\Get-WebViewSDK.ps1
.\RunSimulation.ps1
```

已有官方 NuGet 包时可用 `.\Get-WebViewSDK.ps1 -PackagePath .\Microsoft.Web.WebView2.1.0.2903.40.nupkg`。测试使用的 Microsoft.Web.WebView2 受其自身许可约束，下载时会同时提取 LICENSE 和 NOTICE，仓库和发布包均不包含该 SDK。

## 代码位置

| 范围 | 文件 |
| --- | --- |
| 窗口发现、只读快照与本机兼容检查 | `Window.cs`、`Compatibility.cs`、`Check.cs` |
| 卡片、弹窗、输入过滤、实验玩法 | `Rules.cs`、`InlinePhrase.cs`、`Puzzles.cs` |
| 执行前的二次校验、后台操作、焦点保护 | `Actions.cs`、`TrayAction.cs`、`ChatGuard.cs` |
| 调度、会话巡检和统计 | `Observe.cs`、`Wake.cs`、`Sweep.cs`、`Runner.cs` |
| 界面和本机设置 | `Form.cs`、`Settings.cs` |
| 离线规则与性能测试 | `*Tests.cs`、`Timing.cs`、`PatrolModel.cs` |
| 合成窗口测试 | `*Fixture.cs`、`IsolatedRun.cs` |

## 提交前检查

- 运行默认保持停止，「只观察」不能点击、发送、翻页或关闭弹窗。遇到支付、验证、手机限定或含义不明的控件须停止相应操作。
- 托盘口令测试只能在合成窗口或内存模型中触发发送。核对原会话、原本为空的编辑器、卡片、提示及填入的原文。覆盖撤销权限、视图变更、已有草稿、发送结果不明和重复渲染。请勿用真实群消息做回归测试。
- 新增识别规则请提供正常、反例和界面变化的测试。调整断言数量时同步更新 `RunSimulation.ps1` 以及涉及的 `UpgradeTests.cs` 分组数量，并说明原因。计时条件见 [测速说明](docs/PERFORMANCE.md)。
- 请勿引入协议模拟、进程注入、聊天数据库读取、绕过校验的功能或真实聊天样本。提交前检查 `git diff --cached --check` 和 `git status`。
- 在 PR 中写明 Windows 架构、缩放、QQNT 版本和实测范围。敏感问题请按 [安全说明](SECURITY.md) 私下报告。
