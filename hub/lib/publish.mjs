// Publication: partner-<id>.zip for every live partner, partner-index.json signed with the hub's key
// (V2pnPartnerPublisher.IndexBytes / WriteOut, byte for byte in layout), the empty legacy partners.json
// V2pnPartnerPublisher still writes, and each partner's page /p/<id>/. A partner that fails to build can keep
// its previous verified pack until that listing expires.
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import { dotnetJson } from './jsonfmt.mjs';
import { colors as C } from './colors.mjs';
import { SLOT_OF, actionProblem, linkAllowed, packObject, packPictures, themeOf } from './look.mjs';
import { buildDownPage, buildPage } from './page.mjs';
import { routingBytes } from './routing.mjs';
import { MAX_MARK, MAX_TAB_ZIP, markName, readTab } from './tab.mjs';
import { MAX_ASSETS } from './tab-check.mjs';
import { buildTabPage } from './tab-page.mjs';
import { domainAllowed, domainsOverlap, hasHalf } from './validate.mjs';
import { makeZip, readZip } from './zip.mjs';
import { publicKeyOf, signature, verify } from './keys.mjs';

export const INDEX_FILE = 'partner-index.json';
export const LEGACY_INDEX_FILE = 'partners.json';
export const MAX_INDEX_BYTES = 256 * 1024;
export const MAX_PACK_BYTES = 64 * 1024;
export const MAX_ZIP_BYTES = 64 * 1024 + 8 * 1024 * 1024 + 3 * 64 * 1024 + 64 * 1024;

// routing.json of an approved routing right; its SHA-256 goes into the listing's "reviewed" (V2pnReviewedFiles).
// transport and core stay with the index the owner signs with the root key on his PC: the hub never offers them.
export const ROUTING_FILE = 'routing.json';
export const ROOT_ONLY_GRANTS = new Set(['transport', 'core']);
export const GRANT_ORDER = ['edition', 'account', 'actions', 'lock', 'routing', 'transport', 'core'];

const sha256 = buf => crypto.createHash('sha256').update(buf).digest('hex');

export function publishedStamp(date = new Date()) {
  return date.toISOString().replace(/\.\d{3}Z$/, 'Z');
}

// How long a partner stays in the index after a publication. The hub publishes again every day, so a partner lives on
// while the hub does; if the hub stops (or its key is taken and the hub shut down), its partners drop out of V2pn
// within two months. V2pn caps a hub-signed listing at published + 60 days, so the index says what V2pn will use.
export const HUB_TERM_DAYS = 60;

/** HUB_TERM_DAYS on from <today>: the until of a partner made on the hub, renewed by every publication. */
export function rollingUntil(today) {
  const d = new Date(`${today}T00:00:00Z`);
  d.setUTCDate(d.getUTCDate() + HUB_TERM_DAYS);
  return d.toISOString().slice(0, 10);
}

/**
 * The until a listing gets on <today>: HUB_TERM_DAYS on, or the partner's own term (<until>, an imported partner's)
 * when that ends sooner.
 */
export function listingUntil(until, today) {
  const rolling = rollingUntil(today);
  return until && until < rolling ? until : rolling;
}

/**
 * partner-index.json for <listings> ({id, name, domains, grants, until, reviewed?, pack: {file, size, sha256}, tab?}), by id.
 * "tab" is there for a provider with a tab of its own: {screens, accent, mark?: {file, size, sha256}}. V2pn asks the person about
 * the tab from these and the pack's size, before it downloads anything.
 */
