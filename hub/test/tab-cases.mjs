// Tabs that break one rule each, made from the demo provider's (tools/demo/themes/kontur): the hub's reader (lib/tab.mjs) and
// V2pn's (V2pnTabReader, through make-csharp-fixture.mjs and V2pnHubFixtureTests.cs) must refuse them with the same words.
import fs from 'node:fs';

export const konturFolder = new URL('../../tools/demo/themes/kontur/', import.meta.url);
export const DOMAINS = ['sub.kontur.example'];
export const PICTURES = ['mark.png', 'hero.png'];

export const konturTab = () => JSON.parse(fs.readFileSync(new URL('partner.json', konturFolder), 'utf8')).tab;

const DRAWING = { id: 'p', kind: 'ascii', look: 'always', w: 4, h: 3, art: '  /\\\r\n /##\\', lit: '\n  11' };

const NIGHT = { bg: '#121211', card: '#1D1D1B', ink: '#E9E9E5', accent: '#FF7A2F', extra: '#E9E9E5' };

const CHANGES = {
  'as it is': () => {},
  'a picture of the pack': t => { t.pages[0].blocks.push({ id: 'p', kind: 'picture', w: 4, h: 3, src: 'hero.png' }); },
  'a support link on the parent site': t => { t.links.support = 'https://help.kontur.example/'; },
  'a script field': t => { t.script = 'alert(1)'; },
  'a block with markup': t => { t.pages[0].blocks[0].html = '<b>'; },
  'an unknown block': t => { t.pages[0].blocks[0].kind = 'webview'; },
  'a block named like an object\'s own field': t => { t.pages[0].blocks[0].kind = 'constructor'; },
  'a look the block does not have': t => { t.pages[0].blocks[0].look = 'huge'; },
  'a look where there are none': t => { t.pages[4].blocks[1].look = 'flat'; },
  'a look a map does not have': t => { t.pages[0].blocks[1].look = 'flat'; },
  'a picture from elsewhere': t => { t.pages[0].blocks.push({ id: 'p', kind: 'picture', w: 4, h: 3, src: 'https://evil.example/x.png' }); },
  'a picture that is not there': t => { t.pages[0].blocks.push({ id: 'p', kind: 'picture', w: 4, h: 3, src: 'other.png' }); },
  'a payment link elsewhere': t => { t.links.pay = 'https://kontur.example.evil.com/pay'; },
  'a payment link without https': t => { t.links.pay = 'http://kontur.example/pay'; },
  'a javascript link': t => { t.links.cabinet = 'javascript:alert(1)'; },
  'a link on a name in Cyrillic': t => { t.links.cabinet = 'https://кабинет.kontur.example/вход?x=1'; },
  'a link with a port and a dot': t => { t.links.cabinet = 'https://KONTUR.example.:8443'; },
  'a link with three slashes': t => { t.links.support = 'https:///t.me/x'; },
  'a link with a backslash': t => { t.links.pay = 'https://kontur.example\\pay'; },
  'a link with an escaped dot': t => { t.links.support = 'https://t%2Eme/x'; },
  'a link with an empty name': t => { t.links.pay = 'https://:@kontur.example/'; },
  'a link with two dots': t => { t.links.pay = 'https://lk..kontur.example/'; },
  'a link with a dot in front': t => { t.links.pay = 'https://.kontur.example/'; },
  'a link with a sign in the host': t => { t.links.pay = "https://a'b.kontur.example/"; },
  'a link with another sign in the host': t => { t.links.pay = 'https://a$b.kontur.example/'; },
  'half an emoji in a word': t => { t.words.on = 'Ok \ud83d'; },
  'half an emoji in a title': t => { t.pages[0].blocks[0].title = '\ude00 Ok'; },
  'half an emoji in a name of a screen': t => { t.pages[0].name = 'A\ud83d'; },
  'half an emoji in a link': t => { t.links.pay = 'https://kontur.example/\ud83d'; },
  'a whole emoji': t => { t.words.on = 'Ok \ud83d\ude00'; },
  'mail elsewhere': t => { t.links.mail = 'help@evil.example'; },
  'mail in Telegram': t => { t.links.mail = 'help@t.me'; },
  'a colour by name': t => { t.look.colors.bg = 'red'; },
  'no colour': t => { delete t.look.colors.extra; },
  'a font of its own': t => { t.look.text = 'Comic Sans MS'; },
  'a radius with a fraction': t => { t.look.radius = 12.5; },
  'a radius past the end': t => { t.look.radius = 41; },
  'lines that are not yes or no': t => { t.look.lines = 'yes'; },
  'a word left out': t => { delete t.words.on; },
  'a word too long': t => { t.words.on = 'x'.repeat(25); },
  'a word of spaces': t => { t.words.go = '   '; },
  'a word that turns the line around': t => { t.words.go = 'a\u202Eb'; },
  'no screens': t => { t.pages = []; },
  'seven screens': t => { while (t.pages.length < 7) t.pages.push({ ...t.pages[1], id: `x${t.pages.length}` }); },
  'two screens with one id': t => { t.pages[1].id = 'home'; },
  'two blocks with one id': t => { t.pages[0].blocks[1].id = 'a'; },
  'an id with a capital letter': t => { t.pages[0].id = 'Home'; },
  'seventeen blocks': t => { t.pages[0].blocks = Array.from({ length: 17 }, (_, i) => ({ id: `b${i}`, kind: 'text', w: 4, h: 1 })); },
  'a block wider than the screen': t => { t.pages[0].blocks[0].w = 13; },
  'an icon V2pn does not have': t => { t.pages[0].icon = 'skull'; },
  'a tap V2pn does not know': t => { t.pages[0].blocks.push({ id: 'p', kind: 'button', w: 4, h: 1, tap: 'run' }); },
  'a tone V2pn does not have': t => { t.pages[0].blocks[0].tone = 'neon'; },
  'a name too long': t => { t.pages[0].name = 'Очень длинное имя'; },
  'a version with spaces': t => { t.version = '1 0'; },
  'another navigation': t => { t.nav = 'right'; },
  'a drawing of characters': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING }); },
  'a graph in characters': t => { t.v = 2; t.pages[0].blocks[2].look = 'speed-ascii'; },
  'a drawing in a tab of the first format': t => { t.pages[0].blocks.push({ ...DRAWING }); },
  'a graph in characters in the first format': t => { t.pages[0].blocks[2].look = 'ping-ascii'; },
  'a drawing with a letter V2pn does not draw': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING, art: 'ж' }); },
  'a drawing with a tab in it': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING, art: '\t#' }); },
  'a drawing too wide': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING, art: '#'.repeat(161) }); },
  'a drawing too tall': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING, art: '#\n'.repeat(100) }); },
  'a drawing with spaces past its end': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING, art: `#${' '.repeat(300)}` }); },
  'lamps that are not ones': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING, lit: '2' }); },
  'a drawing as large as it may be': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING, art: Array(100).fill('#'.repeat(160)).join('\n') }); },
  'a switch, a globe, a race and a chain': t => {
    t.v = 2;
    t.pages[0].blocks[0].look = 'lever';
    t.pages[0].blocks[1].look = 'globe';
    t.pages[0].blocks[2].look = 'board-ascii';
    t.pages[1].blocks[0].look = 'race';
    t.pages[4].blocks[0].look = 'chain';
  },
  'a drawing with wires and one that flies': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING, look: 'wires' }, { ...DRAWING, id: 'q', look: 'fly' }); },
  'a code for a phone': t => { t.v = 2; t.pages[0].blocks.push({ id: 'p', kind: 'qr', w: 3, h: 5 }); },
  'a code for a phone in the first format': t => { t.pages[0].blocks.push({ id: 'p', kind: 'qr', w: 3, h: 5 }); },
  'a switch in the first format': t => { t.pages[0].blocks[0].look = 'lever'; },
  'a map with the look it always had in the first format': t => { t.pages[0].blocks[1].look = 'map'; },
  'colours without the VPN': t => { t.v = 2; t.look.off = NIGHT; t.look.cipher = true; },
  'colours without the VPN in the first format': t => { t.look.off = NIGHT; },
  'words that change as a cipher in the first format': t => { t.look.cipher = false; },
  'a colour without the VPN by name': t => { t.v = 2; t.look.off = { ...NIGHT, ink: 'white' }; },
  'a colour without the VPN left out': t => { t.v = 2; t.look.off = { ...NIGHT, extra: undefined }; },
  'a cipher that is not yes or no': t => { t.v = 2; t.look.cipher = 1; },
  'a drawing that is not text': t => { t.v = 2; t.pages[0].blocks.push({ ...DRAWING, art: ['#'] }); },
};

/** [{name, tab}] of every case. */
export const tabCases = () => Object.entries(CHANGES).map(([name, change]) => {
  const tab = konturTab();
  change(tab);
  return { name, tab };
});
export const GOOD = new Set(['as it is', 'a picture of the pack', 'a support link on the parent site', 'a link on a name in Cyrillic', 'a link with a port and a dot',
  'a whole emoji', 'a drawing of characters', 'a graph in characters', 'a drawing with spaces past its end', 'a drawing as large as it may be',
  'a switch, a globe, a race and a chain', 'a drawing with wires and one that flies', 'a code for a phone', 'colours without the VPN']);
