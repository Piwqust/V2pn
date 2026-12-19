// A tab's colours ready to draw with, worked out as V2pn does it (TabPaint in TabPaint.cs): the provider picks five, and
// text that would not read on its ground is moved in lightness until it does. The editor says so when that happens.
import { colors as C } from '../../../../hub/lib/colors.mjs';

const parse = (hex) => C.parse(hex) ?? [128, 128, 128];
const mixRgb = (a, b, k) => a.map((v, i) => Math.round(v + (b[i] - v) * k));
export const mix = (a, b, k) => C.hex(mixRgb(parse(a), parse(b), k));
export const contrast = (a, b) => C.contrast(parse(a), parse(b));
export const luminance = (hex) => C.lum(parse(hex));
export const readable = (hex, ground) => C.hex(C.readable(parse(hex), [parse(ground)]));

const better = (ground, a, b) => (contrast(a, ground) >= contrast(b, ground) ? a : b);

const fill = (ground, ink, accent, onAccent, k, bare = false) => ({
  ground, ink, accent, onAccent, muted: readable(mix(ground, ink, k), ground), bare,
  line: mix(ground, ink, 0.13), soft: mix(ground, ink, 0.07), step: mix(ground, ink, 0.16),
});

/** The colours of a tab while the VPN works (<lit>) and, where the provider has others for it, while it does not. */
export const lookIn = (look, lit) => (lit || !look.off ? look : { ...look, colors: look.off });

/** The look of partner.json "tab" as {bg, page, pageMuted, dark, radius, gap, lines, text, head, fills: {card, ink, accent, extra, none}}. */
export function paintOf(look) {
  const c = look.colors;
  const dark = luminance(c.bg) < 0.2;
  const ink = readable(c.ink, c.card);
  const on = (ground) => readable(better(ground, dark ? c.bg : ink, dark ? ink : c.card), ground);
  const [onAccent, onExtra] = [on(c.accent), on(c.extra)];
  const page = readable(better(c.bg, ink, c.card), c.bg);
  const onInk = readable(c.card, c.ink);
  return {
    bg: c.bg, card: c.card, ink, accent: c.accent, onAccent, extra: c.extra, onExtra, page, dark,
    pageMuted: readable(mix(c.bg, page, 0.68), c.bg),
    radius: look.radius, gap: look.gap, lines: look.lines === true, text: look.text || 'Geist', head: look.head || look.text || 'Geist',
    fills: {
      card: fill(c.card, ink, c.accent, onAccent, 0.64),
      ink: fill(c.ink, onInk, c.accent, onAccent, 0.64),
      accent: fill(c.accent, onAccent, onAccent, c.accent, 0.82),
      extra: fill(c.extra, onExtra, onExtra, c.extra, 0.82),
      none: fill(c.bg, page, c.accent, onAccent, 0.68, true),
    },
  };
}

/** What V2pn will move so that it reads: [{set, key, from, to}], empty when the provider's colours stand as they are. */
export function moved(look) {
  const list = [];
  for (const [set, c] of [['colors', look.colors], ['off', look.off]]) {
    if (!c) continue;
    const ink = readable(c.ink, c.card);
    if (ink !== c.ink.toUpperCase()) list.push({ set, key: 'ink', from: c.ink.toUpperCase(), to: ink });
  }
  return list;
}