export function indexBytes(listings, published, newline = '\n') {
  const partners = [...listings].sort((a, b) => (a.id < b.id ? -1 : a.id > b.id ? 1 : 0)).map(l => {
    const item = { id: l.id, name: l.name, domains: [...l.domains], grants: [...l.grants] };
    if (l.reviewed && Object.keys(l.reviewed).length) item.reviewed = { ...l.reviewed };
    item.until = l.until;
    item.pack = { file: l.pack.file, size: l.pack.size, sha256: l.pack.sha256 };
    if (l.tab) {
      const { screens, accent, mark } = l.tab;
      item.tab = { screens, accent, mark: mark && { file: mark.file, size: mark.size, sha256: mark.sha256 } };
    }
    return item;
  });
  return dotnetJson({ schema: 1, published, partners }, newline);
}

/**
 * One partner's pack: {listing, zip, packBytes, look, pictures, dropped}. <partner> is {id, name, domains, until, look,
 * approved: {account?, actions?, lock?, routing?}} with only the approved rights; <readUpload>(sha) gives a picture.
 * A cabinet or support link off the partner's domains (saved before the hub checked that) is left out and named in
 * <dropped>: the rest of the partner still goes out.
 */
export function buildPack(partner, readUpload, today) {
  const { look } = partner;
  const approved = partner.approved || {};
  const pictures = packPictures(look).map(p => ({ ...p, content: readUpload(p.sha) }));
  if (pictures.length > MAX_ASSETS) throw new Error(`${partner.id}: more than ${MAX_ASSETS} pictures, the mark and the logos with them`);
  for (const p of pictures) {
    if (!p.content) throw new Error(`${partner.id}: the picture ${p.key} is missing`);
    if (sha256(p.content) !== p.sha) throw new Error(`${partner.id}: the picture ${p.key} is damaged`);
    const size = C.imageSize(p.content);
    const fits = size && (p.key.startsWith('tab:') || C.SLOTS[SLOT_OF[p.key]].fits(size[0], size[1]));
    if (!fits || p.content.length > C.MAX_ASSET) {
      throw new Error(`${partner.id}: the picture ${p.key} does not fit its slot`);
    }
  }
  const dropped = [];
  const rawApi = approved.account?.api ?? '';
  const api = rawApi && domainAllowed(partner.domains, rawApi) ? rawApi : '';
  if (rawApi && !api) dropped.push('api');
  const actions = (approved.actions ?? []).filter(a => !actionProblem(a, api, partner.domains));
  if (actions.length !== (approved.actions?.length ?? 0)) dropped.push('actions');
  const links = { cabinet: '', support: '' };
  for (const key of Object.keys(links)) {
    const link = look.links?.[key] || '';
    if (link && !linkAllowed(link, partner.domains)) dropped.push(key);
    else links[key] = link;
  }
  const full = { ...look, links, api, login: Boolean(api && approved.account?.login), actions, lock: approved.lock === true };
  // Checked again with every publication: the partner's domains, which its tab's links must be on, may have changed.
  const tab = look.tab ? readTab(look.tab.data, partner.domains, name => pictures.some(p => p.name === name)) : null;
  const pack = packObject(partner.id, full, pictures);
  const files = pictures.map(p => ({ name: p.name, content: p.content }));
  const reviewed = {};
  if (approved.routing) {
    const bytes = routingBytes(approved.routing);
    files.push({ name: ROUTING_FILE, content: bytes });
    reviewed[ROUTING_FILE] = sha256(bytes);
  }
  pack.assets = files.map(f => ({ name: f.name, size: f.content.length, sha256: sha256(f.content) }))
    .sort((a, b) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0));
  // V2pn up to 1.8.1 would refuse the index of every partner for one such name.
  if (hasHalf(pack) || hasHalf(look.name || partner.name)) throw new Error(`${partner.id}: half of a character in its text`);
  const packBytes = dotnetJson(pack);
  if (packBytes.length > MAX_PACK_BYTES) throw new Error(`${partner.id}: partner.json is larger than 64 KB`);
  const zip = makeZip([{ name: 'partner.json', content: packBytes }, ...files]);
  if (tab && zip.length > MAX_TAB_ZIP) throw new Error(`${partner.id}: the tab with its pictures is larger than 5 MB`);
  const grants = ['edition'];
  if (full.api) grants.push('account');
  if (full.actions.length) grants.push('actions');
  if (full.lock) grants.push('lock');
  if (approved.routing) grants.push('routing');
  const listing = {
    id: partner.id,
    name: look.name || partner.name,
    domains: [...partner.domains],
    grants: GRANT_ORDER.filter(g => grants.includes(g)),
    reviewed,
    until: listingUntil(partner.until, today),
    pack: { file: `partner-${partner.id}.zip`, size: zip.length, sha256: sha256(zip) },
  };
  // The mark lies beside the packs too: V2pn's question shows it before anything is installed.
  const mark = tab ? pictures.find(p => p.key === 'mark' && p.content.length <= MAX_MARK)?.content : null;
  if (tab) {
    listing.tab = { ...tab };
    if (mark) listing.tab.mark = { file: markName(partner.id, 'mark.png'), size: mark.length, sha256: sha256(mark) };
  }
  return { listing, zip, packBytes, look: full, pictures, dropped, mark };
}

