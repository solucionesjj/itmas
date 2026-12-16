import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';

/**
 * SPEC-0013 §11 and §14: the data of the contacts come from people and from files, so they are always shown as text; calling is
 * a real link and never a navigation by code; and the filters, which can have personal data, are never in the address.
 */
describe('Contacts rendering safety (SPEC-0013 §14)', () => {
  const folder = join(process.cwd(), 'src', 'app', 'features', 'contacts');
  const sources = (readdirSync(folder, { recursive: true }) as string[])
    .filter((file) => /\.(ts|html)$/.test(file) && !file.endsWith('.spec.ts'))
    .map((file) => ({ file, source: readFileSync(join(folder, file), 'utf8') }));
  const using = (pattern: RegExp) =>
    sources.filter(({ source }) => pattern.test(source)).map(({ file }) => file);

  it('has sources to check', () => {
    expect(sources.length).toBeGreaterThan(10);
  });

  it('never uses innerHTML, outerHTML or bypassSecurityTrust*', () => {
    expect(
      using(/innerHTML|outerHTML|insertAdjacentHTML|bypassSecurityTrust|DomSanitizer/),
    ).toEqual([]);
  });

  it('never navigates by code to an address that came from data', () => {
    expect(using(/window\.open|\blocation\.(href|assign|replace)\b/)).toEqual([]);
  });

  it('never keeps the filters in the address or in the browser', () => {
    expect(using(/queryParam|localStorage|sessionStorage/)).toEqual([]);
  });
});
