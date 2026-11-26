import { Component, OnDestroy, OnInit, inject } from '@angular/core';
import { DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterModule } from '@angular/router';
import { Subscription, filter } from 'rxjs';
import {
  AdminPanicAlertClient,
  AdminPanicAlertDto,
  PanicAlertStatus,
  ResolvePanicAlertCommand,
  UpdatePanicSettingsCommand
} from '../../core/services/clientAPI';
import { AuthService } from '../../core/services/auth.service';
import { LocaleService } from '../../core/services/locale.service';
import { SignalRService } from '../../core/services/signalr.service';
import { PanicAlertBadgeService, PANIC_ALERT_NOTIFICATION_TYPE } from '../../core/services/panic-alert-badge.service';
import { Permissions } from '../../core/models/permissions';
import { TranslatePipe } from '../../shared/pipes/translate.pipe';
import { PaginationComponent } from '../../shared/components/pagination/pagination.component';

type StatusFilter = 'all' | 'open' | 'resolved';

@Component({
  selector: 'app-panic-alerts',
  standalone: true,
  imports: [DatePipe, FormsModule, RouterModule, TranslatePipe, PaginationComponent],
  templateUrl: './panic-alerts.component.html',
  styleUrls: ['../../shared/styles/settings-table.css']
})
export class PanicAlertsComponent implements OnInit, OnDestroy {
  private readonly client = inject(AdminPanicAlertClient);
  private readonly authService = inject(AuthService);
  private readonly localeService = inject(LocaleService);
  private readonly signalRService = inject(SignalRService);
  private readonly badge = inject(PanicAlertBadgeService);

  readonly Status = PanicAlertStatus;

  alerts: AdminPanicAlertDto[] = [];
  currentPage = 1;
  pageSize = 20;
  totalCount = 0;
  totalPages = 0;
  statusFilter: StatusFilter = 'all';
  isLoading = true;
  errorMessage = '';
  successMessage = '';

  emergencyPhone = '';
  savedEmergencyPhone = '';
  isSavingPhone = false;

  resolving: AdminPanicAlertDto | null = null;
  resolveNote = '';
  isResolving = false;

  private liveSub?: Subscription;

  get canEdit(): boolean {
    return this.authService.hasPermission(Permissions.Admin.PanicAlerts.Edit);
  }

  ngOnInit(): void {
    this.loadSettings();
    this.loadAlerts();

    // A new alert while the page is open: show it straight away.
    this.liveSub = this.signalRService.notification$
      .pipe(filter(n => n?.notificationType === PANIC_ALERT_NOTIFICATION_TYPE))
      .subscribe(() => this.loadAlerts(false));
  }

  ngOnDestroy(): void {
    this.liveSub?.unsubscribe();
  }

  loadSettings(): void {
    this.client.getSettings().subscribe({
      next: settings => {
        this.emergencyPhone = settings.emergencyPhone ?? '';
        this.savedEmergencyPhone = this.emergencyPhone;
      },
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToLoad');
      }
    });
  }

  saveEmergencyPhone(): void {
    if (!this.canEdit || this.isSavingPhone) {
      return;
    }

    this.isSavingPhone = true;
    this.errorMessage = '';
    this.successMessage = '';

    const command = new UpdatePanicSettingsCommand();
    command.emergencyPhone = this.emergencyPhone.trim();

    this.client.updateSettings(command).subscribe({
      next: settings => {
        this.emergencyPhone = settings.emergencyPhone ?? '';
        this.savedEmergencyPhone = this.emergencyPhone;
        this.successMessage = this.localeService.translate('panicAlerts.phoneSaved');
        this.isSavingPhone = false;
      },
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToSave');
        this.isSavingPhone = false;
      }
    });
  }

  setFilter(value: StatusFilter): void {
    if (this.statusFilter === value) {
      return;
    }
    this.statusFilter = value;
    this.currentPage = 1;
    this.loadAlerts();
  }

  onPageChange(page: number): void {
    this.currentPage = page;
    this.loadAlerts();
  }

  loadAlerts(showSpinner = true): void {
    if (showSpinner) {
      this.isLoading = true;
    }

    const status = this.statusFilter === 'open'
      ? PanicAlertStatus.Open
      : this.statusFilter === 'resolved' ? PanicAlertStatus.Resolved : null;

    this.client.getAll(this.currentPage, this.pageSize, status).subscribe({
      next: page => {
        this.alerts = page.items ?? [];
        this.totalCount = page.totalCount ?? 0;
        this.totalPages = page.totalPages ?? 0;
        this.isLoading = false;
      },
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToLoad');
        this.isLoading = false;
      }
    });
  }

  openResolve(alert: AdminPanicAlertDto): void {
    this.resolving = alert;
    this.resolveNote = '';
  }

  closeResolve(): void {
    if (!this.isResolving) {
      this.resolving = null;
    }
  }

  confirmResolve(): void {
    if (!this.resolving || this.isResolving) {
      return;
    }

    this.isResolving = true;
    this.errorMessage = '';
    this.successMessage = '';

    const command = new ResolvePanicAlertCommand();
    command.panicAlertId = this.resolving.panicAlertId;
    command.note = this.resolveNote.trim() || null;

    this.client.resolve(this.resolving.panicAlertId, command).subscribe({
      next: () => {
        this.isResolving = false;
        this.resolving = null;
        this.successMessage = this.localeService.translate('panicAlerts.resolvedOk');
        this.loadAlerts(false);
        this.badge.refresh();
      },
      error: error => {
        this.isResolving = false;
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToSave');
        this.resolving = null;
      }
    });
  }

  private extractErrorMessage(error: any): string {
    const result = error?.result;
    if (result?.errorMessage) {
      return result.errorMessage;
    }
    if (typeof error?.message === 'string' && !error.message.includes('server side')) {
      return error.message;
    }
    return '';
  }
}