/** Reads a built pack back the way V2pn checks it (sizes, hashes, entries, id); throws on the first mismatch. */
export function verifyPack(listing, zip) {
  if (zip.length !== listing.pack.size || sha256(zip) !== listing.pack.sha256 || zip.length > MAX_ZIP_BYTES) throw new Error(`${listing.pack.file} is not the one the index names`);
  const entries = readZip(zip);
  const pack = JSON.parse(entries.get('partner.json')?.toString('utf8') ?? 'null');
  if (!pack || pack.schema !== 1 || pack.id !== listing.id) throw new Error(`${listing.pack.file}: partner.json does not belong to ${listing.id}`);
  const names = new Set(['partner.json']);
  for (const a of pack.assets || []) {
    const content = entries.get(a.name);
    if (!content || content.length !== a.size || sha256(content) !== a.sha256) throw new Error(`${listing.pack.file}: ${a.name} does not match partner.json`);
    names.add(a.name);
  }
  for (const name of entries.keys()) if (!names.has(name)) throw new Error(`${listing.pack.file} has ${name}, which partner.json does not list`);
  for (const [file, hash] of Object.entries(listing.reviewed || {})) {
    if (!pack.assets?.some(a => a.name === file && a.sha256 === hash)) throw new Error(`${listing.pack.file}: ${file} is not the reviewed one`);
  }
}

/**
 * Builds a publication and reports global problems separately from failed partner builds.
 * A partner taken down gets a page that says so instead of its pack.
 */
export function buildPublication(partners, { readUpload, today, published, origin, repo, previousListing }) {
  const problems = [];
  const notes = [];
  const failed = [];
  const built = [];
  const kept = [];
  const down = [];
  for (const partner of partners) {
    if (partner.until && partner.until <= today) continue;
    if (partner.state === 'down') {
      down.push({ id: partner.id, page: buildDownPage({ name: partner.look.name || partner.name }) });
      continue;
    }
    if (partner.state !== 'live') continue;
    try {
      const pack = buildPack(partner, readUpload, today);
      verifyPack(pack.listing, pack.zip);
      const pics = Object.fromEntries(pack.pictures.map(p => [p.key, p.content]));
      const about = { id: partner.id, name: pack.listing.name, domains: pack.listing.domains, origin };
      const page = pack.listing.tab
        ? buildTabPage({ ...about, tab: pack.look.tab.data, size: pack.listing.pack.size, mark: pics.mark,
          cabinet: pack.look.tab.data.links?.cabinet || pack.look.links.cabinet })
        : buildPage({ ...about, look: pack.look, theme: themeOf(pack.look), pictures: pics, repo });
      if (pack.dropped.length) notes.push({ partner: partner.id, links: pack.dropped });
      built.push({ ...pack, page });
    } catch (e) {
      const listing = previousListing?.(partner.id);
      if (listing) kept.push(listing);
      failed.push({ partner: partner.id, error: String(e.message || e), kept: Boolean(listing) });
    }
  }
  const listings = [...built.map(b => b.listing), ...kept];
  for (let i = 0; i < listings.length; i++) {
    for (let j = i + 1; j < listings.length; j++) {
      const clash = domainsOverlap(listings[i].domains, listings[j].domains);
      if (clash) problems.push(`${listings[i].id} and ${listings[j].id} both claim ${clash}`);
    }
  }
  const index = indexBytes(listings, published);
  if (index.length > MAX_INDEX_BYTES) problems.push('partner-index.json would be larger than 256 KB');
  return { problems, notes, failed, built, kept, down, index, legacy: indexBytes([], published) };
}

