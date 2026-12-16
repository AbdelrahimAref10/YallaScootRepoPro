import { Component, computed, inject } from '@angular/core';
import { LandingTranslatePipe } from '../../pipes/landing-translate.pipe';
import { RevealDirective } from '../../shared/reveal.directive';
import { LandingLanguageService } from '../../services/landing-language.service';
import { LandingSiteContentService } from '../../services/landing-site-content.service';

/**
 * "Our story": the biography the admin writes on the dashboard's Website page, with up to six
 * photos. Hidden until there is English text (German / Russian fall back to it).
 */
@Component({
  selector: 'app-story',
  standalone: true,
  imports: [LandingTranslatePipe, RevealDirective],
  templateUrl: './story.component.html',
  styles: [':host { display: block; }']
})
export class StoryComponent {
  private readonly site = inject(LandingSiteContentService);
  private readonly lang = inject(LandingLanguageService);

  readonly story = computed(() => {
    const c = this.site.content();
    if (!c) return null;

    const pick = (en?: string | null, de?: string | null, ru?: string | null) => {
      const current = this.lang.currentLang;
      const localized = current === 'de' ? de : current === 'ru' ? ru : en;
      return (localized?.trim() || en?.trim() || '');
    };

    const body = pick(c.biographyBodyEn, c.biographyBodyDe, c.biographyBodyRu);
    if (!body) return null;

    const images = (c.biographyImageUrls ?? []).filter(Boolean);
    return {
      title: pick(c.biographyTitleEn, c.biographyTitleDe, c.biographyTitleRu),
      paragraphs: body.split(/\n\s*\n/).map(p => p.trim()).filter(Boolean),
      cover: images[0] ?? null,
      side: images.slice(1, 3),
      strip: images.slice(3)
    };
  });
}
