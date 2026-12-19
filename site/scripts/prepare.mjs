// Before every build: files the site serves whose one source lives elsewhere in the repository (none is committed here).
//   docs/partners/partner.schema.json -> static/providers/guide/partner.schema.json (the guide links it)
//   the app's map, cities and flags, its drawings of characters -> static/assets/tab/ (the tab editor draws a tab as V2pn does)
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const site = path.dirname(path.dirname(fileURLToPath(import.meta.url)));
const repo = path.dirname(site);
const app = path.join(repo, 'v2rayN', 'v2rayN.Desktop');

const copies = [
  ['docs/partners/partner.schema.json', 'static/providers/guide/partner.schema.json'],
  ['v2rayN/v2rayN.Desktop/Assets/Tab/signs.json', 'static/assets/tab/signs.json'],
];
for (const [from, to] of copies) {
  const dest = path.join(site, to);
  fs.mkdirSync(path.dirname(dest), { recursive: true });
  fs.copyFileSync(path.join(repo, from), dest);
}

const tab = path.join(site, 'static', 'assets', 'tab');
const flags = path.join(tab, 'flags');
fs.mkdirSync(flags, { recursive: true });
const flagFiles = fs.readdirSync(path.join(app, 'Assets', 'Flags')).filter((f) => f.endsWith('.png'));
for (const f of flagFiles) fs.copyFileSync(path.join(app, 'Assets', 'Flags', f), path.join(flags, f));

// WorldMap.Project: a Mercator map, its top edge at 83.5 degrees.
const world = JSON.parse(fs.readFileSync(path.join(app, 'Assets', 'Map', 'world.json'), 'utf8'));
const scale = world.width / (2 * Math.PI);
const north = (lat) => -scale * Math.log(Math.tan(Math.PI / 4 + (lat * Math.PI) / 360));
const project = (lat, lon) => [world.width / 2 + (scale * lon * Math.PI) / 180, north(lat) - north(83.5)].map((v) => Math.round(v * 10) / 10);

// MapCities.cs: new("DE", 50.11, 8.68, "Frankfurt", "Франкфурт", ["frankfurt", "франкфурт"]) and ["RU"] = (55.76, 37.62).
const source = fs.readFileSync(path.join(app, 'Common', 'MapCities.cs'), 'utf8');
const cities = [...source.matchAll(/new\("([A-Z]{2})", (-?[\d.]+), (-?[\d.]+), "[^"]+", "([^"]+)", \[([^\]]+)\]\)/g)]
  .map(([, code, lat, lon, name, aliases]) => [code, ...project(Number(lat), Number(lon)), name, [...aliases.matchAll(/"([^"]+)"/g)].map((m) => m[1])]);
const anchors = Object.fromEntries([...source.matchAll(/\["([A-Z]{2})"\] = \((-?[\d.]+), (-?[\d.]+)\)/g)].map(([, code, lat, lon]) => [code, project(Number(lat), Number(lon))]));
if (cities.length < 40 || Object.keys(anchors).length < 3) throw new Error('prepare: MapCities.cs reads differently now; mend the expressions here');
const countries = Object.fromEntries(Object.entries(world.countries).filter(([code]) => code !== 'AQ')
  .map(([code, c]) => [code, { at: anchors[code] ?? [c.x, c.y], box: c.b, ru: c.ru, en: c.en, d: c.d }]));
fs.writeFileSync(path.join(tab, 'world.json'), JSON.stringify({ countries, cities }));

console.log(`prepare: ${copies.length} file(s), ${flagFiles.length} flags, the map and ${cities.length} cities from the repository`);
