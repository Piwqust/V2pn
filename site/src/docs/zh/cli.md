---
title: "命令行和 AI"
description: "如何用 v2pnctl 命令在终端中控制 V2pn，以及如何通过 MCP 从 AI 助手（Claude Code、Claude Desktop、Cursor）控制：它能做什么、如何保证安全、如何开启。"
order: 6.5
---

`v2pnctl` 随 V2pn 一同安装。用它可以在命令行、脚本或 AI 助手中更改节点、模式和路由。如果 V2pn 没有运行，它会先在托盘中启动 V2pn。

## 开启

在您开启之前它是关闭的：“设置”、“常规”、“通过命令行和 AI 控制”。选择“只读”（助手能看到状态）或“控制”（它还能连接、断开，并更改节点、模式和路由）。

它只与您自己的 Windows 用户的程序通信，通过本地通道，绝不经过网络。它从不显示订阅链接、节点地址或密钥。V2pn 会在窗口中用一条简短的提示显示它所做的每一次更改。

## 命令

```powershell
v2pnctl status
v2pnctl servers
v2pnctl use Frankfurt
v2pnctl use --fastest --country DE
v2pnctl connect
v2pnctl route all
v2pnctl --help
```

`status`、`servers`、`subs`、`use`、`connect`、`disconnect`、`mode`、`route`、`check`、`diag`、`open`：每个命令都有 `--json`。在俄语系统上 `v2pnctl` 用俄语回答；`V2PN_LANG=en` 强制使用英语，`--json` 和 MCP 服务器始终是英语。

## 会自行撤销的更改

`--confirm-within 60` 会在一分钟内没有收到 `v2pnctl confirm` 时撤销更改：V2pn 会恢复节点、模式、路由或连接。把自己的网络切断的助手就这样能把网络找回来。对 AI 助手而言，这个机制始终开启。内核无法按新的选择启动时也会回滚。更改等待确认期间，V2pn 不会自行切换节点。

更改之后内核无法启动，会返回错误 `core_failed`（退出码 1），并在 `failureReason` 中给出具体原因，而不是“已切换”。VPN 模式绝不会在屏幕上不询问的情况下以管理员身份重启 V2pn。

[Kill switch](/zh/docs/protection/) 开启时，只能用 `v2pnctl disconnect --confirm`（MCP 中是 `confirm: true`）断开；不带它，命令会返回退出码 2 并附上说明。

## AI 助手：MCP

`v2pnctl mcp` 是面向 Claude Code、Claude Desktop、Cursor 等工具的 MCP 服务器。助手能看到状态和节点，并能切换节点、模式和路由：

```powershell
claude mcp add v2pn -- v2pnctl mcp
```

内核启动参数、代理凭据、令牌和 ID 会从诊断信息和日志中清除。

## 说明

- `v2pnctl` 在任何新的终端里都能用：Windows 安装程序会把 V2pn 的文件夹加入 PATH（见[安装](/zh/docs/install/)）。
- 在 Mac 上也有它，但测试得比 Windows 少。
