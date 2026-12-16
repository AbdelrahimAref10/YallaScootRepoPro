import { Component, inject } from '@angular/core';
import { LandingTranslatePipe } from '../../pipes/landing-translate.pipe';
import { RevealDirective } from '../../shared/reveal.directive';
import { StoreBadgeComponent } from '../../shared/store-badge.component';
import { LandingSiteContentService } from '../../services/landing-site-content.service';

/**
 * "Get the app", right under the hero: the customer app up front with a phone preview,
 * and the delivery team app beside it. Store links come from the admin's Website page.
 */
@Component({
  selector: 'app-apps',
  standalone: true,
  imports: [LandingTranslatePipe, RevealDirective, StoreBadgeComponent],
  templateUrl: './apps.component.html',
  styleUrl: './apps.component.css'
})
export class AppsComponent {
  readonly site = inject(LandingSiteContentService);

  readonly perks = [
    { key: 'APPS.PERK1', icon: 'M13 2 4 14h7l-1 8 9-12h-7l1-8z' },
    { key: 'APPS.PERK2', icon: 'M3 10h18M5 6h14a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2z' },
    { key: 'APPS.PERK3', icon: 'M12 7v5l3 2M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0z' }
  ];

  readonly previewRides = [
    { file: 'electric-scooter.jpg', key: 'FLEET.V1' },
    { file: 'electric-bike.jpg', key: 'FLEET.V2' },
    { file: 'petrol-scooter.jpg', key: 'FLEET.V3' }
  ];
}
