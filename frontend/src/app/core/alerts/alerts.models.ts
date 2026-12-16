export type AlertSeverity = 'critical' | 'high' | 'medium' | 'low' | 'info';
export type AlertState = 'unread' | 'all' | 'resolved';

export interface AlertItem {
  readonly id: string;
  readonly source: string;
  readonly sourceName: string;
  readonly type: string;
  readonly severity: AlertSeverity;
  readonly title: string;
  readonly message: string;
  /** Relative route (it may carry a query and a fragment) or null. */
  readonly link: string | null;
  readonly createdAt: string;
  readonly notifiedAt: string;
  readonly notifyCount: number;
  readonly read: boolean;
  readonly resolvedAt: string | null;
}

export interface AlertSourceItem {
  readonly key: string;
  readonly name: string;
}

export interface AlertFilter {
  readonly source?: string;
  readonly severity?: AlertSeverity;
  readonly state: AlertState;
}

/** Same shape as the other paged lists of the API (`core` cannot import it from a feature). */
export interface Page<T> {
  readonly items: readonly T[];
  readonly page: number;
  readonly pageSize: number;
  readonly total: number;
}
