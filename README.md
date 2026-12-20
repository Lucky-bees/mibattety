<p align="center"><img src="src/Mark.png" alt="" width="64"></p>
<h1 align="center">mibattety</h1>
<p align="center">为 Xiaomi Book Pro 14 设计的 Windows 11 续航助手</p>
<p align="center"><a href="https://github.com/Lucky-bees/mibattety/releases/latest">下载 Windows x64 便携版</a> · <a href="LICENSE">MIT License</a></p>

在同一个面板里分别设置插电和电池供电时的电源模式、熄屏时间和睡眠时间。拔掉电源后，可以让内屏切换到 60 Hz，并把亮度降到 40% 以内。

<p align="center">
  <img src="docs/dark.png" alt="深色面板" width="46%">
  <img src="docs/light.png" alt="浅色面板" width="46%">
</p>

## 快速开始

1. 从 [Releases](https://github.com/Lucky-bees/mibattety/releases) 下载名称含 `win-x64` 的 ZIP，解压到固定目录。
2. 运行 `mibattety.exe`。设置变更会自动保存。首次运行默认开启刷新率切换、亮度调节和提前节能。
3. 关闭面板后托盘仍会运行。左键点击图标打开面板，右键可设置开机自启、打开系统设置或退出。登录时只启动托盘。

工具面向 Windows 11 x64，适配 Xiaomi Book Pro 14 的 3120 × 2080 内屏。其他机型的显示模式、亮度接口和电源选项可能不同。程序没有数字签名。使用时无需联网。

## 电池优化

| 选项 | 行为 |
| --- | --- |
| 自动刷新率 | 仅在单块受支持的内屏上启用。插电 120 Hz，电池 60 Hz。切换时可能短暂黑屏，可单独关闭。 |
| 降低亮度 | 拔电时仅降低高于 40% 的亮度。插电时若仍为 40%，尝试恢复原值。 |
| 提前节能 | 将电池节能阈值提高至至少 60%。 |
| 处理器节能 | 将电池模式下的处理器能效偏好提高至至少 75，默认关闭。计算密集型任务可能变慢。 |

## 应用清理

点击「清理应用」先预览候选名单。工具会检查当前用户会话的应用、可识别的自启项及部分关联进程。识别结果可能不完整，请逐项核对。

**点击「确认强制结束」会直接终止勾选的进程，未保存的工作会丢失。** 可取消勾选，也可按 Esc 放弃。清理只会手动触发。受权限限制、已退出或身份发生变化的进程可能被跳过。

<details>
<summary>查看确认弹窗</summary>
<p><img src="docs/confirm.png" alt="模拟应用名单及取消按钮" width="440"></p>
</details>

## 配置与退出

- 用户配置保存在 `HKCU\Software\mibattety`，备用配置位于 `%LOCALAPPDATA%\mibattety\profile.txt`。应用还会读取旧版 BookPower 的设置进行迁移。
- 电源参数写入当前 Windows 电源计划。单独退出托盘会保留电源设置并停止自动切换。若要撤销更改，先点击「恢复原设置」。
- 卸载前取消「开机自启」，退出托盘并删除程序目录。如需清除偏好，可再移除上述配置。移动程序后请重新启用自启，避免路径失效。

## 从源码构建

在安装了 .NET Framework 4.x 编译器和 WPF 组件的 Windows x64 电脑上，从项目根目录运行以下命令。请先退出该目录下正在运行的程序。

```powershell
.\src\Build.cmd
```

输出为根目录下的 `mibattety.exe`。构建使用系统的 C# 编译器，图标和 XAML 一并嵌入。仓库已包含图标资源，`src/Icon.cs` 是可选的图标生成工具。

## 许可

[MIT](LICENSE) · 独立社区项目，与小米公司无隶属关系。
