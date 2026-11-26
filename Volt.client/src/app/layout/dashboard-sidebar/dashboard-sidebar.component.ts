import { Component, EventEmitter, Input, OnDestroy, Output, effect, untracked } from '@angular/core';
import { RouterModule } from '@angular/router';
import { TranslatePipe } from '../../shared/pipes/translate.pipe';
import { AuthService } from '../../core/services/auth.service';
import { ADMIN_MENU_ITEMS, DashboardMenuItem } from '../../core/models/panel-menus';
import { PanicAlertBadgeService } from '../../core/services/panic-alert-badge.service';

export type { DashboardMenuItem } from '../../core/models/panel-menus';

@Component({
  selector: 'app-dashboard-sidebar',
  standalone: true,
  imports: [RouterModule, TranslatePipe],
  templateUrl: './dashboard-sidebar.component.html',
  styleUrl: './dashboard-sidebar.component.css'
})
export class DashboardSidebarComponent implements OnDestroy {
  @Input() isOpen = true;
  @Input() isMobileOpen = false;
  @Input() menuItems: DashboardMenuItem[] = ADMIN_MENU_ITEMS;
  /** Route that should use exact routerLinkActive matching (home/dashboard). */
  @Input() exactActiveRoute = '/main/dashboard';
  @Input() footerKey = 'app.adminFooter';
  @Output() closeMobile: EventEmitter<void> = new EventEmitter<void>();

  private badgeStarted = false;

  constructor(
    private authService: AuthService,
    private panicAlertBadge: PanicAlertBadgeService
  ) {
    // Only the admin menu has badges, and only for users who may open that page. Permissions can
    // arrive after the first render, so this re-checks whenever they change.
    effect(() => {
      if (!this.badgeStarted && this.visibleItems.some(item => item.badge === 'panicAlerts')) {
        this.badgeStarted = true;
        untracked(() => this.panicAlertBadge.start());
      }
    });
  }

  ngOnDestroy(): void {
    if (this.badgeStarted) {
      this.panicAlertBadge.stop();
    }
  }

  /** Number shown next to the item, 0 for none. */
  badgeCount(item: DashboardMenuItem): number {
    return item.badge === 'panicAlerts' ? this.panicAlertBadge.openCount() : 0;
  }

  /** Menu items the user's sub-role may open (reads the permissions signal, so it updates live). */
  get visibleItems(): DashboardMenuItem[] {
    return this.menuItems.filter(item => !item.permission || this.authService.hasPermission(item.permission));
  }

  /** True when this item opens a new section (its group differs from the previous visible item's). */
  startsGroup(index: number): boolean {
    const items = this.visibleItems;
    const key = items[index]?.groupKey;
    return !!key && key !== items[index - 1]?.groupKey;
  }

  onCloseMobile(): void {
    this.closeMobile.emit();
  }

  onNavClick(): void {
    if (this.isMobileOpen) {
      this.closeMobile.emit();
    }
  }
}
