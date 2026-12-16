import { severityIcon, severityLabel, severityTone } from './alert-severity';

describe('alert severity (SPEC-0012 RNF-2)', () => {
  const all = ['critical', 'high', 'medium', 'low', 'info'] as const;

  it('labels, tones and icons of the five severities', () => {
    expect(all.map(severityLabel)).toEqual(['Crítica', 'Alta', 'Media', 'Baja', 'Informativa']);
    expect(all.map(severityTone)).toEqual(['risk', 'risk', 'warning', 'neutral', 'neutral']);
    expect(all.map(severityIcon)).toEqual(['report', 'error', 'warning', 'arrow_downward', 'info']);
  });
});
