---
title: "安装"
description: "如何用一条命令或安装程序在 Windows 和 macOS 上安装 V2pn，遇到 SmartScreen 和 Gatekeeper 警告怎么办，以及如何卸载。"
order: 1
---

V2pn 支持 Windows 10 和 11（x64 和 ARM64）以及 macOS 13.6 及更高版本（Apple 芯片和 Intel）。无需另外安装 .NET：它已经包含在内。

## Windows

### 用一条命令

打开终端（<kbd>Win</kbd>+<kbd>X</kbd>，“终端”），运行：

```powershell
irm https://github.com/Piwqust/V2pn/releases/latest/download/install.ps1 | iex
```

脚本会下载最新版本，对照发布版本的文件列表校验，安装到 `%LOCALAPPDATA%\Programs\V2pn`，在开始菜单和桌面添加快捷方式，并启动 V2pn。不需要管理员权限，也不会弹出 SmartScreen 窗口。如果电脑上有 v2rayN，V2pn 会立即接管它的节点和设置。

### 用安装文件

1. 下载 [Windows 安装程序](/r/windows-x64)（[ARM64 版](/r/windows-arm64)）。
2. 运行它。Windows 可能会提示“Windows 已保护你的电脑”：V2pn 没有付费的开发者签名。点击**更多信息**，再点击**仍要运行**。
3. 安装程序会为您当前的 Windows 用户把 V2pn 装到 `%LOCALAPPDATA%\Programs\V2pn`，不需要管理员权限；它会添加开始菜单项（除非取消勾选，也会添加桌面快捷方式），并提议接管 v2rayN 的节点。

**便携版：**[Windows ZIP 包](/r/windows-x64-zip)（[ARM64 版](/r/windows-arm64-zip)）是同一个应用。请解压到可写入的文件夹（不要放在 `Program Files`：设置和节点保存在程序旁边），然后运行 `V2pn.exe`。

## macOS

### 用一条命令

打开“终端”（“应用程序”、“实用工具”、“终端”），运行：

```bash
curl -fsSL https://github.com/Piwqust/V2pn/releases/latest/download/install.sh | bash
```

脚本会选择适合您的 Mac 的版本，对照发布版本的文件列表校验，把 V2pn 放进“应用程序”并打开，不会出现“无法验证开发者”的警告。

### 用安装文件

1. 下载对应的版本：[Apple 芯片](/r/macos-arm64)（M1 及更新）或 [Intel](/r/macos-x64)。不确定是哪种？打开苹果菜单，“关于本机”：“芯片 Apple M…”表示 Apple 芯片，“处理器 Intel”表示 Intel。
2. 打开 `.dmg`，把 V2pn 拖进“应用程序”。
3. 运行 V2pn。macOS 会提示无法验证开发者。打开“系统设置”、“隐私与安全性”，向下滚动，点击 V2pn 旁边的**仍要打开**。只需这一次。

如果没有**仍要打开**按钮，在终端中运行 `xattr -cr /Applications/V2pn.app`，然后再次启动 V2pn。

### 在 Mac 上

- V2pn 在菜单栏中有图标，窗口关闭后也能在那里继续运行：“设置”、“常规”、“Hide to the tray on close”。<kbd>⌘</kbd>+<kbd>Q</kbd> 退出程序。
- VPN 模式会询问 Mac 的密码：它要创建网络接口，而 macOS 只允许管理员这样做。
- 设置和节点保存在 `~/Library/Application Support/V2pn`。

## `v2pnctl` 命令

`v2pnctl` 随 V2pn 一同安装，可在终端和 AI 助手中控制 V2pn（见[命令行和 AI](/zh/docs/cli/)）。Windows 安装程序会把 V2pn 的文件夹加入当前用户的 PATH，不需要管理员权限，卸载时会移除。如果 V2pn 是通过更新得到的，它会在下次启动时自行把文件夹加入 PATH 一次；如果您把它移除，V2pn 不会再加回去。便携版不受影响。

## 卸载

- **Windows，用安装程序安装的：**“设置”、“应用”、“已安装的应用”、V2pn。它会询问是否为下次安装保留节点和设置。
- **Windows，用命令安装或从 ZIP 解压的：**从托盘图标退出 V2pn，删除 V2pn 文件夹（`%LOCALAPPDATA%\Programs\V2pn` 或您解压到的位置）和快捷方式。设置和节点就在这个文件夹里。
- **macOS：**退出 V2pn，把它从“应用程序”拖到废纸篓，并删除 `~/Library/Application Support/V2pn`。
