import { DOCUMENT } from '@angular/common';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { AlertsApi } from './alerts-api';
import { AlertSourceItem } from './alerts.models';

const POLL_MS = 60_000;

/**
 * State of the alert bell (SPEC-0012 RF-12, RF-15, RNF-3): the sources the person sees, the unread count, and its polling every
 * 60 s while the tab is visible. A failed request keeps the last value and the cycle, without any notification; if the sources fail, they are retried in 60 s.
 */
@Injectable({ providedIn: 'root' })
export class AlertInbox {
  private readonly api = inject(AlertsApi);
  private readonly document = inject(DOCUMENT);
  private readonly sourcesState = signal<AlertSourceItem[]>([]);
  private readonly countState = signal(0);
  private readonly loadedState = signal(false);
  private timer: ReturnType<typeof setInterval> | null = null;
  private retry: ReturnType<typeof setTimeout> | null = null;
  private running = false;
  private sourcesRequest: Subscription | null = null;
  private countRequest: Subscription | null = null;

  readonly sources = this.sourcesState.asReadonly();
  readonly unreadCount = this.countState.asReadonly();
  /** The sources answered at least once: an empty list means "no permission" only from then on. */
  readonly sourcesLoaded = this.loadedState.asReadonly();
  /** The person can see at least one source: the bell exists. */
  readonly enabled = computed(() => this.sourcesState().length > 0);

  private readonly onVisibility = () => {
    if (this.visible()) this.refresh();
  };

  /** Loads the sources once; if there are any, counts now and keeps counting while the tab is visible. */
  start(): void {
    if (this.running) return;
    this.running = true;
    this.sourcesRequest = this.api.sources().subscribe({
      next: (sources) => {
        this.sourcesState.set(sources);
        this.loadedState.set(true);
        if (sources.length === 0) return;
        this.refresh();
        this.timer = setInterval(() => {
          if (this.visible()) this.refresh();
        }, POLL_MS);
        this.document.addEventListener('visibilitychange', this.onVisibility);
      },
      error: () => {
        // Not started after all: a later start() (or the retry in one cycle) tries the sources again.
        this.running = false;
        this.retry = setTimeout(() => {
          this.retry = null;
          this.start();
        }, POLL_MS);
      },
    });
  }

  stop(): void {
    this.running = false;
    if (this.retry !== null) clearTimeout(this.retry);
    this.retry = null;
    if (this.timer !== null) clearInterval(this.timer);
    this.timer = null;
    this.document.removeEventListener('visibilitychange', this.onVisibility);
    this.sourcesRequest?.unsubscribe();
    this.countRequest?.unsubscribe();
    this.sourcesRequest = this.countRequest = null;
  }

  /** Counts now (after the person's own actions, RF-15). */
  refresh(): void {
    this.countRequest?.unsubscribe();
    this.countRequest = this.api.unreadCount().subscribe({
      next: (count) => this.countState.set(count),
      error: () => undefined,
    });
  }

  private visible(): boolean {
    return this.document.visibilityState === 'visible';
  }
}
