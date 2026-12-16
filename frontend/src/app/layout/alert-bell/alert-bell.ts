import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { MatBadge } from '@angular/material/badge';
import { MatIconButton } from '@angular/material/button';
import { MatDivider } from '@angular/material/divider';
import { MatIcon } from '@angular/material/icon';
import { MatMenu, MatMenuItem, MatMenuTrigger } from '@angular/material/menu';
import { MatTooltip } from '@angular/material/tooltip';
import { Router, RouterLink, UrlTree } from '@angular/router';
import { badgeText, linkTree, relativeTime } from '../../core/alerts/alert-format';
import { AlertInbox } from '../../core/alerts/alert-inbox';
import { AlertsApi } from '../../core/alerts/alerts-api';
import { AlertItem } from '../../core/alerts/alerts.models';
import { severityIcon, severityLabel, severityTone } from '../../shared/models/alert-severity';
import { statusClasses } from '../../shared/models/status-tone';

/** Bell of the top bar (SPEC-0012 RF-12, RF-13, RNF-2): unread count and a menu with the 10 latest unread alerts. */
@Component({
  selector: 'app-alert-bell',
  imports: [
    MatBadge,
    MatIconButton,
    MatDivider,
    MatIcon,
    MatMenu,
    MatMenuItem,
    MatMenuTrigger,
    MatTooltip,
    RouterLink,
  ],
  templateUrl: './alert-bell.html',
  styleUrl: './alert-bell.scss',
})
export class AlertBell implements OnInit, OnDestroy {
  protected readonly inbox = inject(AlertInbox);
  private readonly api = inject(AlertsApi);
  private readonly router = inject(Router);

  protected readonly alerts = signal<readonly AlertItem[]>([]);
  protected readonly loaded = signal(false);
  protected readonly now = signal(new Date());

  protected readonly badge = computed(() => badgeText(this.inbox.unreadCount()));
  protected readonly label = computed(() => {
    const count = this.inbox.unreadCount();
    return count === 0
      ? 'Alertas, ninguna sin leer'
      : `${count} ${count === 1 ? 'alerta sin leer' : 'alertas sin leer'}`;
  });

  protected readonly severityIcon = severityIcon;
  protected readonly severityLabel = severityLabel;
  protected readonly statusClasses = (alert: AlertItem) =>
    statusClasses(severityTone(alert.severity));
  protected readonly relativeTime = relativeTime;

  ngOnInit(): void {
    this.inbox.start();
  }

  ngOnDestroy(): void {
    this.inbox.stop();
  }

  protected opened(): void {
    this.now.set(new Date());
    this.api.list({ state: 'unread' }, 1, 10).subscribe({
      next: (page) => {
        this.alerts.set(page.items);
        this.loaded.set(true);
      },
      error: () => undefined,
    });
    this.inbox.refresh();
  }

  protected target(alert: AlertItem): UrlTree {
    return linkTree(this.router, alert.link ?? '/alerts');
  }

  /** Opening an alert marks it read (RF-11); a resolved alert still answers 204. */
  protected open(alert: AlertItem): void {
    this.api.markRead(alert.id).subscribe({
      next: () => this.inbox.refresh(),
      error: () => undefined,
    });
  }

  protected markAll(): void {
    this.api.readAll({ state: 'unread' }).subscribe({
      next: () => {
        this.alerts.set([]);
        this.inbox.refresh();
      },
      error: () => undefined,
    });
  }
}
