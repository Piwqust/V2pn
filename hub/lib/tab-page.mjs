// /p/<id>/ of a provider with a tab of its own (partner.json "tab"): where its button «Подключить через V2pn» leads.
// Two steps and nothing else: V2pn, then the tab. The ground, the cards and the words are in the tab's colours; the
// buttons are V2pn's own everywhere, so people learn one button. The page of a provider without a tab is page.mjs's.
// The prototype: docs/internal/providers/provider-tab.html, «Сайт провайдера» and the cases none, phone.
import fs from 'node:fs';
import { colors as C } from './colors.mjs';

const SCRIPT = fs.readFileSync(new URL('./tab-page-script.js', import.meta.url), 'utf8');
export const FORK_PATH = 'M0,0 L32,0 L32,40 L72,0 L104,0 L104,32 L85.255,32 L64,53.255 L64,112 L32,112 L32,72 L0,40 Z';
const FORK = `<svg viewBox="0 0 104 112" aria-hidden="true"><path fill="#FF3D1F" d="${FORK_PATH}"/></svg>`;
const TICK = '<svg class="tick" viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>';

const esc = s => String(s).replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]);

/** A size as V2pn says it (L.FileSize). */
export function sizeText(bytes, lang = 'ru') {
  const [kb, mb] = lang === 'ru' ? ['КБ', 'МБ'] : ['KB', 'MB'];
  if (bytes < 1024 * 1024) return `${Math.max(1, Math.floor((bytes + 512) / 1024))} ${kb}`;
  const n = Math.round(bytes / 1024 / 1024 * 10) / 10;
  return `${lang === 'ru' ? String(n).replace('.', ',') : n} ${mb}`;
}

/**
 * The page's colours from the tab's. Words have to read: ink that does not reach 4.5:1 on the ground or the card gives way
 * to black or white, whichever reads better on both.
 */
export function tabPageColours(look) {
  const bg = C.parse(look.colors.bg), card = C.parse(look.colors.card);
  const worst = c => Math.min(C.contrast(c, bg), C.contrast(c, card));
  let ink = C.parse(look.colors.ink);
  if (worst(ink) < C.TEXT) ink = worst(C.parse('#0B0B0D')) >= worst(C.WHITE) ? C.parse('#0B0B0D') : C.WHITE;
  // The quieter words: as much of the ground in them as still reads on both.
  let soft = ink;
  for (const a of [0.66, 0.74, 0.82, 0.9]) {
    const mixed = C.over(ink, card, a);
    if (worst(mixed) >= C.TEXT) { soft = mixed; break; }
  }
  const dark = C.contrast(C.WHITE, card) > C.contrast(C.parse('#0B0B0D'), card);
  return { bg: C.hex(bg), card: C.hex(card), ink: C.hex(ink), soft: C.hex(soft), line: C.rgba(ink, 0.14), dark };
}

