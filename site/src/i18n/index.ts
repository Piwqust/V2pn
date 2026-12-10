// The dictionaries, picked by language, and the two helpers pages use on their strings.
import { ru, type Dict } from './ru';
import { en } from './en';
import { zh } from './zh';
import { fr } from './fr';
import { id } from './id';
import { localizeLinks, type Lang } from './locales';

export * from './locales';
export type { Dict };

export const dicts: Record<Lang, Dict> = { ru, en, zh, fr, id };
export const t = (lang: Lang): Dict => dicts[lang];

/** "Version {v}." with {v} filled in. */
export const fmt = (text: string, vars: Record<string, string | number>) =>
  text.replace(/\{(\w+)\}/g, (_, key: string) => String(vars[key] ?? ''));

/** A dictionary string that holds markup, with its internal links turned into the reader's language. */
export const rich = (lang: Lang, html: string, vars: Record<string, string | number> = {}) => localizeLinks(lang, fmt(html, vars));
