// Regression tests for the provider pages' HTML helpers: text and colours from the hub never become markup.
//   node --test scripts/
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { confirmStep, windowHtml } from '../src/app/hubui.js';

const EVIL = '"><img src=x onerror=alert(1)>';

// The tag must not come out of hub-supplied text: escaped, it stays «&lt;img src=x …».
const noMarkupFrom = (html) => assert.doesNotMatch(html, /<img src=x/);

test('windowHtml escapes the colours it puts into style=""', () => {
  const colours = { accent: EVIL, accentText: EVIL, onAccent: EVIL,
    stage: { kind: 'gradient', stops: [EVIL, '#000'], scrim: EVIL, ink: EVIL, soft: EVIL, solid: EVIL, onSolid: EVIL } };
  for (const layout of ['v2pn', 'stickers']) {
    for (const tab of [true, false]) {
      const html = windowHtml({ root: '/', name: EVIL, tab, colours, layout, backdrop: EVIL, actions: [EVIL] });
      noMarkupFrom(html);
    }
  }
  const image = windowHtml({ root: '/', tab: true, backdrop: EVIL, colours: { stage: { kind: 'image', solid: '#000', ink: '#FFFFFF' } } });
  noMarkupFrom(image);
});

test('windowHtml keeps plain colours readable', () => {
  const html = windowHtml({ root: '/', tab: true, colours: { accent: '#E8391B', accentText: '#fff' } });
  assert.match(html, /style="--w-brand: #E8391B; --w-brand-text: #fff"/);
});

// confirmStep builds a <dialog> through innerHTML: just enough DOM to catch what it writes.
function fakeDom() {
  const written = [];
  const el = () => ({
    className: '', hidden: false, value: '',
    setAttribute() {}, addEventListener() {}, focus() {}, close() {}, remove() {}, showModal() {},
    querySelector: () => el(),
    set innerHTML(v) { written.push(v); },
  });
  globalThis.document = { createElement: el, body: { appendChild() {} }, querySelector: () => el() };
  return written;
}

test('confirmStep shows its text as text', () => {
  const written = fakeDom();
  try {
    void confirmStep({ title: EVIL, text: `Партнёр ${EVIL} сразу опубликуется`, action: EVIL, field: { label: EVIL, hint: EVIL, value: EVIL } });
    assert.equal(written.length, 1);
    noMarkupFrom(written[0]);
    assert.match(written[0], /<p>Партнёр &quot;&gt;&lt;img src=x onerror=alert\(1\)&gt; сразу опубликуется<\/p>/);
  } finally {
    delete globalThis.document;
  }
});
