// Page chrome that works with or without the motion engine: the phone menu, copy buttons, the download for the
// visitor's computer, the language list. Each init returns its cleanup, so marketing pages run them inside onPage() and
// the provider tools run them once. No words live here: every string a script writes comes from the page, in the
// page's language, as data attributes (data-copied, data-open, data-dl-text ...).

const ua = () => navigator.userAgent || '';
type UAData = { platform?: string; mobile?: boolean; getHighEntropyValues?: (h: string[]) => Promise<{ architecture?: string }> };
const uaData = () => (navigator as Navigator & { userAgentData?: UAData }).userAgentData;

/** win | mac | phone | other. An iPad asks for the desktop site and says "Macintosh"; its touch screen gives it away. */
export function detectOs(): 'win' | 'mac' | 'phone' | 'other' {
  const platform = uaData()?.platform || navigator.platform || '';
  const phone = uaData()?.mobile || /Android|iPhone|iPad|iPod|Mobile|Windows Phone/i.test(ua()) || (/Mac/i.test(platform) && navigator.maxTouchPoints > 1);
  if (phone) return 'phone';
  if (/Win/i.test(platform) || /Windows/i.test(ua())) return 'win';
  if (/Mac/i.test(platform) || /Mac OS X/i.test(ua())) return 'mac';
  return 'other';
}

type DlText = { label: Record<string, string>; detail: Record<string, string> };

/**
 * The download for this computer. Every [data-dl="<key>"] row knows its file; [data-dl-primary] links take the
 * detected one's href and words (their data-dl-text holds the page's words for each file). Without this script the
 * links lead to the full list on /download/.
 */
export function initDownloads(root: ParentNode = document) {
  const os = detectOs();
  document.documentElement.dataset.os = os;
  const rows = [...root.querySelectorAll<HTMLElement>('[data-dl]')];
  const primaries = [...root.querySelectorAll<HTMLAnchorElement>('[data-dl-primary]')];
  let text: DlText | null = null;
  try { text = JSON.parse(primaries[0]?.dataset.dlText || 'null'); } catch { text = null; }
  const label = (key: string) => text?.label[key] || text?.label.other || '';
  const detail = (key: string) => text?.detail[key] || '';
  function point(key: string) {
    rows.forEach((r) => r.classList.toggle('is-yours', r.dataset.dl === key));
    primaries.forEach((a) => {
      a.href = `/r/${key}`;
      const t = a.querySelector('[data-dl-label]');
      if (t && label(key)) t.textContent = label(key);
    });
    if (detail(key)) root.querySelectorAll<HTMLElement>('[data-dl-detail]').forEach((el) => { el.textContent = detail(key); });
  }
  if (os === 'win') {
    point('windows-x64');
    uaData()?.getHighEntropyValues?.(['architecture']).then((v) => { if (v.architecture === 'arm') point('windows-arm64'); }).catch(() => {});
  } else if (os === 'mac') {
    point('macos-arm64');
  }
  return () => {};
}

/** [data-copy="<id>"] copies the text of #<id>; the button says so for two seconds (its data-copied / data-selected). */
export function initCopy(root: ParentNode = document) {
  const off: (() => void)[] = [];
  root.querySelectorAll<HTMLButtonElement>('[data-copy]').forEach((btn) => {
    const target = document.getElementById(btn.dataset.copy || '');
    if (!target) return;
    const label = btn.textContent;
    let timer = 0;
    const click = async () => {
      const text = (target.textContent || '').trim();
      try {
        await navigator.clipboard.writeText(text);
        btn.textContent = btn.dataset.copied || '✓';
      } catch {
        const range = document.createRange();
        range.selectNodeContents(target);
        const sel = getSelection();
        sel?.removeAllRanges();
        sel?.addRange(range);
        btn.textContent = btn.dataset.selected || 'Ctrl+C';
      }
      btn.classList.add('is-done');
      clearTimeout(timer);
      timer = window.setTimeout(() => { btn.textContent = label; btn.classList.remove('is-done'); }, 2000);
    };
    btn.addEventListener('click', click);
    off.push(() => { btn.removeEventListener('click', click); clearTimeout(timer); });
  });
  return () => off.forEach((f) => f());
}

/** The phone menu: a full-screen sheet; focus stays inside, Escape and every link close it. */
export function initMenu(onToggle?: (open: boolean) => void) {
  const btn = document.querySelector<HTMLButtonElement>('[data-menu-button]');
  const menu = document.getElementById('menu');
  if (!btn || !menu) return () => {};
  const html = document.documentElement;
  const focusables = () => [...menu.querySelectorAll<HTMLElement>('a:not([hidden]), button')];
  let timer = 0;
  const set = (open: boolean) => {
    btn.setAttribute('aria-expanded', String(open));
    btn.querySelector('[data-menu-word]')!.textContent = (open ? btn.dataset.close : btn.dataset.open) || '';
    clearTimeout(timer);
    if (open) {
      menu.hidden = false;
      void menu.offsetWidth; // start the opening move from the closed state
      menu.classList.add('is-open');
    } else {
      menu.classList.remove('is-open');
      timer = window.setTimeout(() => { menu.hidden = true; }, 650);
    }
    menu.toggleAttribute('inert', !open);
    html.classList.toggle('menu-open', open);
    onToggle?.(open);
    if (open) focusables()[0]?.focus();
  };
  const click = () => set(btn.getAttribute('aria-expanded') !== 'true');
  const key = (e: KeyboardEvent) => {
    if (btn.getAttribute('aria-expanded') !== 'true') return;
    if (e.key === 'Escape') { set(false); btn.focus(); return; }
    if (e.key !== 'Tab') return;
    const list = [btn, ...focusables()];
    const i = list.indexOf(document.activeElement as HTMLElement);
    const n = (i + (e.shiftKey ? -1 : 1) + list.length) % list.length;
    e.preventDefault();
    list[n].focus();
  };
  const linkClick = (e: Event) => { if ((e.target as HTMLElement).closest('a')) set(false); };
  menu.toggleAttribute('inert', true);
  menu.hidden = true;
  btn.addEventListener('click', click);
  document.addEventListener('keydown', key);
  menu.addEventListener('click', linkClick);
  return () => {
    btn.removeEventListener('click', click);
    document.removeEventListener('keydown', key);
    menu.removeEventListener('click', linkClick);
    html.classList.remove('menu-open');
  };
}

/** The language dropdown is a <details>: it works without this; the script closes it on a click elsewhere, Escape, or a choice. */
export function initLang(root: ParentNode = document) {
  const box = root.querySelector<HTMLDetailsElement>('[data-langsw]');
  if (!box) return () => {};
  const close = () => { box.open = false; };
  const outside = (e: Event) => { if (box.open && !box.contains(e.target as Node)) close(); };
  const key = (e: KeyboardEvent) => { if (e.key === 'Escape' && box.open) { close(); box.querySelector('summary')?.focus(); } };
  const pick = (e: Event) => { if ((e.target as HTMLElement).closest('a')) close(); };
  document.addEventListener('pointerdown', outside);
  document.addEventListener('keydown', key);
  box.addEventListener('click', pick);
  return () => {
    document.removeEventListener('pointerdown', outside);
    document.removeEventListener('keydown', key);
    box.removeEventListener('click', pick);
  };
}