function strings(name, size) {
  return {
    ru: {
      title: `${name} в V2pn`, via: 'через V2pn',
      h1: `Два шага, и «${name}» на этом компьютере`,
      s1: 'Скачайте V2pn', free: 'Бесплатно, для Windows и Mac.',
      gotWin: 'Запустите скачанный файл. Если Windows покажет синее окно, нажмите «Подробнее», потом «Выполнить в любом случае».',
      gotMac: 'Откройте скачанный файл и перетащите V2pn в «Программы». В первый раз разрешите запуск в настройках: «Конфиденциальность и безопасность», «Всё равно открыть».',
      getWin: 'Скачать для Windows', getMac: 'Скачать для Mac', winArm: 'Windows на ARM', winX64: 'Windows на x64', macIntel: 'Mac на Intel',
      s2: 'Установили? Вернитесь сюда', open: 'Открыть в V2pn',
      openSub: 'Подписка подставится сама, копировать ничего не нужно.',
      openAlone: 'Во вкладке можно войти или вставить ссылку на подписку.',
      hint: `V2pn уже стоит? Сразу жмите вторую кнопку. Добавится вкладка «${name}», ${size}.`,
      silent: 'Ничего не открылось? V2pn ещё не установлен или старой версии. Скачайте его в первом шаге и нажмите кнопку ещё раз.',
      bad: `Ссылка неполная или подписка не от «${name}». Нажмите кнопку в кабинете провайдера ещё раз.`,
      personal: 'Ссылка на эту страницу личная: по ней подключаются к вашей подписке.',
      phoneH1: 'Откройте это на компьютере', phoneText: 'V2pn работает на Windows и Mac. Отправьте себе ссылку и откройте её там.',
      send: 'Отправить себе', copy: 'Скопировать ссылку', copied: 'Скопировано',
      onPhone: 'Нужен VPN на телефоне?', cabinet: 'Открыть кабинет провайдера',
      what: 'Что такое V2pn', report: 'Пожаловаться', reportText: 'Что не так? Можно не писать.', reportSend: 'Отправить',
      reportDone: 'Жалоба отправлена. Модератор V2pn посмотрит.', reportFail: 'Не получилось отправить. Попробуйте позже.',
      skip: 'К содержанию',
    },
    en: {
      title: `${name} in V2pn`, via: 'with V2pn',
      h1: `Two steps, and ${name} is on this computer`,
      s1: 'Download V2pn', free: 'Free, for Windows and Mac.',
      gotWin: 'Run the file you downloaded. If Windows shows a blue window, press “More info”, then “Run anyway”.',
      gotMac: 'Open the file you downloaded and drag V2pn to Applications. The first time, allow it in the settings: Privacy & Security, “Open Anyway”.',
      getWin: 'Download for Windows', getMac: 'Download for Mac', winArm: 'Windows on ARM', winX64: 'Windows on x64', macIntel: 'Mac with Intel',
      s2: 'Installed? Come back here', open: 'Open in V2pn',
      openSub: 'The subscription goes in by itself, there is nothing to copy.',
      openAlone: 'Sign in or paste your subscription link in the tab.',
      hint: `V2pn is here already? Press the second button. It adds ${name}'s tab, ${size}.`,
      silent: 'Nothing opened? V2pn is not installed yet, or is an old version. Download it in the first step and press the button again.',
      bad: `The link is cut off, or the subscription is not ${name}'s. Press the button in the provider's account again.`,
      personal: 'The link to this page is personal: it connects to your subscription.',
      phoneH1: 'Open this on a computer', phoneText: 'V2pn runs on Windows and Mac. Send yourself the link and open it there.',
      send: 'Send it to myself', copy: 'Copy the link', copied: 'Copied',
      onPhone: 'Need a VPN on the phone?', cabinet: "Open the provider's account",
      what: 'What V2pn is', report: 'Report', reportText: 'What is wrong? You may leave it empty.', reportSend: 'Send',
      reportDone: 'Report sent. A V2pn moderator will look at it.', reportFail: 'Could not send it. Try again later.',
      skip: 'Skip to content',
    },
  };
}

/**
 * The files of /p/<id>/ for a provider with a tab: index.html, page.js and its mark. <size> is the pack's zip in bytes,
 * <cabinet> where a phone's owner is sent on (the provider's own site), or ''.
 */