const downloadDir = publicDir => path.join(publicDir, 'partners', 'latest', 'download');

/** Reads the prior signed index on demand and checks each pack before keeping its listing. */
export function previousListings(publicDir, key, today) {
  const out = downloadDir(publicDir);
  let listings;
  return id => {
    try {
      if (!listings) {
        listings = new Map();
        const file = path.join(out, INDEX_FILE);
        if (fs.statSync(file).size > MAX_INDEX_BYTES) return null;
        const index = fs.readFileSync(file);
        if (!verify(publicKeyOf(key), index, fs.readFileSync(`${file}.sig`, 'utf8'))) return null;
        for (const listing of JSON.parse(index).partners) listings.set(listing.id, listing);
      }
      const listing = listings.get(id);
      if (!listing || listing.until <= today || listing.pack.file !== `partner-${id}.zip` || !isPublishedName(listing.pack.file)) return null;
      const zipFile = path.join(out, listing.pack.file);
      const size = fs.statSync(zipFile).size;
      if (size !== listing.pack.size || size > MAX_ZIP_BYTES || sha256(fs.readFileSync(zipFile)) !== listing.pack.sha256) return null;
      return listing;
    } catch {
      return null;
    }
  };
}

function stageFile(file, content) {
  const tmp = path.join(path.dirname(file), `.${path.basename(file)}.${crypto.randomBytes(4).toString('hex')}.tmp`);
  try {
    fs.writeFileSync(tmp, content, { mode: 0o644 });
    return tmp;
  } catch (e) {
    fs.rmSync(tmp, { force: true });
    throw e;
  }
}

function writeAtomic(file, content) {
  const tmp = stageFile(file, content);
  try {
    fs.renameSync(tmp, file);
  } finally {
    fs.rmSync(tmp, { force: true });
  }
}

function writeSignedIndex(file, content, key) {
  const sigFile = `${file}.sig`;
  const tmp = stageFile(file, content);
  let tmpSig;
  try {
    tmpSig = stageFile(sigFile, signature(key, content));
    fs.renameSync(tmp, file);
    fs.renameSync(tmpSig, sigFile);
  } finally {
    fs.rmSync(tmp, { force: true });
    if (tmpSig) fs.rmSync(tmpSig, { force: true });
  }
}

function pageTarget(dir) {
  if (!fs.lstatSync(dir, { throwIfNoEntry: false })?.isSymbolicLink()) return null;
  const target = fs.readlinkSync(dir);
  const prefix = `.${path.basename(dir)}.`;
  return target.startsWith(prefix) && /^[0-9a-f]{8}\.page$/.test(target.slice(prefix.length))
    ? path.join(path.dirname(dir), target) : null;
}

