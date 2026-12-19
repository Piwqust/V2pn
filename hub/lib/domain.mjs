// The one rule of names that needs Node (an IDN in ASCII). Apart from validate.mjs, which the site's tab editor bundles.
import { domainToASCII } from 'node:url';
import { validDomain } from './validate.mjs';

/** A domain as V2pn compares it: trimmed, lowercase, IDN in ASCII, no trailing dot; null when it is not one. */
export function normalizeDomain(text) {
  if (typeof text !== 'string') return null;
  let d = text.trim().replace(/\.$/, '').toLowerCase();
  if (!d) return null;
  const wild = d.startsWith('*.');
  const ascii = domainToASCII(wild ? d.slice(2) : d);
  if (!ascii) return null;
  d = (wild ? '*.' : '') + ascii;
  return validDomain(d) ? d : null;
}
