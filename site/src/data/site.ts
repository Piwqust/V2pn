// What the pages share that is not a sentence: the version, the addresses, the files and the commands. Every sentence
// lives in src/i18n/<language>.ts. Facts come from the app (docs/V2PN-UX.md, README.ru.md) and CHANGELOG.md.
//
// - The version is the newest "## x.y.z" heading of CHANGELOG.md at build time.
// - Downloads are the installer (setup.exe) for Windows and the DMG for macOS, through the hub's /r/<name> (counted
//   per day, short names in hub/lib/downloads.mjs). The portable Windows zip is /r/windows-<arch>-zip.
// - The pings on the pages (38 мс and so on) are examples from the demo subscription in the screenshots, and say so.
import fs from 'node:fs';
import path from 'node:path';

// The build runs in site/ and bundles this module into dist/, so a path relative to the module's own file points
// nowhere once built (the version used to vanish from every page without a word): read it from the working folder.
function latestVersion(): string {
  const candidates = [path.resolve(process.cwd(), '../CHANGELOG.md'), path.resolve(process.cwd(), 'CHANGELOG.md')];
  for (const file of candidates) {
    try {
      const version = /^## (\d+\.\d+\.\d+)\s*$/m.exec(fs.readFileSync(file, 'utf8'))?.[1];
      if (version) return version;
    } catch {
      // try the next one
    }
  }
  throw new Error('site.ts: no "## x.y.z" heading found in CHANGELOG.md (looked in ' + candidates.join(', ') + ')');
}

export const site = {
  name: 'V2pn',
  url: 'https://v2pn.angleford.co',
  repo: 'https://github.com/Piwqust/V2pn',
  version: latestVersion(),
};

export const links = {
  releases: `${site.repo}/releases`,
  changelog: `${site.repo}/blob/v2pn/CHANGELOG.md`,
  license: `${site.repo}/blob/v2pn/LICENSE`,
  issues: `${site.repo}/issues/new/choose`,
  security: `${site.repo}/blob/v2pn/SECURITY.md`,
  upstream: 'https://github.com/2dust/v2rayN',
};

export type DownloadKey = 'windows-x64' | 'windows-arm64' | 'macos-arm64' | 'macos-x64';
export type Download = { key: DownloadKey; os: 'win' | 'mac'; href: string; file: string };
export const downloads: Download[] = [
  { key: 'windows-x64', os: 'win', href: '/r/windows-x64', file: 'V2pn-windows-x64-setup.exe' },
  { key: 'windows-arm64', os: 'win', href: '/r/windows-arm64', file: 'V2pn-windows-arm64-setup.exe' },
  { key: 'macos-arm64', os: 'mac', href: '/r/macos-arm64', file: 'V2pn-macos-arm64.dmg' },
  { key: 'macos-x64', os: 'mac', href: '/r/macos-x64', file: 'V2pn-macos-x64.dmg' },
];

// The one-line installers come straight from the GitHub release, not through the hub's /r/: what people pipe into a
// shell must not depend on the site's server.
export const commands = {
  win: `irm ${site.repo}/releases/latest/download/install.ps1 | iex`,
  mac: `curl -fsSL ${site.repo}/releases/latest/download/install.sh | bash`,
};

export { traffic } from './routes';

// Where each of the three decisions sits in the window (fractions of the screenshot): the frame that moves over it.
export const decisionFocus = [
  { x: 0.016, y: 0.2, w: 0.228, h: 0.162 },
  { x: 0.476, y: 0.325, w: 0.157, h: 0.06 },
  { x: 0.535, y: 0.383, w: 0.34, h: 0.592 },
];
