import { Component, ElementRef, HostListener, OnInit, ViewChild, inject } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  AdminSiteContentClient,
  SiteContentDto,
  UpdateSiteContentCommand
} from '../../core/services/clientAPI';
import { LocaleService } from '../../core/services/locale.service';
import { AuthService } from '../../core/services/auth.service';
import { TranslatePipe } from '../../shared/pipes/translate.pipe';

type BioLang = 'En' | 'De' | 'Ru';
type StoreLinkControl = 'customerPlayStoreUrl' | 'customerAppStoreUrl' | 'riderPlayStoreUrl' | 'riderAppStoreUrl';

/** A biography photo: a saved path, or a new upload as a data URL (sent as base64). */
interface BioImage {
  src: string;
}

const MAX_IMAGES = 6;
/** Uploads are scaled down to this many pixels on the long side before sending. */
const MAX_IMAGE_SIDE = 1800;
const STORE_URL = /^https?:\/\/\S+$/i;

/**
 * Landing page content the admin edits: the "Our story" section, edited in place on a copy of the
 * landing section, and the app store links behind the download buttons.
 */
@Component({
  selector: 'app-website',
  standalone: true,
  imports: [ReactiveFormsModule, NgTemplateOutlet, TranslatePipe],
  templateUrl: './website.component.html',
  styleUrls: ['./website.component.css']
})
export class WebsiteComponent implements OnInit {
  private readonly localeService = inject(LocaleService);
  private readonly auth = inject(AuthService);
  private readonly client = inject(AdminSiteContentClient);
  private readonly fb = inject(FormBuilder);

  @ViewChild('photoInput') private photoInput?: ElementRef<HTMLInputElement>;
  @ViewChild('summary') private summary?: ElementRef<HTMLElement>;

  readonly maxImages = MAX_IMAGES;
  readonly slots = Array.from({ length: MAX_IMAGES }, (_, i) => i);
  readonly bioLangs: { code: BioLang; labelKey: string }[] = [
    { code: 'En', labelKey: 'website.langEn' },
    { code: 'De', labelKey: 'website.langDe' },
    { code: 'Ru', labelKey: 'website.langRu' }
  ];

  readonly apps: {
    key: 'customer' | 'rider';
    nameKey: string;
    roleKey: string;
    links: { control: StoreLinkControl; store: 'google' | 'apple'; labelKey: string; placeholder: string }[];
  }[] = [
    {
      key: 'customer',
      nameKey: 'website.customerApp',
      roleKey: 'website.customerRole',
      links: [
        { control: 'customerPlayStoreUrl', store: 'google', labelKey: 'website.customerPlay', placeholder: 'https://play.google.com/store/apps/details?id=…' },
        { control: 'customerAppStoreUrl', store: 'apple', labelKey: 'website.customerApple', placeholder: 'https://apps.apple.com/app/…' }
      ]
    },
    {
      key: 'rider',
      nameKey: 'website.riderApp',
      roleKey: 'website.riderRole',
      links: [
        { control: 'riderPlayStoreUrl', store: 'google', labelKey: 'website.riderPlay', placeholder: 'https://play.google.com/store/apps/details?id=…' },
        { control: 'riderAppStoreUrl', store: 'apple', labelKey: 'website.riderApple', placeholder: 'https://apps.apple.com/app/…' }
      ]
    }
  ];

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
  imagesChanged = false;
  /** Invalid links found on the last save, listed at the top with links to the fields. */
  invalidLinks: { control: StoreLinkControl; labelKey: string }[] = [];
  errorMessage = '';
  successMessage = '';
  private lastSaved: SiteContentDto | null = null;

  /** True once the saved content has loaded, so the editor never shows empty fields by mistake. */
  get lastSavedLoaded(): boolean {
    return this.lastSaved !== null;
  }

  get canEdit(): boolean {
    return this.auth.hasPermission('Admin.Support.Edit');
  }

