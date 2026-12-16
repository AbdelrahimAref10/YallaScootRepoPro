import { Injectable, PLATFORM_ID, inject, signal } from '@angular/core';
import { isPlatformBrowser } from '@angular/common';

/** What the admin edits on the "Website" page (GET /api/general/SiteContent). */
export interface LandingSiteContent {
  customerAppStoreUrl?: string | null;
  customerPlayStoreUrl?: string | null;
  riderAppStoreUrl?: string | null;
  riderPlayStoreUrl?: string | null;
  biographyTitleEn?: string | null;
  biographyTitleDe?: string | null;
  biographyTitleRu?: string | null;
  biographyBodyEn?: string | null;
  biographyBodyDe?: string | null;
  biographyBodyRu?: string | null;
  biographyImageUrls?: string[] | null;
}

export type AppKind = 'customer' | 'rider';
export type MobileOs = 'android' | 'ios' | null;

/**
 * Loads the admin-edited landing content once, in the browser only: the landing is prerendered
 * at build time (no HttpClient, no API), so the prerendered HTML has the sections without it
 * and they fill in when the page runs.
 */
@Injectable({ providedIn: 'root' })
export class LandingSiteContentService {
  private readonly isBrowser = isPlatformBrowser(inject(PLATFORM_ID));
  private started = false;

  readonly content = signal<LandingSiteContent | null>(null);

  /** The visitor's phone OS, so a download button can go straight to the right store. */
  readonly mobileOs: MobileOs = this.detectOs();

  load(): void {
    if (!this.isBrowser || this.started) return;
    this.started = true;
    fetch('/api/general/SiteContent', { headers: { Accept: 'application/json' } })
      .then(r => (r.ok ? r.json() : null))
      .then((data: LandingSiteContent | null) => this.content.set(data ?? {}))
      .catch(() => this.content.set({}));
  }

  storeUrl(app: AppKind, store: 'apple' | 'google'): string | null {
    const c = this.content();
    if (!c) return null;
    const url = app === 'customer'
      ? (store === 'apple' ? c.customerAppStoreUrl : c.customerPlayStoreUrl)
      : (store === 'apple' ? c.riderAppStoreUrl : c.riderPlayStoreUrl);
    return url?.trim() || null;
  }

  /** On a phone, the store of that phone; elsewhere null (show both buttons instead). */
  directUrl(app: AppKind): string | null {
    if (this.mobileOs === 'android') return this.storeUrl(app, 'google');
    if (this.mobileOs === 'ios') return this.storeUrl(app, 'apple');
    return null;
  }

  private detectOs(): MobileOs {
    if (!this.isBrowser) return null;
    const ua = navigator.userAgent || '';
    if (/android/i.test(ua)) return 'android';
    // iPadOS 13+ reports itself as a Mac with touch.
    if (/iPhone|iPad|iPod/i.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1)) return 'ios';
    return null;
  }
}
