import { Component, HostListener, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AppLang, LandingLanguageService } from '../../services/landing-language.service';
import { LandingTranslatePipe } from '../../pipes/landing-translate.pipe';
import { LANDING_PATHS } from '../../services/landing-seo.service';
import { LandingSiteContentService } from '../../services/landing-site-content.service';

@Component({
  selector: 'app-navbar',
  standalone: true,
  imports: [CommonModule, RouterLink, LandingTranslatePipe],
  templateUrl: './navbar.component.html'
})
export class NavbarComponent {
  scrolled = false;
  open = false;
  langOpen = false;
  missingFlags: Record<string, boolean> = {};
  langs: { id: AppLang; code: string; label: string; flag: string; path: string }[] = [
    { id: 'en', code: 'EN', label: 'English', flag: 'flag-en.png', path: LANDING_PATHS.en },
    { id: 'ru', code: 'RU', label: 'Русский', flag: 'flag-ru.png', path: LANDING_PATHS.ru },
    { id: 'de', code: 'DE', label: 'Deutsch', flag: 'flag-de.png', path: LANDING_PATHS.de }
  ];

  private readonly site = inject(LandingSiteContentService);

  constructor(public langService: LandingLanguageService) {}

  /** "Get started": on a phone, straight to the customer app in that phone's store; elsewhere the download section. */
  get startStoreUrl(): string | null {
    return this.site.directUrl('customer');
  }

  get currentLang() {
    return this.langs.find((lang) => lang.id === this.langService.currentLang) ?? this.langs[0];
  }

  @HostListener('window:scroll')
  onScroll() {
    this.scrolled = window.scrollY > 24;
  }

  @HostListener('document:click')
  closeLangMenu() {
    this.langOpen = false;
  }

  @HostListener('document:keydown.escape')
  onEscape() {
    this.langOpen = false;
  }

  toggleLang(event: Event) {
    event.stopPropagation();
    this.langOpen = !this.langOpen;
  }

  switchLang(lang: AppLang) {
    this.langService.setLanguage(lang);
    this.langOpen = false;
  }

  onFlagError(file: string) {
    this.missingFlags = { ...this.missingFlags, [file]: true };
  }

  closeMenu() {
    this.open = false;
    this.langOpen = false;
  }
}
