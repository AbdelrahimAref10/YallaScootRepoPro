import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { AuthService } from '../../core/services/auth.service';
import { LocaleService } from '../../core/services/locale.service';
import { Permissions } from '../../core/models/permissions';
import { TranslatePipe } from '../../shared/pipes/translate.pipe';

/** GET/PUT api/admin/AdminEmail. The API key is write-only: the page only learns whether one is saved. */
interface EmailSettings {
  enabled: boolean;
  hasApiKey: boolean;
  apiKeyHint?: string | null;
  sender: string;
  senderName: string;
  isConfigured: boolean;
  lastResult?: string | null;
}

/** Email (Brevo) part of the SMS page; same permissions as SMS. */
@Component({
  selector: 'app-email-settings',
  standalone: true,
  imports: [FormsModule, TranslatePipe],
  templateUrl: './email-settings.component.html',
  // The panels are laid out by the page's .st column.
  host: { style: 'display: contents' },
  styleUrls: ['../../shared/styles/settings-table.css', '../payment-methods/payment-methods.component.css']
})
export class EmailSettingsComponent implements OnInit {
  private static readonly url = '/api/admin/AdminEmail';

  private readonly http = inject(HttpClient);
  private readonly authService = inject(AuthService);
  private readonly localeService = inject(LocaleService);

  settings: EmailSettings | null = null;
  /** Empty apiKey keeps the saved one. */
  form = { enabled: false, apiKey: '', sender: '', senderName: '' };
  testAddress = '';
  isSaving = false;
  isTesting = false;
  errorMessage = '';
  successMessage = '';

  get canEdit(): boolean {
    return this.authService.hasPermission(Permissions.Admin.Sms.Edit);
  }

  ngOnInit(): void {
    this.http.get<EmailSettings>(EmailSettingsComponent.url).subscribe({
      next: settings => this.apply(settings),
      error: error => this.fail(error, 'common.failedToLoad')
    });
  }

  save(clearApiKey = false): void {
    if (!this.canEdit || this.isSaving) {
      return;
    }
    this.isSaving = true;
    this.clearMessages();

    const body = {
      enabled: this.form.enabled,
      apiKey: clearApiKey ? null : this.form.apiKey.trim() || null,
      sender: this.form.sender.trim(),
      senderName: this.form.senderName.trim() || null,
      clearApiKey
    };

    this.http.put<EmailSettings>(EmailSettingsComponent.url, body).subscribe({
      next: settings => {
        this.apply(settings);
        this.successMessage = this.localeService.translate('email.saved');
        this.isSaving = false;
      },
      error: error => {
        this.fail(error, 'common.failedToSave');
        this.isSaving = false;
      }
    });
  }

  sendTest(): void {
    if (!this.canEdit || this.isTesting || !this.testAddress.trim()) {
      return;
    }
    this.isTesting = true;
    this.clearMessages();

    this.http.post<EmailSettings>(`${EmailSettingsComponent.url}/Test`, { email: this.testAddress.trim() }).subscribe({
      next: settings => {
        this.settings = settings;
        this.successMessage = this.localeService.translate('email.testSent');
        this.isTesting = false;
      },
      error: error => {
        this.fail(error, 'email.testFailed');
        this.isTesting = false;
      }
    });
  }

  private apply(settings: EmailSettings): void {
    this.settings = settings;
    this.form = {
      enabled: !!settings.enabled,
      apiKey: '',
      sender: settings.sender ?? '',
      senderName: settings.senderName ?? ''
    };
  }

  private clearMessages(): void {
    this.errorMessage = '';
    this.successMessage = '';
  }

  private fail(error: unknown, fallbackKey: string): void {
    const body = error instanceof HttpErrorResponse ? error.error : null;
    this.errorMessage = typeof body?.errorMessage === 'string' && body.errorMessage
      ? body.errorMessage
      : this.localeService.translate(fallbackKey);
  }
}
