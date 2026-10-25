import { Component, inject } from '@angular/core';
import { Meta, bootstrapApplication } from '@angular/platform-browser';
import { provideServerRendering } from '@angular/platform-server';
import { RouterOutlet, provideRouter } from '@angular/router';
import { landingRoutes } from './app/landing.routes';

/**
 * Build-time prerendering of the landing pages (/, /de, /ru) only, so search engines and
 * link previews get the full text without running JavaScript. It bootstraps a bare shell
 * instead of AppComponent: the splash, sounds, theme and dashboard locale are browser-only.
 * The browser app then boots as usual and renders over this HTML (no hydration).
 */
@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterOutlet],
  template: '<router-outlet />'
})
class PrerenderShellComponent {}

/**
 * Prerendering "/" overwrites index.html with the English landing, so the empty page every
 * other client route (/login, /main/..., /merchant/...) is served from is prerendered
 * separately as app-shell/index.html (see the server's fallback and web.config).
 */
@Component({
  standalone: true,
  template: ''
})
class AppShellPageComponent {
  constructor() {
    inject(Meta).updateTag({ name: 'robots', content: 'noindex, nofollow' });
  }
}

const bootstrap = () =>
  bootstrapApplication(PrerenderShellComponent, {
    providers: [
      provideServerRendering(),
      provideRouter([...landingRoutes, { path: 'app-shell', component: AppShellPageComponent }])
    ]
  });

export default bootstrap;
