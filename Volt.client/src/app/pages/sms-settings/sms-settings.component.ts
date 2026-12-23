import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { AuthService } from '../../core/services/auth.service';
import { LocaleService } from '../../core/services/locale.service';
import { Permissions } from '../../core/models/permissions';
import { TranslatePipe } from '../../shared/pipes/translate.pipe';
import { EmailSettingsComponent } from './email-settings.component';

/** GET/PUT api/admin/AdminSms. The API key is write-only: the page only learns whether one is saved. */
interface SmsSettings {
  enabled: boolean;
  clientId: string;
  hasApiKey: boolean;
  apiKeyHint?: string | null;
  sender: string;
  useSandbox: boolean;
  otpTemplate: string;
  isConfigured: boolean;
  lastResult?: string | null;
  updatedAt?: string | null;
  updatedBy?: string | null;
}

@Component({
  selector: 'app-sms-settings',
  standalone: true,
  imports: [FormsModule, TranslatePipe, EmailSettingsComponent],
  templateUrl: './sms-settings.component.html',
  styleUrls: ['../../shared/styles/settings-table.css', '../payment-methods/payment-methods.component.css']
})
export class SmsSettingsComponent implements OnInit {
  private static readonly url = '/api/admin/AdminSms';

  private readonly http = inject(HttpClient);
  private readonly authService = inject(AuthService);
  private readonly localeService = inject(LocaleService);

  settings: SmsSettings | null = null;
  /** Empty apiKey keeps the saved one. */
  form = { enabled: false, clientId: '', apiKey: '', sender: '', useSandbox: false, otpTemplate: 'sys-ar' };
  testNumber = '';
  isLoading = true;
  isSaving = false;
  isTesting = false;
  errorMessage = '';
  successMessage = '';

  get canEdit(): boolean {
    return this.authService.hasPermission(Permissions.Admin.Sms.Edit);
  }

  ngOnInit(): void {
    this.http.get<SmsSettings>(SmsSettingsComponent.url).subscribe({
      next: settings => {
        this.apply(settings);
        this.isLoading = false;
      },
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToLoad');
        this.isLoading = false;
      }
    });
  }

  save(clearApiKey = false): void {
    if (!this.canEdit || this.isSaving) {
      return;
    }
    this.isSaving = true;
    this.errorMessage = '';
    this.successMessage = '';

    const body = {
      enabled: this.form.enabled,
      clientId: this.form.clientId.trim(),
      apiKey: clearApiKey ? null : this.form.apiKey.trim() || null,
      sender: this.form.sender.trim(),
      useSandbox: this.form.useSandbox,
      otpTemplate: this.form.otpTemplate.trim() || null,
      clearApiKey
    };

    this.http.put<SmsSettings>(SmsSettingsComponent.url, body).subscribe({
      next: settings => {
        this.apply(settings);
        this.successMessage = this.localeService.translate('sms.saved');
        this.isSaving = false;
      },
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('common.failedToSave');
        this.isSaving = false;
      }
    });
  }

  sendTest(): void {
    if (!this.canEdit || this.isTesting || !this.testNumber.trim()) {
      return;
    }
    this.isTesting = true;
    this.errorMessage = '';
    this.successMessage = '';

    this.http.post<SmsSettings>(`${SmsSettingsComponent.url}/Test`, { mobileNumber: this.testNumber.trim() }).subscribe({
      next: settings => {
        this.settings = settings;
        this.successMessage = this.localeService.translate('sms.testSent');
        this.isTesting = false;
      },
      error: error => {
        this.errorMessage = this.extractErrorMessage(error) || this.localeService.translate('sms.testFailed');
        this.isTesting = false;
      }
    });
  }

  private apply(settings: SmsSettings): void {
    this.settings = settings;
    this.form = {
      enabled: !!settings.enabled,
      clientId: settings.clientId ?? '',
      apiKey: '',
      sender: settings.sender ?? '',
      useSandbox: !!settings.useSandbox,
      otpTemplate: settings.otpTemplate || 'sys-ar'
    };
  }

  private extractErrorMessage(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      const body = error.error;
      if (body && typeof body === 'object' && typeof body.errorMessage === 'string') {
        return body.errorMessage;
      }
    }
    return '';
  }
}
