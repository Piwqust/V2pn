// The languages of the site and the helpers that turn a route into a URL of one of them.
//
// Russian is the default and lives at the root (no prefix), so every URL the site has had keeps working; the others
// live under /<code>/. The languages are those V2pn itself speaks (the app has the same translations), so the docs name
// buttons the way the app shows them.
//
// A route is a language-free path with both slashes: '/', '/download/', '/docs/modes/'.
// Client-safe: no node imports, nothing that reads the dictionaries.

export const locales = ['ru', 'en', 'zh', 'fr', 'id'] as const;
export type Lang = (typeof locales)[number];
export const defaultLang: Lang = 'ru';
/** The language search engines get for visitors none of the others fits (hreflang="x-default"). */
export const fallbackLang: Lang = 'en';

export type LangInfo = {
  /** The language's own name, shown in the switcher. */
  native: string;
  /** What the switcher's button says. */
  short: string;
  /** The value of <html lang>. */
  html: string;
  hreflang: string;
  /** og:locale */
  og: string;
};

export const langInfo: Record<Lang, LangInfo> = {
  ru: { native: 'Русский', short: 'RU', html: 'ru', hreflang: 'ru', og: 'ru_RU' },
  en: { native: 'English', short: 'EN', html: 'en', hreflang: 'en', og: 'en_US' },
  zh: { native: '简体中文', short: '中文', html: 'zh-Hans', hreflang: 'zh-Hans', og: 'zh_CN' },
  fr: { native: 'Français', short: 'FR', html: 'fr', hreflang: 'fr', og: 'fr_FR' },
  id: { native: 'Bahasa Indonesia', short: 'ID', html: 'id', hreflang: 'id', og: 'id_ID' },
};

export const isLang = (value: unknown): value is Lang => typeof value === 'string' && (locales as readonly string[]).includes(value);

/** '/docs/start/' in English: '/en/docs/start/'. The default language has no prefix. */
export function localePath(lang: Lang, route: string): string {
  const r = route.startsWith('/') ? route : `/${route}`;
  return lang === defaultLang ? r : `/${lang}${r}`;
}

/** The language and the route of a URL path: '/en/docs/' is ['en', '/docs/']. */
export function splitLang(pathname: string): { lang: Lang; route: string } {
  const m = /^\/([a-z]{2})(\/.*)?$/.exec(pathname);
  if (m && isLang(m[1]) && m[1] !== defaultLang) return { lang: m[1], route: m[2] || '/' };
  return { lang: defaultLang, route: pathname };
}

// Pages that exist in some languages only. The provider tools (sign-in, «Мой партнёр», moderation) are Russian: the
// hub's own interface. The landing page for providers and the guide are Russian and English.
const providerLangs: Lang[] = ['ru', 'en'];
/** The provider guide is two pages, one per language, at fixed URLs older links already use. */
const guide = { ru: '/providers/guide/', en: '/providers/guide/en/' } as const;

/** The languages a route is written in. */
export function pageLangs(route: string): Lang[] {
  if (route === '/404/') return []; // the page for an unknown address: the switcher leads to each language's home
  if (route === guide.ru || route === guide.en) return providerLangs;
  if (route === '/providers/') return providerLangs;
  if (/^\/(admin|providers\/(login|cabinet))\//.test(route)) return ['ru'];
  return [...locales];
}

/** The URL of a route in a language, or null where the route has no page in it. */
export function routeIn(lang: Lang, route: string): string | null {
  if (route === guide.ru || route === guide.en) return lang === 'ru' ? guide.ru : lang === 'en' ? guide.en : null;
  return pageLangs(route).includes(lang) ? localePath(lang, route) : null;
}

/**
 * Where a link to <route> leads for a reader of <lang>: that language's page, else the English one, else the Russian
 * one. (A Chinese reader's «Провайдерам» opens the English page for providers.)
 */
export function linkTo(lang: Lang, route: string): string {
  return routeIn(lang, route) ?? routeIn(fallbackLang, route) ?? route;
}

/**
 * Turns the internal links of a string written in a dictionary into links of the reader's language: only pages of the
 * site that are written in several languages (docs, download, home, providers); /r/, /p/, the tools and files stay.
 */
export function localizeLinks(lang: Lang, html: string): string {
  return html.replace(/href="(\/[^"#?]*)([^"]*)"/g, (whole, route: string, rest: string) => {
    if (route === '/' || /^\/(docs|download|providers)\//.test(route)) {
      if (/^\/providers\/(login|cabinet)\//.test(route)) return whole;
      return `href="${linkTo(lang, route)}${rest}"`;
    }
    return whole;
  });
}
