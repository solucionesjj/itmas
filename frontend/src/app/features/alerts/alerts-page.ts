import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Router, RouterLink, UrlTree } from '@angular/router';
import { Subject, catchError, combineLatest, of, startWith, switchMap, tap } from 'rxjs';
import { linkTree, relativeTime } from '../../core/alerts/alert-format';
import { AlertInbox } from '../../core/alerts/alert-inbox';
import { AlertsApi } from '../../core/alerts/alerts-api';
import {
  AlertFilter,
  AlertItem,
  AlertSeverity,
  AlertState,
  Page,
} from '../../core/alerts/alerts.models';
import { severityIcon, severityLabel, severityTone } from '../../shared/models/alert-severity';
import { statusClasses } from '../../shared/models/status-tone';

const SEVERITIES: readonly AlertSeverity[] = ['critical', 'high', 'medium', 'low', 'info'];

/**
 * All the alerts the person can see (SPEC-0012 §8.2): filter by source, severity and state, open or mark each one, and mark as
 * read everything the filters match. The filters live only here, not in the address.
 */
@Component({
  selector: 'app-alerts-page',
  imports: [
    DatePipe,
    MatButtonModule,
    MatButtonToggleModule,
    MatFormFieldModule,
    MatIconModule,
    MatPaginatorModule,
    MatProgressBarModule,
    MatSelectModule,
    RouterLink,
  ],
  templateUrl: './alerts-page.html',
  styleUrl: './alerts-page.scss',
})
export class AlertsPage {
  private readonly api = inject(AlertsApi);
  private readonly router = inject(Router);
  protected readonly inbox = inject(AlertInbox);

  protected readonly source = signal('');
  protected readonly severity = signal<AlertSeverity | ''>('');
  protected readonly state = signal<AlertState>('unread');
  protected readonly pageIndex = signal(0);
  protected readonly pageSize = signal(25);

  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly result = signal<Page<AlertItem> | null>(null);
  protected readonly now = signal(new Date());
  private readonly reload = new Subject<void>();

  protected readonly severities = SEVERITIES;
  protected readonly severityLabel = severityLabel;
  protected readonly severityIcon = severityIcon;
  protected readonly statusClasses = (alert: AlertItem) =>
    statusClasses(severityTone(alert.severity));
  protected readonly relativeTime = relativeTime;

  /** Only once the sources answered: before that an empty list is just "not loaded yet". */
  protected readonly noSources = computed(
    () => this.inbox.sourcesLoaded() && this.inbox.sources().length === 0,
  );

  private readonly filter = computed<AlertFilter>(() => ({
    state: this.state(),
    ...(this.source() ? { source: this.source() } : {}),
    ...(this.severity() ? { severity: this.severity() as AlertSeverity } : {}),
  }));

  constructor() {
    this.inbox.start();

    const reload = this.reload.pipe(startWith(undefined));
    combineLatest([
      toObservable(this.filter),
      toObservable(this.pageIndex),
      toObservable(this.pageSize),
      reload,
    ])
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.failed.set(false);
        }),
        switchMap(([filter, index, size]) =>
          this.api.list(filter, index + 1, size).pipe(
            catchError(() => {
              this.failed.set(true);
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((result) => {
        this.result.set(result);
        this.now.set(new Date());
        this.loading.set(false);
        // The last alert of the last page left this view (it was read, for example).
        if (result && result.items.length === 0 && result.total > 0) {
          this.pageIndex.set(Math.ceil(result.total / this.pageSize()) - 1);
        }
      });
  }

  protected onSource(key: string): void {
    this.pageIndex.set(0);
    this.source.set(key);
  }

  protected onSeverity(value: AlertSeverity | ''): void {
    this.pageIndex.set(0);
    this.severity.set(value);
  }

  protected onState(value: AlertState): void {
    this.pageIndex.set(0);
    this.state.set(value);
  }

  protected onPage(event: PageEvent): void {
    this.pageSize.set(event.pageSize);
    this.pageIndex.set(event.pageIndex);
  }

  protected retry(): void {
    this.reload.next();
  }

  protected target(alert: AlertItem): UrlTree {
    return linkTree(this.router, alert.link ?? '/alerts');
  }

  /** Opening an alert marks it read (RF-11); a resolved alert still answers 204. */
  protected view(alert: AlertItem): void {
    this.markRead(alert);
  }

  protected markRead(alert: AlertItem): void {
    this.api
      .markRead(alert.id)
      .subscribe({ next: () => this.changed(), error: () => this.changed() });
  }

  protected markUnread(alert: AlertItem): void {
    this.api
      .markUnread(alert.id)
      .subscribe({ next: () => this.changed(), error: () => this.changed() });
  }

  /** Everything the current filters match, in every page (RF-13). */
  protected markAll(): void {
    this.api
      .readAll(this.filter())
      .subscribe({ next: () => this.changed(), error: () => this.changed() });
  }

  private changed(): void {
    this.inbox.refresh();
    this.reload.next();
  }
}