function replaceDir(dir, files) {
  const parent = path.dirname(dir);
  const id = path.basename(dir);
  const tag = crypto.randomBytes(4).toString('hex');
  const tmp = path.join(parent, `.${id}.${tag}.page`);
  const link = path.join(parent, `.${id}.${tag}.tmp`);
  const old = path.join(parent, `.${id}.${tag}.old`);
  const current = fs.lstatSync(dir, { throwIfNoEntry: false });
  const oldTarget = pageTarget(dir);
  const useLink = process.platform !== 'win32';
  let moved = false;
  fs.mkdirSync(tmp, { mode: 0o755 });
  try {
    for (const f of files) fs.writeFileSync(path.join(tmp, f.name), f.content, { mode: 0o644 });
    fs.chmodSync(tmp, 0o755);
    if (useLink) fs.symlinkSync(path.basename(tmp), link, 'dir');
    // Existing real directories need one migration before they can be replaced with a single rename.
    if (current && (!useLink || !current.isSymbolicLink())) {
      fs.renameSync(dir, old);
      moved = true;
    }
    fs.renameSync(useLink ? link : tmp, dir);
  } catch (e) {
    if (moved) fs.renameSync(old, dir);
    fs.rmSync(link, { force: true });
    fs.rmSync(tmp, { recursive: true, force: true });
    throw e;
  }
  if (moved) fs.rmSync(old, { recursive: true, force: true });
  if (oldTarget) fs.rmSync(oldTarget, { recursive: true, force: true });
}

export const isPublishedName = name => name === INDEX_FILE || name === `${INDEX_FILE}.sig` || name === LEGACY_INDEX_FILE
  || name === `${LEGACY_INDEX_FILE}.sig` || /^partner-[a-z0-9][a-z0-9-]{1,31}\.zip$/.test(name)
  || /^mark-[a-z0-9][a-z0-9-]{1,31}\.(png|webp|jpe?g)$/.test(name);

/**
 * Writes <publication> under <publicDir>: partners/latest/download/ (zips and marks first, then the indexes and their
 * signatures) and p/<id>/ for each partner, published or taken down. <previousPages> are the ids whose pages the hub
 * wrote before; the pages of the others are removed. Returns the ids of the pages now out.
 */
export function writePublication(publicDir, publication, key, previousPages = []) {
  const out = downloadDir(publicDir);
  fs.mkdirSync(out, { recursive: true });
  const keep = new Set([INDEX_FILE, `${INDEX_FILE}.sig`, LEGACY_INDEX_FILE, `${LEGACY_INDEX_FILE}.sig`]);
  for (const b of publication.built) {
    writeAtomic(path.join(out, b.listing.pack.file), b.zip);
    keep.add(b.listing.pack.file);
    if (b.mark) {
      writeAtomic(path.join(out, b.listing.tab.mark.file), b.mark);
      keep.add(b.listing.tab.mark.file);
    }
  }
  for (const listing of publication.kept) {
    keep.add(listing.pack.file);
    if (listing.tab?.mark) keep.add(listing.tab.mark.file);
  }
  writeSignedIndex(path.join(out, LEGACY_INDEX_FILE), publication.legacy, key);
  writeSignedIndex(path.join(out, INDEX_FILE), publication.index, key);
  for (const name of fs.readdirSync(out)) {
    if (isPublishedName(name) && !keep.has(name)) fs.rmSync(path.join(out, name), { force: true });
  }

  const pagesDir = path.join(publicDir, 'p');
  fs.mkdirSync(pagesDir, { recursive: true });
  const pages = publication.kept.map(listing => listing.id);
  for (const b of publication.built) {
    replaceDir(path.join(pagesDir, b.listing.id), b.page);
    pages.push(b.listing.id);
  }
  for (const d of publication.down) {
    replaceDir(path.join(pagesDir, d.id), d.page);
    pages.push(d.id);
  }
  for (const id of previousPages) {
    if (pages.includes(id) || !/^[a-z0-9][a-z0-9-]{1,31}$/.test(id)) continue;
    const dir = path.join(pagesDir, id);
    const target = pageTarget(dir);
    fs.rmSync(dir, { recursive: true, force: true });
    if (target) fs.rmSync(target, { recursive: true, force: true });
  }
  return pages;
}