  ngOnInit(): void {
    if (!this.canEdit) this.form.disable();
    this.load();
  }

  load(): void {
    this.isLoading = true;
    this.errorMessage = '';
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

  // ---------- state for the template ----------

  hasUnsavedChanges(): boolean {
    return !this.isLoading && (this.form.dirty || this.imagesChanged);
  }

  @HostListener('window:beforeunload', ['$event'])
  onBeforeUnload(event: BeforeUnloadEvent): void {
    if (this.hasUnsavedChanges()) event.preventDefault();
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

  private value(name: string): string {
    return ((this.form.get(name)?.value as string | null) ?? '').trim();
  }

  hasText(lang: BioLang): boolean {
    return !!(this.value(this.titleControl(lang)) || this.value(this.bodyControl(lang)));
  }

  /** The landing page shows the story only when the English text is filled in. */
  get storyLive(): boolean {
    return !!this.value('biographyBodyEn');
  }

  /** Text the selected language falls back to on the site when it is left empty. */
  fallbackOf(field: 'Title' | 'Body'): string {
    return this.activeLang === 'En' ? '' : this.value(`biography${field}En`);
  }

  /** How many of the three story languages have text. */
  get langsWritten(): number {
    return this.bioLangs.filter(l => this.hasText(l.code)).length;
  }

  wordCount(lang: BioLang): number {
    const body = this.value(this.bodyControl(lang));
    return body ? body.split(/\s+/).length : 0;
  }

  isLinked(name: StoreLinkControl): boolean {
    const c = this.form.get(name);
    return !!this.value(name) && !!c?.valid;
  }

  isBad(name: StoreLinkControl): boolean {
    const c = this.form.get(name);
    return !!c?.invalid && !!c?.touched;
  }

  get linkedCount(): number {
    return this.apps.reduce((n, app) => n + app.links.filter(l => this.isLinked(l.control)).length, 0);
  }

  slotRole(index: number): string {
    return index === 0 ? 'website.slotMain' : index === 1 ? 'website.slotCorner' : 'website.slotStrip';
  }

  // ---------- photos ----------

  pickPhotos(): void {
    if (!this.canEdit || this.isReadingImages) return;
    this.photoInput?.nativeElement.click();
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
        this.imagesChanged = true;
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
    this.imagesChanged = true;
  }

  moveImage(index: number, delta: number): void {
    const target = index + delta;
    if (target < 0 || target >= this.images.length) return;
    const next = [...this.images];
    [next[index], next[target]] = [next[target], next[index]];
    this.images = next;
    this.imagesChanged = true;
  }

  // ---------- save ----------

  discard(): void {
    if (this.lastSaved) this.patch(this.lastSaved);
    this.invalidLinks = [];
    this.errorMessage = '';
    this.successMessage = '';
  }

  focusField(control: string, event: Event): void {
    event.preventDefault();
    document.getElementById('ws-' + control)?.focus();
  }

  onSubmit(): void {
    if (this.isSaving || !this.canEdit) return;
    this.successMessage = '';

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.invalidLinks = this.apps
        .flatMap(app => app.links)
        .filter(l => this.form.get(l.control)?.invalid)
        .map(l => ({ control: l.control, labelKey: l.labelKey }));
      setTimeout(() => this.summary?.nativeElement.focus());
      return;
    }
    this.invalidLinks = [];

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
    this.client.update(command).subscribe({
      next: content => {
        this.patch(content);
        this.successMessage = this.localeService.translate('website.saved');
        this.isSaving = false;
      },
      error: error => {
        // The edits stay on screen so they can be saved again.
        this.errorMessage = this.extractError(error) || this.localeService.translate('website.saveFailed');
        this.isSaving = false;
      }
    });
  }

  private patch(content: SiteContentDto): void {
    this.lastSaved = content;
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
    this.imagesChanged = false;
    this.form.markAsPristine();
    this.form.markAsUntouched();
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

