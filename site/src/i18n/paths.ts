// getStaticPaths helper for the pages that exist in several languages: src/pages/[...lang]/<page>.
// The default language has no prefix, so its param is undefined (Astro builds '/' from it).
import { defaultLang, locales, type Lang } from './locales';

export const langPaths = (list: readonly Lang[] = locales) =>
  list.map((lang) => ({ params: { lang: lang === defaultLang ? undefined : lang }, props: { lang } }));
