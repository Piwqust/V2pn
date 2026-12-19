// 简体中文。键与 ru.ts 相同（scripts/check-i18n.mjs 会检查）。按钮名称取自应用本身的简体中文界面；
// 应用里没有中文译文的按钮保持英文，与屏幕上所见一致。
import type { Dict } from './ru';

export const zh: Dict = {
  site: {
    tagline: '永远有两条路',
    description: '免费的 Windows 和 macOS VPN 客户端：使用您的服务商提供的订阅，俄罗斯网站直连，其余流量走服务器。',
    shortDescription: 'V2pn：免费的 Windows 和 macOS VPN 客户端',
  },

  a11y: {
    skip: '跳到正文',
    sections: '栏目',
    menu: '菜单',
    home: 'V2pn，返回首页',
    language: '网站语言',
    external: '在新标签页中打开',
  },

  nav: {
    docs: '文档',
    providers: '服务商',
    github: 'GitHub',
    partner: '我的合作伙伴',
    download: '下载',
    home: '首页',
    signOut: '退出',
    menuOpen: '菜单',
    menuClose: '关闭',
    downloadFull: '下载 V2pn',
    menuNote: '支持 Windows 10 和 11、macOS 13.6 及更高版本。免费，GPL-3.0。',
  },

  footer: {
    app: '应用',
    download: '下载',
    docs: '文档',
    faq: '常见问题',
    changelog: '更新内容',
    providers: '服务商',
    ownTab: '在 V2pn 中拥有自己的标签页',
    providerLogin: '服务商登录',
    guide: '指南',
    configra: 'Configra',
    project: '项目',
    code: 'GitHub 上的源码',
    releases: '所有版本',
    issues: '报告问题',
    upstream: 'V2pn 所基于的 v2rayN',
    version: '版本',
    legal: 'V2pn 不出售服务器。产品名称和标志归其所有者所有。',
    language: '语言',
  },

  client: {
    copied: '已复制',
    selected: '已选中：Ctrl+C',
    dlLabel: {
      'windows-x64': '下载 Windows 版',
      'windows-arm64': '下载 Windows ARM 版',
      'macos-arm64': '下载 macOS 版',
      'macos-x64': '下载 Intel Mac 版',
      other: '下载 V2pn',
    },
    dlDetail: {
      'windows-x64': 'Windows 10 和 11，x64 · 安装程序',
      'windows-arm64': 'Windows ARM64 · 安装程序',
      'macos-arm64': 'Apple 芯片，macOS 13.6+ · DMG',
      'macos-x64': 'Intel，macOS 13.6+ · DMG',
    },
  },

  downloads: {
    'windows-x64': { title: 'Windows', detail: 'Windows 10 和 11，x64' },
    'windows-arm64': { title: 'Windows ARM', detail: 'Windows 11 ARM64' },
    'macos-arm64': { title: 'macOS', detail: 'Apple 芯片（M1 及更新），macOS 13.6+' },
    'macos-x64': { title: '搭载 Intel 的 Mac', detail: 'macOS 13.6 及更高版本' },
    yours: '适用于这台电脑',
  },

  presets: {
    ru: {
      name: '俄罗斯网站直连',
      hint: '银行、俄罗斯政务服务平台 Gosuslugi 和 .ru 网站直连。其余流量（包括被封锁的 .ru 网站）走 VPN。',
    },
    blocked: {
      name: '仅被封锁的网站',
      hint: '只有被封锁的网站、YouTube、Discord、Telegram 和 AI 服务走 VPN，其余网站直连。',
    },
    all: {
      name: '全部走 VPN',
      hint: '所有流量都走服务器，只有本地网络直连。部分银行和 Gosuslugi 不接受境外 IP。',
    },
    recommended: '推荐',
  },

  home: {
    title: 'V2pn：免费的 Windows 和 macOS VPN 客户端',
    description: 'V2pn 使用您的 VPN 服务商提供的订阅（VLESS、Hysteria2、Trojan、Shadowsocks 等）：俄罗斯网站直连，其余流量走服务器。支持 Windows 10/11 和 macOS。免费、开源。',
    kicker: 'V2pn，适用于 Windows 和 macOS 的 VPN 客户端。',
    h1: '永远有两条路',
    lead: '粘贴服务商提供的订阅链接，点击“连接”。俄罗斯网站直连，其余流量经您选定的服务器。',
    cta: '下载 V2pn',
    ctaCommand: '用一条命令安装',
    metaDetail: 'Windows 10 和 11、macOS 13.6 及更高版本',
    metaTail: '免费 · 开源',
    routeLabel: '哪些流量走 VPN：像在应用里一样选择',
    forkDirect: '直连',
    forkServer: '经服务器',

    appTitle: '一个窗口，三个决定',
    appLead: '内部运行的是带有 Xray、sing-box 和 mihomo 内核的 v2rayN，所以在那里能用的订阅在这里都能用。外面只有一个窗口。',
    decisions: [
      { title: '服务器', text: '左侧列表和地图上按国家显示延迟。顶部是快速连接、收藏和最近使用的节点。“AUTO 1/34”这样的系列会合并成一行。' },
      { title: '代理或 VPN', text: '“代理”会启用系统代理：浏览器和使用系统代理的程序走服务器。VPN 则让整台电脑的流量都经过服务器，游戏也不例外。' },
      { title: '哪些流量走 VPN', text: '用三个预设代替规则编辑器。随时都能更改，无论是否已连接：新规则立即生效。' },
    ],
    appCaption: '使用演示订阅的 V2pn：法兰克福的服务器，本地端口上的“代理”，全部流量走 VPN。',

    checkTitle: '只有检查通过后才会显示“已连接”',
    checkText: '仅仅点击“连接”是不够的。V2pn 会经所选服务器测试连接，之后才更改状态。服务器不再响应时，V2pn 会自动切换到同一国家中可用的节点并告知您。从睡眠中唤醒后，它会等待网络恢复，再重新检查。',
    checkLog: [
      { text: 'Xray 内核已启动', value: '' },
      { text: '连接检查，HTTP 204', value: '38 毫秒' },
      { text: '系统代理已开启', value: '' },
    ],
    checkUnit: '毫秒',
    checkNote: '38 毫秒：上方截图中演示订阅的延迟。您的服务商会有自己的数值。',

    promiseLabel: '服务器与订阅',
    promiseText: 'V2pn 不出售服务器。订阅仍在您的服务商手中。V2pn 连接其节点，通过签名发布版本自动更新，并且不会发送任何关于您的信息。',

    tabTitle: '您的服务商的标签页',
    tabText: '如果服务商支持 V2pn，其“Connect in V2pn”按钮会把订阅连同窗口标题栏中的一个标签页一起添加：它的配色、您的套餐，以及只属于它的节点。',
    tabTicks: [
      'V2pn 标签页仍是普通的 V2pn。',
      '<kbd>Ctrl</kbd>+<kbd>Tab</kbd> 切换标签页，连接不会中断。',
      '不是从服务商过来的：没有标签页。',
    ],
    tabCaption: 'Configra 的标签页，V2pn 中的第一家服务商。',
    tabCta: '服务商',

    installTitle: '下载',
    installVersion: '版本 {v}。每六小时自动更新一次，使用签名发布版本。',
    commandTitle: '或者用一条命令',
    commandText: '该命令会下载最新版本，对照发布版本的文件列表校验，并在无需管理员权限的情况下安装 V2pn。如果电脑上有 v2rayN，V2pn 会接管它的节点。',
    commandWin: 'Windows，在终端中（<kbd>Win</kbd>+<kbd>X</kbd> → 终端）',
    commandMac: 'macOS，在“终端”中',
    copy: '复制',
    afterDownload: '下载之后怎么做',

    faqTitle: '常见问题',
    faqMore: '全部文档',
    faq: [
      { q: 'V2pn 要多少钱？', a: '免费。源码以 GPL-3.0 协议在 GitHub 上公开。您只需向服务商支付订阅费用。' },
      { q: '到哪里获取服务器？', a: '向 VPN 服务商获取：V2pn 不出售服务器。订阅链接或 vless://… 这样的节点链接都可以使用。' },
      { q: '有手机版 V2pn 吗？', a: '没有。V2pn 运行在 Windows 10 和 11（x64 和 ARM）以及 macOS 13.6 及更高版本（Apple 芯片和 Intel）上。' },
      { q: '为什么 Windows 在启动时会警告？', a: 'V2pn 没有付费的开发者签名。点击“更多信息”，再点击“仍要运行”。用命令安装则不会出现这个窗口。' },
      { q: '如何从 v2rayN 迁移？', a: '首次启动时，V2pn 会提议接管 v2rayN 的节点、订阅和设置。v2rayN 的文件保持原样，您随时可以退回去。' },
      { q: '连接断开会怎样？', a: '如果服务器不再响应，V2pn 会自动切换到同一国家中可用的节点并告知您。如果无法恢复连接，默认情况下 V2pn 会断开，网络改为直连。在设置中开启 Kill switch 后，网络会一直保持关闭，直到 V2pn 重新连接或您点击“断开连接”。' },
      { q: '我的网络封锁了连接，怎么办？', a: '在设置中开启“绕过封锁”。V2pn 会告诉您网络究竟封锁了什么，并找到可以连接的方法。' },
      { q: '可以在终端或通过 AI 助手控制 V2pn 吗？', a: '可以。V2pn 自带 v2pnctl：在命令行查看状态和节点、连接、切换模式和路由；v2pnctl mcp 可把 V2pn 接入 Claude Code、Claude Desktop 和 Cursor。该功能默认关闭，需要在设置中开启。' },
      { q: 'V2pn 的窗口是什么语言？', a: '首次启动时选择英语或俄语。另外七种语言（包括简体中文、Français 和 Bahasa Indonesia）在“外观”中选择：窗口标题栏里的调色板图标。' },
    ],

    altConnected: 'V2pn 窗口：左侧是“首页”，有快速连接和最近使用的节点；欧洲地图上德国高亮，标签为“Frankfurt 38 ms”；顶部是“断开连接”、“代理”模式和“全部走 VPN”路由；底部是延迟、本次会话流量和速度曲线',
    altRouting: '同一窗口，“哪些流量走 VPN”菜单已展开：三个预设、拦截广告开关和自定义规则',
    altPartner: 'V2pn 中的 Configra 标签页：用字符绘制的开关、地图和速度，右侧是服务器列表和“查找最快”按钮',
  },

  download: {
    title: '下载适用于 Windows 和 macOS 的 V2pn',
    description: '免费下载 V2pn：支持 Windows 10 和 11（x64、ARM64）以及 macOS 13.6+（Apple 芯片和 Intel）。提供安装程序、ZIP 压缩包和一条命令安装。需要您自己的订阅或节点链接。',
    h1: '下载 V2pn',
    lead: '适用于 Windows 和 macOS 的客户端。连接需要服务商提供的订阅或节点链接：V2pn 不出售服务器。',
    pick: '选择文件',
    detail: 'Windows 10 和 11、macOS 13.6 及更高版本',
    version: '版本 {v}',
    phone: '您正在使用手机。V2pn 运行在 Windows 和 macOS 电脑上：请在电脑上打开此页面。',
    altWindow: '连接前的 V2pn 窗口：未受保护、德国、法兰克福、“连接”按钮、模式与路由、欧洲地图和最近使用的节点列表',
    filesLabel: '所有文件',
    commandsTitle: '一条命令，不会弹出 SmartScreen 窗口',
    commandsText: '下载最新版本，对照发布版本的文件列表校验，在无需管理员权限的情况下安装 V2pn 并打开。如果电脑上有 v2rayN，V2pn 会接管它的节点和设置。',
    commandWin: 'Windows：终端（<kbd>Win</kbd>+<kbd>X</kbd>，“终端”）',
    commandMac: 'macOS：“应用程序”、“实用工具”、“终端”',
    portable: '想要免安装的文件夹？Windows 便携版 ZIP：<a href="/r/windows-x64-zip">x64</a> · <a href="/r/windows-arm64-zip">ARM64</a>。请解压到 Program Files 之外，然后运行 V2pn.exe。',
    stepsTitle: '下载之后',
    steps: [
      {
        title: '打开 V2pn',
        text: [
          'Windows：运行下载的安装程序并点击“安装”。如果 Windows 提示已保护您的电脑，点击“更多信息”，再点击“仍要运行”。不需要管理员权限。',
          'Mac：打开 DMG，把 V2pn 拖进“应用程序”。第一次需要允许运行：“系统设置”、“隐私与安全性”、“仍要打开”。',
          '在第一个界面选择语言。',
        ],
        alt: 'V2pn 首次启动：选择语言和“开始使用”按钮',
      },
      {
        title: '添加链接',
        text: [
          '复制服务商提供的订阅链接，或 vless://… 这样的节点链接。在“您的节点”这一步点击“粘贴链接”或添加订阅。',
          '服务商的机器人里有“Connect in V2pn”按钮吗？点击它：V2pn 会自己添加订阅。如果电脑上有 v2rayN、Hiddify 或 Clash，V2pn 还会提议把那里的节点迁移过来。',
        ],
        alt: '“您的节点”步骤：粘贴链接、添加订阅或从其他程序迁移',
      },
      {
        title: '点击“连接”',
        text: ['在同一步中，V2pn 会显示所选的节点、模式和路由。点击“连接”：连接检查通过后会出现“Proxy connected”或“VPN connected”。'],
        alt: '连接前的 V2pn 窗口：未受保护、德国、法兰克福、橙色的“连接”按钮，下方是“代理”模式和“全部走 VPN”路由',
      },
    ],
    stepsMore: '详细说明：<a class="link" href="/docs/install/">安装</a>、<a class="link" href="/docs/start/">首次连接</a>、<a class="link" href="/docs/move/">从其他程序迁移</a>。',
    stepsNote: '',
    trustTitle: '文件来自哪里',
    trustText: '文件来自 GitHub 上的发布版本。每个发布版本都用密钥签名，其公钥内置在 V2pn 中：无论从哪里下载，被改动或下载不完整的安装包它都不会安装。',
    allVersions: 'GitHub 上的所有版本',
    changelog: '更新内容',
  },

  docs: {
    title: 'V2pn 文档',
    description: '如何安装 V2pn、连接、选择模式和路由、从其他程序迁移节点、在终端中控制 V2pn，以及出现问题时怎么办。',
    kicker: '文档',
    forPeople: '用户',
    forProviders: '服务商',
    overview: '概览',
    guideRu: 'Руководство（俄语）',
    guideEn: 'Guide in English（英语）',
    schema: 'partner.schema.json',
    onThisPage: '本页内容',
    pager: '相邻页面',
    prev: '上一页',
    next: '下一页',
    guideRow: '服务商指南',
    guideRowText: '订阅标头、专属标签页、机器人按钮、验证码登录和特殊权限。提供英文和俄文版本。',
    breadcrumbDocs: '文档',
  },

  notFound: {
    title: '这里没有路',
    description: 'V2pn 网站上没有这个页面。',
    text: '网站上没有这个页面。上面的两条路都会带您去有页面的地方。',
    direct: '直连',
    server: '经服务器',
    toHome: '回到首页',
    toDocs: '前往文档',
  },
};
