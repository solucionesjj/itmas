import { Phone } from './contacts.models';

/** Characters with a meaning in an email address: a name that has any of them goes in quotes (RF-6). */
const SPECIAL = /[,;:<>@"()[\]\\.]/;

/** `Name <email>`, the format that Outlook and the rest of the mail clients take in a recipient. */
export function outlookAddress(name: string, email: string): string {
  const display = SPECIAL.test(name) ? `"${name.replace(/["\\]/g, '\\$&')}"` : name;
  return `${display} <${email}>`;
}

/** The address that opens the calling application of the device (RFC 3966). */
export function telHref(phone: Phone): string {
  return `tel:${phone.dial}`;
}

/** Like the API (RN-3): case, accents, spaces, dots and commas do not tell two customers apart. */
export function matchKey(name: string): string {
  return areaKey(name).replace(/[.,]/g, '');
}

/** Like the API (RN-5): case, accents and spaces do not tell two areas apart. */
export function areaKey(area: string): string {
  return area
    .normalize('NFD')
    .replace(/[\p{M}\s]/gu, '')
    .toLowerCase();
}
