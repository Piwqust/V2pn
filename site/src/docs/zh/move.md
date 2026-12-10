---
title: "从其他程序迁移"
description: "如何把节点和订阅从 v2rayN、Clash Verge、Hiddify、NekoRay、v2RayTun 和其他客户端迁移到 V2pn。"
order: 6
---

V2pn 在启动时和 ☰ 菜单的“工具”、“Move from another app”中会查找其他客户端。找到后，第一张卡片会提议迁移：程序以列表形式显示，每个程序都标明里面有什么。

## v2rayN

V2pn 把数据保存在与 v2rayN 相同的文件里，所以迁移只需点一个按钮：节点、订阅、路由和设置。用命令安装时会自动迁移。

- v2rayN 会被关闭，并且不再随系统启动。它的文件不会被修改，您可以随时回去。
- 迁移前 V2pn 里已有的内容保存在 `guiTemps\V2pnImportBackup-<日期>`。
- V2pn 没有的内核会从 v2rayN 的文件夹里取用。
- 以管理员身份运行的 v2rayN，V2pn 无法关闭：它会请您从托盘图标退出 v2rayN。

## 其他程序

| 程序 | 迁移的内容 |
| --- | --- |
| Clash Verge (Rev)、Clash Nyanpasu、Clash Party、Clash for Windows | 配置文件中的订阅和节点 |
| FlClash、FlClashX | 订阅和节点 |
| NekoRay、NekoBox、Throne | 带订阅的分组，以及节点 |
| Hiddify | 订阅和节点 |
| v2RayTun | 订阅和节点 |
| Karing | 订阅 |
| GUI.for.Clash、GUI.for.SingBox | 订阅 |
| Happ | 无：它的数据是加密的，请在 Happ 里复制链接 |

V2pn 只读取其他程序的文件，不会碰正在运行的程序。V2pn 里已经有的节点或订阅不会被重复添加。
