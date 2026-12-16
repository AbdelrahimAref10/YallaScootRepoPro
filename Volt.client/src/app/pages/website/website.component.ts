import { Component, OnInit, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AdminSiteContentClient,
  SiteContentDto,
  UpdateSiteContentCommand
} from '../../core/services/clientAPI';
import { LocaleService } from '../../core/services/locale.service';
import { TranslatePipe } from '../../shared/pipes/translate.pipe';
import { HasPermissionDirective } from '../../shared/directives/has-permission.directive';

type BioLang = 'En' | 'De' | 'Ru';

/** A biography image: a saved path, or a new upload as a data URL (sent as base64). */
interface BioImage {
  src: string;
}

const MAX_IMAGES = 6;
/** Uploads are scaled down to this many pixels on the long side before sending. */
const MAX_IMAGE_SIDE = 1800;
const STORE_URL = /^https?:\/\/\S+$/i;

/**
 * Landing page content the admin edits: the app download links and the "Our story"
 * (biography) section with its photos.
 */
@Component({
  selector: 'app-website',
  standalone: true,
  imports: [ReactiveFormsModule, TranslatePipe, HasPermissionDirective],
  templateUrl: './website.component.html',
  styleUrls: ['./website.component.css']
})
export class WebsiteComponent implements OnInit {
  private readonly localeService = inject(LocaleService);
  private readonly client = inject(AdminSiteContentClient);
  private readonly fb = inject(FormBuilder);

  readonly maxImages = MAX_IMAGES;
  readonly bioLangs: { code: BioLang; labelKey: string }[] = [
    { code: 'En', labelKey: 'website.langEn' },
    { code: 'De', labelKey: 'website.langDe' },
    { code: 'Ru', labelKey: 'website.langRu' }
  ];

  readonly apps = [
    {
      key: 'customer',
      nameKey: 'website.customerApp',
      links: [
        { control: 'customerPlayStoreUrl', store: 'google', placeholder: 'https://play.google.com/store/apps/details?id=…' },
        { control: 'customerAppStoreUrl', store: 'apple', placeholder: 'https://apps.apple.com/app/…' }
      ]
    },
    {
      key: 'rider',
      nameKey: 'website.riderApp',
      links: [
        { control: 'riderPlayStoreUrl', store: 'google', placeholder: 'https://play.google.com/store/apps/details?id=…' },
        { control: 'riderAppStoreUrl', store: 'apple', placeholder: 'https://apps.apple.com/app/…' }
      ]
    }
  ] as const;

  form = this.fb.group({
    customerAppStoreUrl: ['', Validators.pattern(STORE_URL)],
    customerPlayStoreUrl: ['', Validators.pattern(STORE_URL)],
    riderAppStoreUrl: ['', Validators.pattern(STORE_URL)],
    riderPlayStoreUrl: ['', Validators.pattern(STORE_URL)],
    biographyTitleEn: ['', Validators.maxLength(200)],
    biographyTitleDe: ['', Validators.maxLength(200)],
    biographyTitleRu: ['', Validators.maxLength(200)],
    biographyBodyEn: ['', Validators.maxLength(8000)],
    biographyBodyDe: ['', Validators.maxLength(8000)],
    biographyBodyRu: ['', Validators.maxLength(8000)]
  });

  activeLang: BioLang = 'En';
  images: BioImage[] = [];
  isLoading = true;
  isSaving = false;
  isReadingImages = false;
  errorMessage = '';
  successMessage = '';

  ngOnInit(): void {
    this.client.get().subscribe({
      next: content => {
        this.patch(content);
        this.isLoading = false;
      },
      error: error => {
        this.errorMessage = this.extractError(error) || this.localeService.translate('website.loadFailed');
        this.isLoading = false;
      }
    });
  }

  control(name: string) {
    return this.form.get(name);
  }

  titleControl(lang: BioLang): string {
    return `biographyTitle${lang}`;
  }

  bodyControl(lang: BioLang): string {
    return `biographyBody${lang}`;
  }

  /** A link counts as set when it is a valid store address. */
  isLinked(name: string): boolean {
    const c = this.form.get(name);
    return !!c?.value?.trim() && c.valid;
  }

  wordCount(lang: BioLang): number {
    const body = (this.form.get(this.bodyControl(lang))?.value ?? '').trim();
    return body ? body.split(/\s+/).length : 0;
  }

  /**
   * The "Our story" section as the landing page will draw it in the selected language:
   * an empty language falls back to English, as on the site. Null while the section is hidden.
   */
  get preview(): { title: string; paragraphs: string[]; cover?: string; side?: string; strip: string[] } | null {
    const v = this.form.getRawValue() as Record<string, string | null>;
    const pick = (field: 'Title' | 'Body') =>
      (v[`biography${field}${this.activeLang}`] ?? '').trim() || (v[`biography${field}En`] ?? '').trim();
    const english = (v['biographyBodyEn'] ?? '').trim();
    if (!english) return null;
    const srcs = this.images.map(i => i.src);
    return {
      title: pick('Title'),
      paragraphs: pick('Body').split(/\n\s*\n/).map(p => p.trim()).filter(Boolean),
      cover: srcs[0],
      side: srcs[1],
      strip: srcs.slice(2)
    };
  }

