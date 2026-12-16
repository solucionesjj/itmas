import { Router, UrlTree } from '@angular/router';

/** Text of the bell badge: empty for none, "99+" from 100. */
export function badgeText(count: number): string {
  if (count <= 0) return '';
  return count >= 100 ? '99+' : String(count);
}

const UNITS: readonly (readonly [Intl.RelativeTimeFormatUnit, number])[] = [
  ['year', 365 * 24 * 3600],
  ['month', 30 * 24 * 3600],
  ['day', 24 * 3600],
  ['hour', 3600],
  ['minute', 60],
];

const FORMAT = new Intl.RelativeTimeFormat('es', { numeric: 'always' });

/** "hace 2 horas" for an ISO instant, relative to `now`. */
export function relativeTime(iso: string, now: Date): string {
  const seconds = Math.round((new Date(iso).getTime() - now.getTime()) / 1000);
  // A future instant (clock skew) reads as "just now", never "dentro de…".
  if (seconds >= 0) return 'hace unos segundos';
  const abs = -seconds;
  for (const [unit, size] of UNITS) {
    if (abs >= size) return FORMAT.format(Math.trunc(seconds / size), unit);
  }
  return 'hace unos segundos';
}

/** The route of an alert link, parsed as a URL (so its query and fragment stay what they are, not part of the path). */
export function linkTree(router: Router, link: string): UrlTree {
  try {
    // The router's own parser swallows a malformed escape (e.g. %zz) and answers "/"; decoding first catches it here.
    decodeURI(link);
    return router.parseUrl(link);
  } catch {
    return router.parseUrl('/alerts');
  }
}
