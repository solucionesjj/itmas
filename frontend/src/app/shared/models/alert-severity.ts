import { AlertSeverity } from '../../core/alerts/alerts.models';
import { StatusTone } from './status-tone';

const LABELS: Record<AlertSeverity, string> = {
  critical: 'Crítica',
  high: 'Alta',
  medium: 'Media',
  low: 'Baja',
  info: 'Informativa',
};

const TONES: Record<AlertSeverity, StatusTone> = {
  critical: 'risk',
  high: 'risk',
  medium: 'warning',
  low: 'neutral',
  info: 'neutral',
};

const ICONS: Record<AlertSeverity, string> = {
  critical: 'report',
  high: 'error',
  medium: 'warning',
  low: 'arrow_downward',
  info: 'info',
};

/** Text of a severity: it always goes with the icon, colour is never the only signal (SPEC-0012 RNF-2). */
export function severityLabel(s: AlertSeverity): string {
  return LABELS[s];
}

export function severityTone(s: AlertSeverity): StatusTone {
  return TONES[s];
}

export function severityIcon(s: AlertSeverity): string {
  return ICONS[s];
}
