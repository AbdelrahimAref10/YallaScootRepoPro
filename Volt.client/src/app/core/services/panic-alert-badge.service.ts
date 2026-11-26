import { Injectable, inject, signal } from '@angular/core';
import { Subscription, filter, interval } from 'rxjs';
import { AdminPanicAlertClient } from './clientAPI';
import { SignalRService } from './signalr.service';

/** NotificationType.PanicAlert on the backend. */
export const PANIC_ALERT_NOTIFICATION_TYPE = 10;

/** Open panic alert count for the admin menu badge: refreshed on a live panic notification and every minute. */
@Injectable({ providedIn: 'root' })
export class PanicAlertBadgeService {
  private readonly client = inject(AdminPanicAlertClient);
  private readonly signalRService = inject(SignalRService);

  readonly openCount = signal(0);

  private subscription?: Subscription;

  start(): void {
    if (this.subscription) {
      return;
    }

    this.subscription = new Subscription();
    this.subscription.add(
      this.signalRService.notification$
        .pipe(filter(n => n?.notificationType === PANIC_ALERT_NOTIFICATION_TYPE))
        .subscribe(() => this.refresh())
    );
    this.subscription.add(interval(60_000).subscribe(() => this.refresh()));
    this.refresh();
  }

  stop(): void {
    this.subscription?.unsubscribe();
    this.subscription = undefined;
  }

  refresh(): void {
    this.client.getOpenCount().subscribe({
      next: count => this.openCount.set(count ?? 0),
      error: () => undefined
    });
  }
}
