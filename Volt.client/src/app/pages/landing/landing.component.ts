import { Component, HostListener, ViewEncapsulation } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { NavbarComponent } from './components/navbar/navbar.component';
import { HeroComponent } from './components/hero/hero.component';
import { AppsComponent } from './components/apps/apps.component';
import { AboutComponent } from './components/about/about.component';
import { FeaturesComponent } from './components/features/features.component';
import { WhyComponent } from './components/why/why.component';
import { FleetComponent } from './components/fleet/fleet.component';
import { CtaComponent } from './components/cta/cta.component';
import { StoryComponent } from './components/story/story.component';
import { TestimonialsComponent } from './components/testimonials/testimonials.component';
import { FaqComponent } from './components/faq/faq.component';
import { BlogComponent } from './components/blog/blog.component';
import { FooterComponent } from './components/footer/footer.component';
import { AppLang, LandingLanguageService } from './services/landing-language.service';
import { LandingSeoService } from './services/landing-seo.service';
import { LandingSiteContentService } from './services/landing-site-content.service';

@Component({
  selector: 'app-landing',
  standalone: true,
  imports: [
    NavbarComponent,
    HeroComponent,
    AppsComponent,
    AboutComponent,
    StoryComponent,
    FeaturesComponent,
    WhyComponent,
    FleetComponent,
    CtaComponent,
    TestimonialsComponent,
    FaqComponent,
    BlogComponent,
    FooterComponent
  ],
  templateUrl: './landing.component.html',
  styleUrl: './landing.component.css',
  // The landing's base styles (.lp-btn, .reveal, .eyebrow …) are shared by its
  // child components, so they are global but scoped under .yl-landing.
  encapsulation: ViewEncapsulation.None
})
export class LandingComponent {
  constructor(
    public langService: LandingLanguageService,
    route: ActivatedRoute,
    seo: LandingSeoService,
    siteContent: LandingSiteContentService
  ) {
    // The URL decides the language (/, /de, /ru), so each one is its own indexable page.
    const lang: AppLang = route.snapshot.data['lang'] ?? 'en';
    langService.setLanguage(lang);
    seo.apply(lang);
    // Store links and the biography come from the admin's Website page (browser only).
    siteContent.load();
  }

  /**
   * Section links are plain href="#about". With <base href="/"> the browser resolves them
   * to "/#about", which would leave /de or /ru for the English page, so scroll in place.
   */
  @HostListener('click', ['$event'])
  onClick(event: MouseEvent): void {
    const link = (event.target as HTMLElement).closest('a');
    const href = link?.getAttribute('href');
    if (!href || !href.startsWith('#') || event.ctrlKey || event.metaKey || event.shiftKey) {
      return;
    }
    event.preventDefault();
    document.getElementById(href.slice(1))?.scrollIntoView({ behavior: 'smooth' });
  }
}
