import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { APP_CONFIG } from '../config/app-config';
import { SILENT_ERRORS } from '../interceptors/http-error-interceptor';
import { AlertFilter, AlertItem, AlertSourceItem, Page } from './alerts.models';

/** Alert center endpoints (SPEC-0012 §12.1). */
@Injectable({ providedIn: 'root' })
export class AlertsApi {
  private readonly http = inject(HttpClient);
  private readonly base = `${inject(APP_CONFIG).apiBaseUrl}/v1/alerts`;
  /** The bell polls in the background: a failure must not pop up every minute (RNF-3). */
  private readonly silent = new HttpContext().set(SILENT_ERRORS, true);

  list(filter: AlertFilter, page: number, pageSize: number): Observable<Page<AlertItem>> {
    const params = filterParams(filter).set('page', page).set('pageSize', pageSize);
    return this.http.get<Page<AlertItem>>(this.base, { params });
  }

  unreadCount(): Observable<number> {
    return this.http
      .get<{ count: number }>(`${this.base}/unread-count`, { context: this.silent })
      .pipe(map((result) => result.count));
  }

  sources(): Observable<AlertSourceItem[]> {
    return this.http.get<AlertSourceItem[]>(`${this.base}/sources`, { context: this.silent });
  }

  markRead(id: string): Observable<void> {
    return this.http.put<void>(`${this.base}/${encodeURIComponent(id)}/read`, null);
  }

  markUnread(id: string): Observable<void> {
    return this.http.delete<void>(`${this.base}/${encodeURIComponent(id)}/read`);
  }

  /** Marks every alert the filter matches as read; returns how many were marked. */
  readAll(filter: AlertFilter): Observable<number> {
    const body: Record<string, string> = { state: filter.state };
    if (filter.source) body['source'] = filter.source;
    if (filter.severity) body['severity'] = filter.severity;
    return this.http
      .post<{ marked: number }>(`${this.base}/read-all`, body)
      .pipe(map((r) => r.marked));
  }
}

function filterParams(filter: AlertFilter): HttpParams {
  let params = new HttpParams().set('state', filter.state);
  if (filter.source) params = params.set('source', filter.source);
  if (filter.severity) params = params.set('severity', filter.severity);
  return params;
}
