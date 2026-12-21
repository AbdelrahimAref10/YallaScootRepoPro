import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AdminPaymentMethodClient,
  AdminPaymentMethodDto,
  AdminSuperPaySettingsDto,
  UpdatePaymentMethodCommand,
  UpdateSuperPaySettingsCommand
} from '../../core/services/clientAPI';
import { AuthService } from '../../core/services/auth.service';
import { LocaleService } from '../../core/services/locale.service';
import { Permissions } from '../../core/models/permissions';
import { TranslatePipe } from '../../shared/pipes/translate.pipe';

interface PaymentMethodRow {
  method: number;
  code: string;
  nameEn: string;
  nameAr: string;
  isEnabled: boolean;
  sortOrder: number;
  /** Values as last saved, to know when the row has unsaved edits. */
  saved: string;
}

@Component({
  selector: 'app-payment-methods',
  standalone: true,
  imports: [FormsModule, TranslatePipe],
  templateUrl: './payment-methods.component.html',
  styleUrls: ['../../shared/styles/settings-table.css', './payment-methods.component.css']
})
export class PaymentMethodsComponent implements OnInit {
  private readonly client = inject(AdminPaymentMethodClient);
  private readonly authService = inject(AuthService);
  private readonly localeService = inject(LocaleService);

  rows: PaymentMethodRow[] = [];
  isLoading = true;
  savingMethod: number | null = null;
  errorMessage = '';
  successMessage = '';

  superPay: AdminSuperPaySettingsDto | null = null;
  /** The two keys are write-only: empty means keep the saved one. */
  spForm = { merchantCode: '', apiKey: '', secureHashKey: '', baseUrl: '', paymentMode: 'THREE_DS', trustUnsignedCallbacks: false };
  isSavingSuperPay = false;

  get canEdit(): boolean {
    return this.authService.hasPermission(Permissions.Admin.PaymentMethods.Edit);
  }

  ngOnInit(): void {
    this.load();
    this.loadSuperPay();
  }

  loadSuperPay(): void {
    this.client.getSuperPay().subscribe({
      next: settings => this.applySuperPay(settings),
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToLoad');
      }
    });
  }

  saveSuperPay(): void {
    this.submitSuperPay(false);
  }

  clearSuperPaySecrets(): void {
    this.submitSuperPay(true);
  }

  private submitSuperPay(clearSecrets: boolean): void {
    if (!this.canEdit || this.isSavingSuperPay) {
      return;
    }
    this.isSavingSuperPay = true;
    this.errorMessage = '';
    this.successMessage = '';

    const command = new UpdateSuperPaySettingsCommand();
    command.merchantCode = this.spForm.merchantCode.trim();
    command.apiKey = clearSecrets ? null : this.spForm.apiKey.trim() || null;
    command.secureHashKey = clearSecrets ? null : this.spForm.secureHashKey.trim() || null;
    command.baseUrl = this.spForm.baseUrl.trim() || null;
    command.paymentMode = this.spForm.paymentMode;
    command.trustUnsignedCallbacks = this.spForm.trustUnsignedCallbacks;
    command.clearSecrets = clearSecrets;

    this.client.updateSuperPay(command).subscribe({
      next: settings => {
        this.applySuperPay(settings);
        this.successMessage = this.localeService.translate('paymentMethods.superPaySaved');
        this.isSavingSuperPay = false;
      },
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToSave');
        this.isSavingSuperPay = false;
      }
    });
  }

  private applySuperPay(settings: AdminSuperPaySettingsDto): void {
    this.superPay = settings;
    this.spForm = {
      merchantCode: settings.merchantCode ?? '',
      apiKey: '',
      secureHashKey: '',
      baseUrl: settings.baseUrl ?? '',
      paymentMode: settings.paymentMode || 'THREE_DS',
      trustUnsignedCallbacks: !!settings.trustUnsignedCallbacks
    };
  }

  load(): void {
    this.isLoading = true;
    this.errorMessage = '';
    this.client.getAll().subscribe({
      next: items => {
        this.rows = items.map(item => this.toRow(item));
        this.isLoading = false;
      },
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToLoad');
        this.isLoading = false;
      }
    });
  }

  isDirty(row: PaymentMethodRow): boolean {
    return this.snapshot(row) !== row.saved;
  }

  isValid(row: PaymentMethodRow): boolean {
    return row.nameEn.trim().length > 0 && row.nameAr.trim().length > 0 && Number(row.sortOrder) >= 0;
  }

  save(row: PaymentMethodRow): void {
    if (!this.canEdit || !this.isValid(row) || this.savingMethod !== null) {
      return;
    }

    this.savingMethod = row.method;
    this.errorMessage = '';
    this.successMessage = '';

    const command = new UpdatePaymentMethodCommand();
    command.method = row.method;
    command.nameEn = row.nameEn.trim();
    command.nameAr = row.nameAr.trim();
    command.isEnabled = row.isEnabled;
    command.sortOrder = Number(row.sortOrder) || 0;

    this.client.update(row.method, command).subscribe({
      next: updated => {
        const index = this.rows.findIndex(r => r.method === row.method);
        if (index >= 0) {
          this.rows[index] = this.toRow(updated);
        }
        this.rows = [...this.rows].sort((a, b) => a.sortOrder - b.sortOrder || a.method - b.method);
        this.successMessage = this.localeService.translate('paymentMethods.saved');
        this.savingMethod = null;
      },
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToSave');
        this.savingMethod = null;
      }
    });
  }

  reset(row: PaymentMethodRow): void {
    Object.assign(row, JSON.parse(row.saved));
  }

  private toRow(item: AdminPaymentMethodDto): PaymentMethodRow {
    const row: PaymentMethodRow = {
      method: item.method,
      code: item.code,
      nameEn: item.nameEn ?? '',
      nameAr: item.nameAr ?? '',
      isEnabled: !!item.isEnabled,
      sortOrder: item.sortOrder ?? 0,
      saved: ''
    };
    row.saved = this.snapshot(row);
    return row;
  }

  private snapshot(row: PaymentMethodRow): string {
    return JSON.stringify({
      nameEn: row.nameEn,
      nameAr: row.nameAr,
      isEnabled: row.isEnabled,
      sortOrder: Number(row.sortOrder)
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