  /** Languages that have text, so the tabs can show which ones are filled in. */
  hasText(lang: BioLang): boolean {
    const v = this.form.getRawValue() as Record<string, string | null>;
    return !!(v[this.titleControl(lang)]?.trim() || v[this.bodyControl(lang)]?.trim());
  }

  async onImagesSelected(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const files = Array.from(input.files ?? []);
    input.value = '';
    if (!files.length) return;

    const room = MAX_IMAGES - this.images.length;
    if (room <= 0) {
      this.errorMessage = this.localeService.translate('website.tooManyImages', { max: MAX_IMAGES });
      return;
    }

    this.errorMessage = '';
    this.isReadingImages = true;
    try {
      for (const file of files.slice(0, room)) {
        if (!file.type.startsWith('image/')) continue;
        this.images = [...this.images, { src: await this.shrink(file) }];
      }
      if (files.length > room) {
        this.errorMessage = this.localeService.translate('website.tooManyImages', { max: MAX_IMAGES });
      }
    } catch {
      this.errorMessage = this.localeService.translate('website.imageReadFailed');
    } finally {
      this.isReadingImages = false;
    }
  }

  removeImage(index: number): void {
    this.images = this.images.filter((_, i) => i !== index);
  }

  moveImage(index: number, delta: number): void {
    const target = index + delta;
    if (target < 0 || target >= this.images.length) return;
    const next = [...this.images];
    [next[index], next[target]] = [next[target], next[index]];
    this.images = next;
  }

  onSubmit(): void {
    if (this.form.invalid || this.isSaving) {
      this.form.markAllAsTouched();
      return;
    }

    const v = this.form.getRawValue();
    const clean = (value: string | null | undefined) => (value ?? '').trim() || null;

    const command = new UpdateSiteContentCommand();
    command.customerAppStoreUrl = clean(v.customerAppStoreUrl);
    command.customerPlayStoreUrl = clean(v.customerPlayStoreUrl);
    command.riderAppStoreUrl = clean(v.riderAppStoreUrl);
    command.riderPlayStoreUrl = clean(v.riderPlayStoreUrl);
    command.biographyTitleEn = clean(v.biographyTitleEn);
    command.biographyTitleDe = clean(v.biographyTitleDe);
    command.biographyTitleRu = clean(v.biographyTitleRu);
    command.biographyBodyEn = clean(v.biographyBodyEn);
    command.biographyBodyDe = clean(v.biographyBodyDe);
    command.biographyBodyRu = clean(v.biographyBodyRu);
    command.biographyImages = this.images.map(i => i.src);

    this.isSaving = true;
    this.errorMessage = '';
    this.successMessage = '';
    this.client.update(command).subscribe({
      next: content => {
        this.patch(content);
        this.successMessage = this.localeService.translate('website.saved');
        this.isSaving = false;
      },
      error: error => {
        this.errorMessage = this.extractError(error) || this.localeService.translate('website.saveFailed');
        this.isSaving = false;
      }
    });
  }

  private patch(content: SiteContentDto): void {
    this.form.patchValue({
      customerAppStoreUrl: content.customerAppStoreUrl ?? '',
      customerPlayStoreUrl: content.customerPlayStoreUrl ?? '',
      riderAppStoreUrl: content.riderAppStoreUrl ?? '',
      riderPlayStoreUrl: content.riderPlayStoreUrl ?? '',
      biographyTitleEn: content.biographyTitleEn ?? '',
      biographyTitleDe: content.biographyTitleDe ?? '',
      biographyTitleRu: content.biographyTitleRu ?? '',
      biographyBodyEn: content.biographyBodyEn ?? '',
      biographyBodyDe: content.biographyBodyDe ?? '',
      biographyBodyRu: content.biographyBodyRu ?? ''
    });
    this.images = (content.biographyImageUrls ?? []).map(src => ({ src }));
    this.form.markAsPristine();
  }

  /** Scales a photo down and re-encodes it as JPEG, so a phone photo is a few hundred KB. */
  private shrink(file: File): Promise<string> {
    return new Promise((resolve, reject) => {
      const url = URL.createObjectURL(file);
      const img = new Image();
      img.onload = () => {
        const scale = Math.min(1, MAX_IMAGE_SIDE / Math.max(img.naturalWidth, img.naturalHeight));
        const canvas = document.createElement('canvas');
        canvas.width = Math.round(img.naturalWidth * scale);
        canvas.height = Math.round(img.naturalHeight * scale);
        const ctx = canvas.getContext('2d');
        if (!ctx) {
          URL.revokeObjectURL(url);
          reject(new Error('no canvas'));
          return;
        }
        ctx.fillStyle = '#fff';
        ctx.fillRect(0, 0, canvas.width, canvas.height);
        ctx.drawImage(img, 0, 0, canvas.width, canvas.height);
        URL.revokeObjectURL(url);
        resolve(canvas.toDataURL('image/jpeg', 0.85));
      };
      img.onerror = () => {
        URL.revokeObjectURL(url);
        reject(new Error('unreadable image'));
      };
      img.src = url;
    });
  }

  private extractError(error: any): string {
    const result = error?.result;
    if (result?.errorMessage) return result.errorMessage;
    if (typeof error?.message === 'string' && !error.message.includes('server side')) return error.message;
    return '';
  }
}
