import assert from 'node:assert/strict';
import { test } from 'node:test';
import { runInNewContext } from 'node:vm';
import { defaultLook, themeOf } from '../lib/look.mjs';
import { buildPage } from '../lib/page.mjs';

test('partner pages validate subscription hints against listing domains and decode titles once', () => {
  const name = `A & B < C > D "test" 'text' &lt;`;
  const look = defaultLook(name);
  const files = buildPage({ id: 'partner', name, domains: ['exact.test', '*.wild.test'], look,
    theme: themeOf(look), pictures: {}, origin: 'https://hub.test' });
  const html = files.find(f => f.name === 'index.html').content.toString();
  const script = files.find(f => f.name === 'page.js').content.toString();
  const data = /<script type="application\/json" id="page-data">([^]*?)<\/script>/.exec(html)[1];
  const elements = new Map();
  const element = id => {
    if (!elements.has(id)) elements.set(id, {
      hidden: true, classList: { add() {}, remove() {} },
      addEventListener() {}, setAttribute() {}, textContent: id === 'page-data' ? data : '',
    });
    return elements.get(id);
  };
  const document = {
    body: element('body'), documentElement: element('html'), getElementById: element,
    addEventListener() {}, querySelector() { return element('switch'); }, querySelectorAll() { return []; },
  };
  const location = { hash: '', search: '?lang=en' };
  let hashchange;
  const window = { addEventListener(event, listener) { if (event === 'hashchange') hashchange = listener; } };
  runInNewContext(script, { document, location, navigator: {}, window, URL, URLSearchParams });
  assert.equal(document.title, `V2pn for ${name}`);
  for (const sub of ['https://EXACT.test./sub', 'https://sub.wild.test/sub']) {
    location.hash = '#sub=' + encodeURIComponent(sub);
    hashchange();
    assert.equal(element('open-block').hidden, false);
    assert.equal(new URL(element('open').href).searchParams.get('url'), sub);
  }
  for (const sub of ['https://elsewhere.test/sub', 'https://wild.test/sub', 'https://notwild.test/sub',
    'https://exact.test.elsewhere.test/sub', 'https://name:pass@exact.test/sub', 'http://exact.test/sub']) {
    location.hash = '#sub=' + encodeURIComponent(sub);
    hashchange();
    assert.equal(element('open-block').hidden, true, sub);
  }
});
