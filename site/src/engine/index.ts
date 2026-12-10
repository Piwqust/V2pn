// Engine core: framework-agnostic page lifecycle. No DOM access at import time.
//   boot(setup)            once, on first load: setup → page init → intro
//   cleanup()              before the route swaps
//   enter()                after the new page is in the DOM: init → intro
// Project code hooks in with onPage(fn): fn runs on every page load inside a gsap.context, so the tweens and
// ScrollTriggers it creates are reverted automatically. Return a cleanup for the rest.
// No loader and no WebGL on this site: the signature is a 2D canvas (motion/fork.ts). The page change is the
// browser's view transition (styles/transition.css), not a script.
import { gsap } from 'gsap';
import { ScrollTrigger } from 'gsap/ScrollTrigger';
import { initScroll, startScroll } from './scroll';
import { initReveals } from './reveal';
import { prefersReducedMotion } from './env';

export { onScroll, scrollState, scrollToTarget, stopScroll, startScroll } from './scroll';
export { ease, isTouch, isMobile, prefersReducedMotion } from './env';

export type PageFn = (page: { intro: gsap.core.Timeline; path: string }) => void | (() => void);
const pageFns = new Set<PageFn>();
const cleanups: (() => void)[] = [];
let ctx: gsap.Context | null = null;
let intro: gsap.core.Timeline | null = null;
let ready = false;
let booted = false;

/** Run fn on every page load (and now, if a page is ready). Returns an unsubscribe. */
export function onPage(fn: PageFn) {
  pageFns.add(fn);
  if (ready) runPageFn(fn);
  return () => { pageFns.delete(fn); };
}

function runPageFn(fn: PageFn) {
  ctx?.add(() => {
    const c = fn({ intro: intro!, path: location.pathname });
    if (typeof c === 'function') cleanups.push(c);
  });
}

// Flags on <html>. Re-applied on every page because the router swaps root attributes.
export function syncFlags() {
  const h = document.documentElement.classList;
  h.add('js', 'is-booted');
  h.toggle('motion', !prefersReducedMotion());
}

function initPage() {
  syncFlags();
  ctx = gsap.context(() => {
    intro = initReveals(document);
  });
  ready = true;
  pageFns.forEach(runPageFn);
  requestAnimationFrame(() => ScrollTrigger.refresh());
}

/** First load. `setup` runs once, before the first page: register driver modules there. */
export async function boot(setup?: () => void) {
  if (booted) return;
  booted = true;
  syncFlags();
  initScroll();
  setup?.();
  initPage();
  document.documentElement.classList.add('is-loaded');
  startScroll();
  intro?.play();
}

/** Tear down the current page: reverts every tween, ScrollTrigger and split. */
export function cleanup() {
  if (!ready) return;
  ready = false;
  cleanups.splice(0).forEach((c) => c());
  ctx?.revert();
  ctx = null;
}

/**
 * Init the new page. While the glass is opening (the router marks <html> for the length of a view transition) the
 * page's own entrance waits a beat, so the first line rises as the first ribs clear.
 */
export function enter() {
  if (!booted) return;
  cleanup();
  initPage();
  const pageIntro = intro;
  const moving = document.documentElement.hasAttribute('data-astro-transition') && !prefersReducedMotion();
  if (moving) gsap.delayedCall(0.16, () => pageIntro?.play());
  else pageIntro?.play();
}
