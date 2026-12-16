import { Component, Input } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { LandingTranslatePipe } from '../pipes/landing-translate.pipe';

/**
 * App Store / Google Play download button. Opens the store page in a new tab (on a phone the
 * store app takes over). Without a link yet it shows as "Coming soon" and does nothing.
 */
@Component({
  selector: 'app-store-badge',
  standalone: true,
  imports: [LandingTranslatePipe, NgTemplateOutlet],
  template: `
    @if (url) {
      <a
        class="store-badge"
        [class.store-badge--light]="light"
        [class.store-badge--lg]="size === 'lg'"
        [href]="url"
        target="_blank"
        rel="noopener"
        [attr.aria-label]="label + ' – ' + ((store === 'apple' ? 'APPS.APPLE_LINE2' : 'APPS.GOOGLE_LINE2') | translate)"
      >
        <ng-container *ngTemplateOutlet="body" />
      </a>
    } @else {
      <span class="store-badge store-badge--soon" [class.store-badge--light]="light" [class.store-badge--lg]="size === 'lg'" aria-disabled="true">
        <ng-container *ngTemplateOutlet="body" />
      </span>
    }

    <ng-template #body>
      @if (store === 'apple') {
        <svg class="store-badge__icon" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
          <path d="M16.37 12.62c-.02-2.3 1.88-3.4 1.96-3.46-1.07-1.56-2.73-1.78-3.32-1.8-1.41-.14-2.76.83-3.48.83-.72 0-1.82-.81-3-.79-1.54.02-2.97.9-3.76 2.28-1.61 2.78-.41 6.9 1.15 9.16.77 1.1 1.68 2.34 2.87 2.3 1.15-.05 1.59-.75 2.98-.75 1.39 0 1.78.75 3 .72 1.24-.02 2.02-1.12 2.78-2.23.88-1.28 1.24-2.52 1.26-2.58-.03-.01-2.41-.93-2.44-3.68zM14.1 5.86c.63-.77 1.06-1.83.94-2.9-.91.04-2.02.61-2.67 1.37-.58.67-1.1 1.76-.96 2.8 1.02.08 2.06-.51 2.69-1.27z"/>
        </svg>
      } @else {
        <svg class="store-badge__icon" viewBox="0 0 24 24" aria-hidden="true">
          <path fill="#00d7fe" d="M3.6 2.3c-.3.3-.4.8-.4 1.4v16.6c0 .6.1 1.1.4 1.4l.1.1 9.3-9.3v-.2L3.7 2.2l-.1.1z"/>
          <path fill="#ffce00" d="M16.1 15.6 13 12.5v-.2l3.1-3.1.1.1 3.7 2.1c1 .6 1 1.6 0 2.2l-3.7 2.1-.1-.1z"/>
          <path fill="#ff3a44" d="M16.2 15.5 13 12.4l-9.4 9.4c.3.4.9.4 1.6 0l11-6.3"/>
          <path fill="#00f076" d="M16.2 9.3 5.2 3c-.7-.4-1.3-.3-1.6 0l9.4 9.4 3.2-3.1z"/>
        </svg>
      }
      <span class="store-badge__text">
        <small>{{ (url ? (store === 'apple' ? 'APPS.APPLE_LINE1' : 'APPS.GOOGLE_LINE1') : 'APPS.SOON') | translate }}</small>
        <strong>{{ (store === 'apple' ? 'APPS.APPLE_LINE2' : 'APPS.GOOGLE_LINE2') | translate }}</strong>
      </span>
    </ng-template>
  `,
  styles: [
    `
      :host { display: inline-block; }
      .store-badge {
        display: inline-flex;
        align-items: center;
        gap: 0.6rem;
        min-width: 10.5rem;
        padding: 0.55rem 1rem 0.55rem 0.8rem;
        border: 1px solid rgba(255, 255, 255, 0.28);
        border-radius: 0.75rem;
        background: #0b0b0c;
        color: #fff;
        text-decoration: none;
        transition: transform 0.15s ease, background-color 0.15s ease, border-color 0.15s ease;
      }
      a.store-badge:hover { transform: translateY(-1px); background: #1d1d20; border-color: rgba(255, 255, 255, 0.5); }
      a.store-badge:focus-visible { outline: 3px solid #f5b301; outline-offset: 3px; }
      .store-badge--light { border-color: #0b0b0c; }
      .store-badge--soon { opacity: 0.55; cursor: default; }
      .store-badge--lg { min-width: 12.5rem; padding: 0.8rem 1.4rem 0.8rem 1.1rem; border-radius: 0.95rem; gap: 0.8rem; box-shadow: 0 14px 30px -12px rgba(0, 0, 0, 0.7); }
      .store-badge--lg .store-badge__icon { width: 2rem; height: 2rem; }
      .store-badge--lg .store-badge__text small { font-size: 0.72rem; }
      .store-badge--lg .store-badge__text strong { font-size: 1.3rem; }
      .store-badge__icon { width: 1.6rem; height: 1.6rem; flex-shrink: 0; }
      .store-badge__text { display: flex; flex-direction: column; line-height: 1.1; text-align: left; }
      .store-badge__text small { font-size: 0.66rem; font-weight: 600; letter-spacing: 0.02em; opacity: 0.85; }
      .store-badge__text strong { font-size: 1.08rem; font-weight: 700; letter-spacing: -0.01em; }
    `
  ]
})
export class StoreBadgeComponent {
  @Input({ required: true }) store!: 'apple' | 'google';
  @Input() url: string | null = null;
  /** The app name, for screen readers ("Yalla Scoot – Google Play"). */
  @Input() label = '';
  /** On a light background (adds a dark outline). */
  @Input() light = false;
  @Input() size: 'md' | 'lg' = 'md';
}
