// Structured data (schema.org JSON-LD) the pages hand to <Head>. Plain objects, built per language.
import { site, links } from './site';
import { langInfo, locales, localePath, type Lang } from '../i18n';
import { t } from '../i18n';

const abs = (path: string) => new URL(path, site.url).href;

/** The program itself: what search engines show as the product (name, systems, price, version, where to get it). */
export function softwareApplication(lang: Lang) {
  const d = t(lang);
  return {
    '@context': 'https://schema.org',
    '@type': 'SoftwareApplication',
    '@id': `${site.url}/#app`,
    name: 'V2pn',
    alternateName: ['V2pn VPN', 'v2pn'],
    description: d.home.description,
    applicationCategory: 'UtilitiesApplication',
    applicationSubCategory: 'VPN client',
    operatingSystem: 'Windows 10, Windows 11, macOS 13.6+',
    softwareVersion: site.version || undefined,
    offers: { '@type': 'Offer', price: '0', priceCurrency: 'USD' },
    license: 'https://www.gnu.org/licenses/gpl-3.0.html',
    isAccessibleForFree: true,
    url: abs(localePath(lang, '/')),
    downloadUrl: abs(localePath(lang, '/download/')),
    installUrl: abs(localePath(lang, '/download/')),
    releaseNotes: links.changelog,
    isBasedOn: links.upstream,
    codeRepository: site.repo,
    image: abs(`/share/${lang}.png`),
    inLanguage: locales.map((l) => langInfo[l].hreflang),
    author: { '@type': 'Organization', name: 'V2pn', url: site.repo },
    publisher: { '@id': `${site.url}/#website` },
  };
}

/** The site: one entity per site, shared by every language. */
export function webSite(lang: Lang) {
  return {
    '@context': 'https://schema.org',
    '@type': 'WebSite',
    '@id': `${site.url}/#website`,
    url: abs('/'),
    name: 'V2pn',
    description: t(lang).site.description,
    inLanguage: langInfo[lang].hreflang,
    publisher: { '@type': 'Organization', name: 'V2pn', url: site.repo, logo: abs('/favicon.png') },
  };
}

export function faqPage(items: { q: string; a: string }[]) {
  const text = (html: string) => html.replace(/<[^>]+>/g, '');
  return {
    '@context': 'https://schema.org',
    '@type': 'FAQPage',
    mainEntity: items.map((i) => ({ '@type': 'Question', name: text(i.q), acceptedAnswer: { '@type': 'Answer', text: text(i.a) } })),
  };
}

/** A trail of [name, path] pairs, the last being the page itself (path may be omitted for it). */
export function breadcrumbs(trail: [string, string][]) {
  return {
    '@context': 'https://schema.org',
    '@type': 'BreadcrumbList',
    itemListElement: trail.map(([name, path], i) => ({ '@type': 'ListItem', position: i + 1, name, item: abs(path) })),
  };
}

/** A page of the documentation. */
export function techArticle(opts: { lang: Lang; title: string; description: string; path: string }) {
  return {
    '@context': 'https://schema.org',
    '@type': 'TechArticle',
    headline: opts.title,
    description: opts.description,
    inLanguage: langInfo[opts.lang].hreflang,
    url: abs(opts.path),
    mainEntityOfPage: abs(opts.path),
    image: abs(`/share/${opts.lang}.png`),
    about: { '@id': `${site.url}/#app` },
    author: { '@type': 'Organization', name: 'V2pn', url: site.repo },
    publisher: { '@id': `${site.url}/#website` },
    isPartOf: { '@id': `${site.url}/#website` },
  };
}
