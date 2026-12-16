import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

/**
 * SPEC-0012 §14: the title and the message of an alert can come from a scanned server, so they are always shown as text; the link
 * is a route of the application opened by the router, never by code; and the filters are not kept in the address.
 */
describe('Alerts rendering safety (SPEC-0012 §14)', () => {
  const folder = join(process.cwd(), 'src', 'app', 'features', 'alerts');
  const sources = (readdirSync(folder, { recursive: true }) as string[])
    .filter((file) => /\.(ts|html)$/.test(file) && !file.endsWith('.spec.ts'))
    .map((file) => ({ file, source: readFileSync(join(folder, file), 'utf8') }));
  const using = (pattern: RegExp) =>
    sources.filter(({ source }) => pattern.test(source)).map(({ file }) => file);

  it('has sources to check', () => {
    expect(sources.length).toBeGreaterThanOrEqual(3);
  });

  it('never uses innerHTML, outerHTML or bypassSecurityTrust*', () => {
    expect(
      using(/innerHTML|outerHTML|insertAdjacentHTML|bypassSecurityTrust|DomSanitizer/),
    ).toEqual([]);
  });

  it('never navigates by code to an address that came from data', () => {
    expect(using(/window\.open|\blocation\.(href|assign|replace)\b|navigateByUrl/)).toEqual([]);
  });

  it('never keeps the filters in the address or in the browser', () => {
    expect(using(/queryParam|localStorage|sessionStorage/)).toEqual([]);
  });
});