export function buildTabPage({ id, name, domains, tab, size, mark, cabinet = '', origin, home = '/' }) {
  const c = tabPageColours(tab.look);
  const text = strings(name, sizeText(size));
  text.en.hint = strings(name, sizeText(size, 'en')).en.hint;
  const ru = text.ru;
  const r = Math.min(tab.look.radius, 22);
  const w = key => `data-t="${key}">${esc(ru[key])}`;
  const logo = mark ? '<img class="mark" src="mark.png" alt="" width="34" height="34">' : `<span class="mark letter" aria-hidden="true">${esc(name.trim().charAt(0).toUpperCase())}</span>`;
  const accent = C.parse(tab.look.colors.accent);
  const onAccent = C.contrast(C.parse('#0B0B0D'), accent) >= C.contrast(C.WHITE, accent) ? '#0B0B0D' : '#FFFFFF';
  const data = JSON.stringify({ id, name, domains, text }).replace(/</g, '\\u003c');
  // V2pn's button: near-black on light cards, near-white on dark ones. The quiet one is an outline until its turn comes.
  const [face, word] = c.dark ? ['#F4F4F6', '#0E0E11'] : ['#111113', '#FFFFFF'];
  const html = `<!doctype html>
<html lang="ru">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, viewport-fit=cover">
<title>${esc(ru.title)}</title>
<meta name="description" content="${esc(`Вкладка «${name}» в V2pn, бесплатном VPN-клиенте для Windows и Mac: два шага.`)}">
<meta name="robots" content="noindex">
<meta name="referrer" content="no-referrer">
<link rel="canonical" href="${esc(origin)}/p/${esc(id)}/">
<meta property="og:type" content="website">
<meta property="og:site_name" content="V2pn">
<meta property="og:title" content="${esc(ru.title)}">
<meta property="og:description" content="${esc(ru.h1)}">
<meta property="og:url" content="${esc(origin)}/p/${esc(id)}/">
<meta property="og:image" content="${esc(origin)}/share.png">
<meta name="theme-color" content="${c.bg}">
<link rel="icon" href="${mark ? 'mark.png' : '/favicon.svg'}">
<link rel="preload" href="/assets/fonts/inter-tight-cyrillic.woff2" as="font" type="font/woff2" crossorigin>
<style>
@font-face { font-family: "Inter Tight"; src: url(/assets/fonts/inter-tight-cyrillic.woff2) format("woff2"); font-weight: 200 800; font-display: swap; unicode-range: U+0301, U+0400-045F, U+0490-0491, U+04B0-04B1, U+2116; }
@font-face { font-family: "Inter Tight"; src: url(/assets/fonts/inter-tight-latin.woff2) format("woff2"); font-weight: 200 800; font-display: swap; unicode-range: U+0000-00FF, U+0131, U+0152-0153, U+2000-206F, U+20AC, U+2122, U+2212; }
@font-face { font-family: Inter; src: url(/assets/fonts/inter-cyrillic.woff2) format("woff2"); font-weight: 400 600; font-display: swap; unicode-range: U+0301, U+0400-045F, U+0490-0491, U+04B0-04B1, U+2116; }
@font-face { font-family: Inter; src: url(/assets/fonts/inter-latin.woff2) format("woff2"); font-weight: 400 600; font-display: swap; unicode-range: U+0000-00FF, U+0131, U+0152-0153, U+2000-206F, U+20AC, U+2122, U+2212; }
:root { color-scheme: ${c.dark ? 'dark' : 'light'}; --bg: ${c.bg}; --card: ${c.card}; --ink: ${c.ink}; --soft: ${c.soft}; --line: ${c.line}; --face: ${face}; --word: ${word}; --r: ${r}px; --br: ${Math.min(r, 14)}px;
  --text: Inter, "Segoe UI", system-ui, -apple-system, sans-serif; --head: "Inter Tight", Inter, system-ui, sans-serif; }
* { box-sizing: border-box; }
html { -webkit-text-size-adjust: 100%; }
body { margin: 0; min-height: 100vh; min-height: 100svh; display: flex; flex-direction: column; background: var(--bg); color: var(--ink); font: 400 17px/1.5 var(--text); -webkit-font-smoothing: antialiased; }
h1, h2, p { margin: 0; }
a { color: inherit; text-underline-offset: 3px; }
button { font: inherit; color: inherit; }
[hidden] { display: none !important; }
:focus-visible { outline: 2px solid var(--ink); outline-offset: 3px; border-radius: 6px; }
.skip { position: fixed; left: 16px; top: 10px; z-index: 2; padding: 10px 16px; background: var(--face); color: var(--word); border-radius: 10px; translate: 0 -200%; }
.skip:focus-visible { translate: none; }
header { display: flex; align-items: center; gap: 12px; padding: 26px clamp(20px, 4vw, 48px); }
.mark { width: 34px; height: 34px; border-radius: 9px; display: block; flex: none; }
.letter { display: grid; place-items: center; background: ${C.hex(accent)}; color: ${onAccent}; font: 600 17px/1 var(--head); }
header b { font: 600 21px/1.2 var(--head); letter-spacing: -.01em; overflow-wrap: anywhere; }
header span.via { margin-left: auto; color: var(--soft); font-size: 15px; white-space: nowrap; }
main { flex: 1; display: grid; align-content: center; gap: 14px; width: min(100% - 40px, 860px); margin: 0 auto; padding: 32px 0 72px; outline: none; }
h1 { font: 600 clamp(30px, 2.4vw + 14px, 42px)/1.12 var(--head); letter-spacing: -.025em; margin-bottom: 18px; text-wrap: balance; }
.step { display: grid; grid-template-columns: 44px minmax(0, 1fr) auto; gap: 6px 20px; align-items: center; padding: 24px; background: var(--card); border-radius: var(--r); transition: opacity 200ms ease-out; }
.num { width: 44px; height: 44px; border-radius: 50%; display: grid; place-items: center; background: color-mix(in srgb, var(--ink) 9%, var(--card)); font: 600 18px/1 var(--head); font-variant-numeric: tabular-nums; }
.num .tick { display: none; width: 22px; height: 22px; fill: none; stroke: currentColor; stroke-width: 2.4; stroke-linecap: round; stroke-linejoin: round; }
.done .num .tick { display: block; } .done .num i { display: none; } .num i { font-style: normal; }
h2 { font: 600 20px/1.3 var(--head); letter-spacing: -.01em; }
.step p { color: var(--soft); font-size: 16px; text-wrap: pretty; }
.act { display: grid; gap: 10px; justify-items: end; }
.v2 { display: inline-flex; align-items: center; justify-content: center; gap: 11px; min-height: 54px; padding: 0 22px; border: 1.5px solid transparent; border-radius: var(--br); background: var(--face); color: var(--word);
  font: 600 16px/1.1 var(--text); text-decoration: none; white-space: nowrap; cursor: pointer; transition: background-color 160ms ease-out, color 160ms ease-out, border-color 160ms ease-out, transform 120ms ease-out; }
.v2 svg { width: 17px; height: 18px; flex: none; }
.v2:active { transform: scale(.985); }
.v2:focus-visible { border-radius: var(--br); }
.quiet, .step:not(.now) #open, .done #get-link { background: transparent; color: var(--ink); border-color: var(--line); }
@media (hover: hover) { .v2:hover { background: color-mix(in srgb, var(--face) 88%, var(--word)); } .quiet:hover, .step:not(.now) #open:hover, .done #get-link:hover { background: color-mix(in srgb, var(--ink) 6%, transparent); border-color: color-mix(in srgb, var(--ink) 34%, transparent); } }
.more { display: flex; gap: 14px; font-size: 14px; color: var(--soft); }
.more a { padding: 4px 0; }
.note { color: var(--soft); font-size: 15px; padding: 2px 24px 0; text-wrap: pretty; }
.say { padding: 14px 24px; border-radius: var(--r); background: color-mix(in srgb, var(--ink) 7%, var(--bg)); font-size: 16px; }
footer { padding: 0 clamp(20px, 4vw, 48px) 26px; color: var(--soft); font-size: 14px; }
footer .row { display: flex; flex-wrap: wrap; gap: 6px 22px; align-items: center; }
footer button.ln { border: 0; padding: 6px 0; background: none; text-decoration: underline; text-underline-offset: 3px; cursor: pointer; }
footer a { padding: 6px 0; }
.langs { margin-left: auto; display: flex; gap: 2px; }
.langs button { border: 0; background: none; padding: 6px 10px; border-radius: 8px; cursor: pointer; }
.langs button[aria-pressed=true] { color: var(--ink); font-weight: 600; }
.report { display: grid; gap: 10px; max-width: 30em; margin-top: 12px; }
.report textarea { font: inherit; color: var(--ink); background: var(--card); border: 1px solid var(--line); border-radius: 10px; padding: 10px 12px; resize: vertical; }
.report .v2 { justify-self: start; min-height: 42px; font-size: 15px; }
.phone { display: none; }
.is-phone .pc { display: none !important; }
.is-phone .phone { display: grid; gap: 14px; }
.is-phone main { align-content: start; padding-top: 18px; }
.phone .v2 { width: 100%; }
.phone p { color: var(--soft); }
.phone hr { width: 100%; border: 0; border-top: 1px solid var(--line); margin: 10px 0 2px; }
@media (max-width: 760px) { .step { grid-template-columns: 44px minmax(0, 1fr); padding: 20px; } .act { grid-column: 1 / -1; justify-items: stretch; margin-top: 10px; } .more { justify-content: center; } .note { padding-inline: 4px; } }
@media (prefers-reduced-motion: reduce) { * { transition: none !important; } }
</style>
</head>
<body>
<a class="skip" href="#main" ${w('skip')}</a>
<header>${logo}<b>${esc(name)}</b><span class="via" ${w('via')}</span></header>
<main id="main" tabindex="-1">
  <h1 class="pc" ${w('h1')}</h1>
  <p class="say pc" id="bad" role="status" hidden ${w('bad')}</p>
  <section class="step pc" id="step-1">
    <span class="num"><i>1</i>${TICK}</span>
    <div><h2 ${w('s1')}</h2><p id="step-1-text">${esc(ru.free)}</p></div>
    <div class="act"><a class="v2" id="get-link" href="/r/windows-x64" data-get>${FORK}<span id="get">${esc(ru.getWin)}</span></a>
      <div class="more"><a id="other" href="/r/windows-arm64" data-get>${esc(ru.winArm)}</a><a id="elsewhere" href="/r/macos-arm64" data-get>${esc(ru.getMac)}</a></div></div>
  </section>
  <section class="step pc" id="step-2">
    <span class="num"><i>2</i></span>
    <div><h2 ${w('s2')}</h2><p id="step-2-text">${esc(ru.openAlone)}</p></div>
    <div class="act"><a class="v2" id="open" href="v2pn://add?partner=${esc(id)}">${FORK}<span ${w('open')}</span></a></div>
  </section>
  <p class="say pc" id="silent" role="status" hidden ${w('silent')}</p>
  <p class="note pc" ${w('hint')}</p>
  <section class="phone">
    <h1 ${w('phoneH1')}</h1>
    <p ${w('phoneText')}</p>
    <button type="button" class="v2" id="send"><span ${w('send')}</span></button>
    <button type="button" class="v2 quiet" id="copy"><span ${w('copy')}</span></button>
    <p id="personal" hidden ${w('personal')}</p>
${cabinet ? `    <hr>
    <p ${w('onPhone')}</p>
    <a href="${esc(cabinet)}" rel="noopener" ${w('cabinet')}</a>
` : ''}  </section>
</main>
<footer>
  <div class="row"><a href="${esc(home)}" ${w('what')}</a><button type="button" class="ln" id="report-open" ${w('report')}</button>
    <span class="langs" role="group" aria-label="Язык, language"><button type="button" data-lang="ru" aria-pressed="true">RU</button><button type="button" data-lang="en" aria-pressed="false">EN</button></span></div>
  <form class="report" id="report" hidden><label for="report-text" ${w('reportText')}</label><textarea id="report-text" maxlength="1000" rows="3"></textarea>
    <button type="submit" class="v2" id="report-send" ${w('reportSend')}</button><span id="report-state" role="status"></span></form>
</footer>
<script type="application/json" id="page-data">${data}</script>
<script src="page.js"></script>
</body>
</html>
`;
  const out = [
    { name: 'index.html', content: Buffer.from(html, 'utf8') },
    { name: 'page.js', content: Buffer.from(SCRIPT, 'utf8') },
  ];
  if (mark) out.push({ name: 'mark.png', content: mark });
  return out;
}

/** The button a provider puts on its own site or into a letter: one link, styled in place, nothing loaded from anywhere. */
export function buttonHtml({ origin, id, label = 'Подключить через V2pn' }) {
  return `<a href="${esc(origin)}/p/${esc(id)}/#sub=ССЫЛКА_НА_ПОДПИСКУ" style="display:inline-flex;align-items:center;justify-content:center;gap:11px;height:54px;padding:0 24px;border-radius:12px;background:#111113;color:#fff;font:600 16px/1 system-ui,-apple-system,'Segoe UI',sans-serif;text-decoration:none"><svg width="17" height="18" viewBox="0 0 104 112" aria-hidden="true"><path fill="#FF3D1F" d="${FORK_PATH}"/></svg>${esc(label)}</a>`;
}
