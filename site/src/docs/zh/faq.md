---
title: "常见问题"
description: "关于 V2pn 的常见问题：价格、到哪里获取服务器、手机版、Windows 的警告、语言、在终端中控制，以及 V2pn 与 v2rayN 的区别。"
order: 9
---

## V2pn 要多少钱？

免费。源码以 GPL-3.0 许可证在 [GitHub](https://github.com/Piwqust/V2pn) 上公开。您只需向服务商支付订阅费用。

## 到哪里获取服务器？

向 VPN 服务商获取：V2pn 不出售也不发放服务器。订阅链接或 `vless://…` 这样的节点链接都可以使用。

## 有手机版 V2pn 吗？

没有。V2pn 运行在 Windows 10 和 11（x64 和 ARM）以及 macOS 13.6 及更高版本（Apple 芯片和 Intel）上。

## 为什么 Windows 在启动时会警告？

V2pn 没有付费的开发者签名。点击“更多信息”，再点击“仍要运行”。[用一条命令安装](/zh/docs/install/)就不会出现这个窗口。

## V2pn 的窗口是什么语言？

首次启动时选择英语或俄语；不选择时窗口是英语。另外七种语言（简体中文、繁體中文、فارسی、Français、Magyar、Bahasa Indonesia、Azərbaycan dili）在“外观”中选择：窗口标题栏里的调色板图标。

## V2pn 与 v2rayN 有什么不同？

内部仍是带有 Xray、sing-box 和 mihomo 内核的 v2rayN，所以它所有的节点和订阅都能用。不同之处在于人所看到的：

- 一个窗口：节点、代理或 VPN、哪些流量走 VPN，以及“连接”；
- 只有经过真正的检查才显示“已连接”；
- 节点不再响应时，V2pn 会自动切换到同一国家中可用的节点并告知您；
- 退出和崩溃时都会取消系统代理；
- 端口被占用会被指明，而不是被悄悄抢占；
- 更新有签名，失败时会回滚；
- [Kill switch 和绕过封锁](/zh/docs/protection/)，两者默认都关闭；
- [在终端和 AI 助手中控制](/zh/docs/cli/)；
- 如果您是从服务商那里来的，还有服务商的标签页。

v2rayN 的全部功能（规则、DNS、内核、自己的配置）都还在“More settings”后面。

## 可以在终端中控制 V2pn 吗？

可以：`v2pnctl status`、`v2pnctl use Frankfurt`、`v2pnctl route all`，而 `v2pnctl mcp` 可把 V2pn 接入 Claude Code、Claude Desktop 和 Cursor。需要在设置中开启，默认关闭。详见[命令行和 AI](/zh/docs/cli/)。

## V2pn 会看到我访问的网站吗？

不会。V2pn 运行在您的电脑上，不会把您打开了哪些网站发送到任何地方。节点统计如果开启，只保存在您这里。更新失败报告在您开启之前也是关闭的，其中没有任何关于您的信息。

## 我发现了错误，该向哪里反馈？

[GitHub Issues](https://github.com/Piwqust/V2pn/issues/new/choose)。请附上“帮助”、“Copy diagnostics…”生成的报告：其中没有链接、地址和密钥。安全漏洞请按 [SECURITY.md](https://github.com/Piwqust/V2pn/blob/v2pn/SECURITY.md) 的规定报告。
