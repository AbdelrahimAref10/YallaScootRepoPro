import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';
import { Meta, Title } from '@angular/platform-browser';
import { AppLang, LandingLanguageService } from './landing-language.service';

const ORIGIN = 'https://yallascoot.com';

/** Each landing language has its own URL, so search engines can index all three. */
export const LANDING_PATHS: Record<AppLang, string> = { en: '/', de: '/de', ru: '/ru' };

const OG_LOCALES: Record<AppLang, string> = { en: 'en_US', de: 'de_DE', ru: 'ru_RU' };

/** Same questions the FAQ section shows (FaqComponent.items). */
const FAQ_ITEMS = [1, 3, 4, 5, 6];

/**
 * Writes the landing page's <head> for one language: title, description, social tags,
 * canonical + hreflang links and the FAQ structured data. Runs during prerendering too,
 * so /, /de and /ru each ship with their own head in the static HTML.
 */
@Injectable({ providedIn: 'root' })
export class LandingSeoService {
  private readonly doc = inject(DOCUMENT);
  private readonly meta = inject(Meta);
  private readonly title = inject(Title);
  private readonly lang = inject(LandingLanguageService);

  apply(lang: AppLang): void {
    const t = (key: string) => this.lang.instant(key);
    const url = ORIGIN + LANDING_PATHS[lang];

    this.doc.documentElement.lang = lang;
    this.title.setTitle(t('SEO.TITLE'));
    this.meta.updateTag({ name: 'description', content: t('SEO.DESCRIPTION') });
    this.meta.updateTag({ property: 'og:url', content: url });
    this.meta.updateTag({ property: 'og:title', content: t('SEO.OG_TITLE') });
    this.meta.updateTag({ property: 'og:description', content: t('SEO.OG_DESCRIPTION') });
    this.meta.updateTag({ property: 'og:locale', content: OG_LOCALES[lang] });
    this.meta.getTags('property="og:locale:alternate"').forEach(tag => this.meta.removeTagElement(tag));
    (Object.keys(OG_LOCALES) as AppLang[])
      .filter(other => other !== lang)
      .forEach(other => this.meta.addTag({ property: 'og:locale:alternate', content: OG_LOCALES[other] }));
    this.meta.updateTag({ name: 'twitter:title', content: t('SEO.OG_TITLE') });
    this.meta.updateTag({ name: 'twitter:description', content: t('SEO.OG_DESCRIPTION') });

    this.setLink('canonical', url);
    this.doc.head.querySelectorAll('link[rel="alternate"][hreflang]').forEach(link => link.remove());
    (Object.keys(LANDING_PATHS) as AppLang[]).forEach(code => this.addAlternate(code, ORIGIN + LANDING_PATHS[code]));
    this.addAlternate('x-default', ORIGIN + LANDING_PATHS.en);

    this.setFaqData();
  }

  private setLink(rel: string, href: string): void {
    let link = this.doc.head.querySelector<HTMLLinkElement>(`link[rel="${rel}"]`);
    if (!link) {
      link = this.doc.createElement('link');
      link.setAttribute('rel', rel);
      this.doc.head.appendChild(link);
    }
    link.setAttribute('href', href);
  }

  private addAlternate(hreflang: string, href: string): void {
    const link = this.doc.createElement('link');
    link.setAttribute('rel', 'alternate');
    link.setAttribute('hreflang', hreflang);
    link.setAttribute('href', href);
    this.doc.head.appendChild(link);
  }

  private setFaqData(): void {
    const t = (key: string) => this.lang.instant(key);
    const data = {
      '@context': 'https://schema.org',
      '@type': 'FAQPage',
      mainEntity: FAQ_ITEMS.map(i => ({
        '@type': 'Question',
        name: t(`FAQ.Q${i}`),
        acceptedAnswer: { '@type': 'Answer', text: t(`FAQ.A${i}`) }
      }))
    };
    let script = this.doc.getElementById('ld-faq');
    if (!script) {
      script = this.doc.createElement('script');
      script.id = 'ld-faq';
      script.setAttribute('type', 'application/ld+json');
      this.doc.head.appendChild(script);
    }
    script.textContent = JSON.stringify(data);
  }
}
