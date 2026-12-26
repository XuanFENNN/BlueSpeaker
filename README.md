# BlueSpeaker 蓝牙音箱

在手机上选中电脑，把音乐、播客和视频的声音送到 Windows 的扬声器或耳机。配对后可以直接从手机连接，电脑端无需再点「连接」。

**[下载 Windows x64 免安装包](https://github.com/XuanFENNN/BlueSpeaker/releases/latest/download/BlueSpeaker.zip)** · **[图文连接指南](docs/guide.md)** · [版本记录](https://github.com/XuanFENNN/BlueSpeaker/releases) · [文字说明](dist/使用说明.txt)

BlueSpeaker turns a Windows PC into a Bluetooth A2DP receiver. Pair from your phone and route media to the PC’s default audio output. No companion app is required.

## 如何连接

第一次使用可以跟着 [图文连接指南](docs/guide.md) 操作。也可在软件中点「连接指南」或打开解压后的 `连接指南.html`，无需联网即可查看全部插图。

[安卓手机](docs/guide.md#android) · [iPhone / iPad](docs/guide.md#apple) · [确认配对码](docs/guide.md#pair) · [已连接却没有声音](docs/guide.md#help) · [怎样彻底退出](docs/guide.md#tray)

1. 解压下载包，双击 `BlueSpeaker.exe`。右上角显示「可被搜索」后，在手机蓝牙列表里选择窗口中间的电脑名称。
2. 首次配对时，核对手机与 Windows 上的配对码并确认。若电脑没有弹出提示，请查看 Windows 通知中心。
3. 在手机上播放音频。窗口显示「音频已连接」后，声音会从电脑的默认输出设备播放。点击「声音输出」可以切换扬声器或耳机。

<p align="center">
  <img src="docs/quickstart.png" alt="BlueSpeaker 等待手机连接的窗口，示例电脑名为 Studio-PC" width="420">
</p>

## 常用设置

**点 × 后软件仍在运行。** 右键任务栏时钟旁的蓝紫色波形图标，选择「退出」即可完全关闭。找不到图标时，点小箭头展开隐藏图标。[查看托盘示意图](docs/guide.md#tray)

<p align="center">
  <img src="docs/tray-menu.png" alt="托盘右键菜单，已启用的选项带绿色对勾，鼠标停留在退出上时显示紫色高亮" width="326">
</p>

菜单中的对勾表示当前已启用的选项。没有设备连接时，「断开当前设备」会变灰。

托盘菜单默认大小为 326 × 314 像素，即使 Windows 显示缩放设为 150% 或 200% 也保持这个大小。可用空间不足时，菜单会按比例缩小。启用 Windows 高对比度主题时，程序保留系统菜单样式。

要让电脑登录后自动接收音频，请勾选窗口右下角的 **开机自启动**，并保留「允许手机搜索并自动接收」。登录 Windows 后软件会直接进入系统托盘，不弹出主窗口。点击托盘图标或双击程序即可打开窗口。

| 选项 | 用途 |
| --- | --- |
| 允许手机搜索并自动接收 | 默认开启。附近设备可以搜索到本机，已配对设备可从手机端连接。 |
| 启动时连接上次设备 | 打开软件时由电脑主动连接上次使用的设备，和开机自启动互相独立。 |
| 开机自启动 | 默认关闭。可在窗口或托盘右键菜单切换，仅影响当前 Windows 用户。 |
| 关闭时最小化到托盘 | 默认开启。点击 × 或按 Alt + F4 后继续播放。取消勾选后关闭窗口会退出程序。 |
| 最小化 | 隐藏到系统托盘并继续接收。点击托盘图标或再次运行程序即可还原。 |
| 退出 | 释放音频连接和软件申请的蓝牙可发现状态。 |

## 兼容性与排障

- 需要 64 位 Windows 10 版本 2004 或更高版本，或 Windows 11，以及支持经典蓝牙的适配器。发送设备需要支持 A2DP 音频发送。
- 电脑在手机上可能仍显示为电脑图标。已配对的设备通常出现在「已配对设备」列表里。
- 已连接但没有声音时，检查手机的媒体输出、媒体音频开关、两端音量及电脑默认输出。若播放器暂停，请从手机恢复播放。
- 仅接收媒体音频。蓝牙存在延迟，通话和麦克风不在支持范围内。

软件不录制音频。接收选项、关闭偏好和上次连接的设备标识保存在 `%LOCALAPPDATA%\BlueSpeaker\settings.txt`。

开启自启动会在当前用户的 Windows 启动文件夹创建 `BlueSpeaker.lnk`，指向当前程序并带有 `--tray` 参数。取消勾选即可移除。若移动了程序，请从新位置重新启用。可按 `Win + R` 输入 `shell:startup` 查看快捷方式。若登录后未运行，请检查 Windows「设置 → 应用 → 启动」中该项是否被禁用。

## 从源码构建

在 64 位 Windows 上使用 PowerShell，进入仓库根目录。构建脚本使用系统自带的 .NET Framework 4.8 C# 编译器、WPF 和 Windows 元数据，无需安装额外的 .NET SDK 或还原 NuGet 包。

```powershell
.\build.ps1
```

生成的可执行文件位于 `dist\BlueSpeaker.exe`。如需在程序运行时验证独立构建并生成免安装包，可执行以下命令。

```powershell
.\build.ps1 -Stage -Test -Pack
```

`-Stage` 将可执行文件和离线指南输出到 `build`。测试涵盖连接、断线重连、设备切换、异常恢复、静默启动、关闭到托盘和退出。快捷方式测试使用临时目录，不更改用户的启动文件夹。硬件测试要求开启经典蓝牙，会短暂申请可发现状态。测试不会主动连接真实手机。`-Pack` 在项目根目录生成包含程序、图文指南、文字说明和许可的 `BlueSpeaker.zip`。

[docs/guide.md](docs/guide.md) 使用 GitHub 可显示的 HTML 标签。构建脚本会套用离线页面样式并内嵌所有插图。单独复制程序时，若同目录没有离线指南，点击「连接指南」会打开 GitHub 版。

接收功能使用 Windows 的 [AudioPlaybackConnection](https://learn.microsoft.com/en-us/windows/apps/develop/media-playback/enable-remote-audio-playback) 和 [BluetoothEnableDiscovery](https://learn.microsoft.com/en-us/windows/win32/api/bluetoothapis/nf-bluetoothapis-bluetoothenablediscovery)。

## 许可

Copyright © 2026 XuanFENNN

本项目采用 [MIT + No Capture License 1.1](LICENSE)（`LicenseRef-MITNC-1.1`）。这是带有特定排除条款的源码可用许可。使用、修改和分发前请阅读完整条款。[许可上游项目](https://github.com/the-shop/mitnc/tree/v1.1)
