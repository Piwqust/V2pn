// /llms.txt: what the site is and where its documentation is, in plain Markdown, for AI assistants and search that
// answer from a page's text. Built from the English docs (title, description) so it never goes stale.
import { getCollection } from 'astro:content';
import { site, links } from '../data/site';
import { langInfo, locales, localePath, t } from '../i18n';

export async function GET() {
  const docs = (await getCollection('docs')).filter((e) => e.id.startsWith('en/')).sort((a, b) => a.data.order - b.data.order);
  const url = (path: string) => new URL(path, site.url).href;
  const lines = [
    '# V2pn',
    '',
    '> V2pn is a free, open-source (GPL-3.0) VPN client for Windows 10 and 11 and macOS 13.6+, built on v2rayN with the Xray, sing-box and mihomo cores. It does not sell servers: you bring a subscription or a server link from your VPN provider (VLESS, VMess, Trojan, Shadowsocks, Hysteria2, TUIC, WireGuard). One window with three decisions: the server, Proxy or VPN, and what goes through the VPN (three presets: Russian sites direct, only blocked sites, everything through the VPN).',
    '',
    `Latest version: ${site.version}. Source code and releases: ${site.repo}. Changes of every version: ${links.changelog}.`,
    '',
    'What it does that v2rayN does not show: "Connected" only after a real check of the connection; a move to a working server of the same country when one stops answering; sites and programs that always go one way; an optional kill switch and blocking bypass; signed updates that roll back; a tab for the provider the person came from; control from a terminal or an AI assistant (`v2pnctl`, an MCP server).',
    '',
    '## Documentation (English)',
    '',
    ...docs.map((e) => `- [${e.data.title}](${url(localePath('en', `/docs/${e.id.split('/')[1]}/`))}): ${e.data.description}`),
    '',
    '## Download',
    '',
    `- [Download V2pn](${url(localePath('en', '/download/'))}): installers for Windows (x64, ARM64) and macOS (Apple silicon, Intel), a portable ZIP, and one-command installs.`,
    '',
    '## For VPN providers',
    '',
    `- [For providers](${url(localePath('en', '/providers/'))}): your subscription in V2pn with a tab of your own (screens, colours, plans and buttons made in an editor without code, installed by one button on your site or in your bot).`,
    `- [Provider guide](${url('/providers/guide/en/')}): the subscription headers V2pn reads, the form, sign-in by code, special rights.`,
    '',
    '## Other languages',
    '',
    ...locales.filter((l) => l !== 'en').map((l) => `- [${langInfo[l].native}](${url(localePath(l, '/'))}): ${t(l).site.description}`),
    '',
  ];
  return new Response(lines.join('\n'), { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
}
