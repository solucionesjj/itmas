import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { badgeText, linkTree, relativeTime } from './alert-format';

describe('alert format (SPEC-0012)', () => {
  it('badgeText is empty for none and "99+" from 100', () => {
    expect([0, 5, 99, 100, 250].map(badgeText)).toEqual(['', '5', '99', '99+', '99+']);
  });

  it('relativeTime is in Spanish', () => {
    const now = new Date('2026-12-16T12:00:00Z');
    expect(relativeTime('2026-12-16T10:00:00Z', now)).toBe('hace 2 horas');
    expect(relativeTime('2026-12-14T12:00:00Z', now)).toBe('hace 2 días');
    expect(relativeTime('2026-12-16T11:59:30Z', now)).toBe('hace unos segundos');
  });

  it('relativeTime treats a future instant (clock skew) as just now', () => {
    const now = new Date('2026-12-16T12:00:00Z');
    expect(relativeTime('2026-12-16T12:00:30Z', now)).toBe('hace unos segundos');
    expect(relativeTime('2026-12-16T15:00:00Z', now)).toBe('hace unos segundos');
    expect(relativeTime('2026-12-20T12:00:00Z', now)).toBe('hace unos segundos');
  });

  it('Review Focus 4: linkTree keeps the query and the fragment out of the path', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const router = TestBed.inject(Router);
    const tree = linkTree(router, '/s/runs/1?tab=ports#cert');
    expect(tree.queryParams).toEqual({ tab: 'ports' });
    expect(tree.fragment).toBe('cert');
    expect(router.serializeUrl(tree)).toBe('/s/runs/1?tab=ports#cert');
  });

  it('linkTree falls back to /alerts when the link has a malformed escape', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const router = TestBed.inject(Router);
    expect(router.serializeUrl(linkTree(router, '/a/%zz'))).toBe('/alerts');
  });
});
