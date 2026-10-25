import { Routes } from '@angular/router';

/** The public landing page, one URL per language. Also the only routes prerendered (main.server.ts),
 * so this file must not import the dashboard: it is loaded at build time in Node. */
export const landingRoutes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    data: { lang: 'en' },
    loadComponent: () => import('./pages/landing/landing.component').then(m => m.LandingComponent)
  },
  {
    path: 'de',
    data: { lang: 'de' },
    loadComponent: () => import('./pages/landing/landing.component').then(m => m.LandingComponent)
  },
  {
    path: 'ru',
    data: { lang: 'ru' },
    loadComponent: () => import('./pages/landing/landing.component').then(m => m.LandingComponent)
  }
];
