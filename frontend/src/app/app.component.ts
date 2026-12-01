import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { ThemeService } from './core/services/theme.service';

@Component({
  selector: 'ps-root',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive, MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <header class="ps-header">
      <div class="ps-header__inner">
        <a routerLink="/" class="ps-brand" aria-label="Persephone's Sentinel Startseite">
          <img src="favicon.svg" alt="" class="ps-brand__logo" width="32" height="32" />
          <div>
            <span class="ps-brand__title">Persephone's Sentinel</span>
            <span class="ps-brand__sub">Pflanzenpflege · V1.0</span>
          </div>
        </a>

        <nav class="ps-nav" aria-label="Hauptnavigation">
          <a
            mat-button
            routerLink="/"
            routerLinkActive="ps-nav__link--active"
            [routerLinkActiveOptions]="{ exact: true }">
            Pflanzen
          </a>
          <a mat-button routerLink="/species" routerLinkActive="ps-nav__link--active">
            Artprofile
          </a>
          <a mat-button routerLink="/containers" routerLinkActive="ps-nav__link--active">
            Gefäße
          </a>
          <a mat-button routerLink="/fertilizers" routerLinkActive="ps-nav__link--active">
            Dünger
          </a>
          <a mat-button routerLink="/sensors" routerLinkActive="ps-nav__link--active">
            Sensoren
          </a>
          <a mat-button routerLink="/tasks" routerLinkActive="ps-nav__link--active">
            Aufgaben
          </a>
          <a mat-button routerLink="/backups" routerLinkActive="ps-nav__link--active">
            Backup
          </a>
        </nav>

        <div class="ps-header__actions">
          @if (!isOnline()) {
            <span class="ps-offline-pill" role="status">
              <mat-icon aria-hidden="true">cloud_off</mat-icon>
              Offline
            </span>
          }

          <button
            mat-icon-button
            type="button"
            (click)="theme.toggle()"
            [attr.aria-label]="theme.mode() === 'light' ? 'In den dunklen Modus wechseln' : 'In den hellen Modus wechseln'"
            [matTooltip]="theme.mode() === 'light' ? 'Dunkler Modus' : 'Heller Modus'">
            <mat-icon>{{ theme.mode() === 'light' ? 'dark_mode' : 'light_mode' }}</mat-icon>
          </button>
        </div>
      </div>
    </header>

    <main class="ps-container">
      <router-outlet />
    </main>
  `,
  styles: [`
    .ps-header {
      position: sticky;
      top: 0;
      z-index: 20;
      background: var(--ps-surface);
      border-bottom: 1px solid var(--ps-border);
    }

    .ps-header__inner {
      max-width: 1120px;
      margin: 0 auto;
      padding: 0.65rem 1rem;
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem 1rem;
    }

    .ps-brand {
      display: flex;
      align-items: center;
      gap: 0.7rem;
      text-decoration: none;
    }

    .ps-brand__logo {
      border-radius: 8px;
      flex-shrink: 0;
    }

    .ps-brand__title {
      display: block;
      font-weight: 700;
      font-size: 1.05rem;
      letter-spacing: -0.01em;
      color: var(--ps-brand);
    }

    .ps-brand__sub {
      display: block;
      font-size: 0.75rem;
      color: var(--ps-text-muted);
    }

    .ps-nav {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.25rem;
    }

    .ps-nav__link--active {
      background: var(--ps-surface-subtle);
      color: var(--ps-brand);
      font-weight: 600;
    }

    .ps-header__actions {
      display: flex;
      align-items: center;
      gap: 0.5rem;
    }

    .ps-offline-pill {
      display: inline-flex;
      align-items: center;
      gap: 0.3rem;
      font-size: 0.8rem;
      font-weight: 600;
      padding: 0.25rem 0.65rem;
      border-radius: 999px;
      background: var(--ps-danger-bg);
      color: var(--ps-danger-fg);

      mat-icon {
        font-size: 16px;
        width: 16px;
        height: 16px;
      }
    }
  `]
})
export class AppComponent implements OnInit, OnDestroy {
  readonly theme = inject(ThemeService);
  readonly isOnline = signal<boolean>(typeof navigator !== 'undefined' ? navigator.onLine : true);

  private readonly onOnline = () => this.isOnline.set(true);
  private readonly onOffline = () => this.isOnline.set(false);

  ngOnInit(): void {
    if (typeof window !== 'undefined') {
      window.addEventListener('online', this.onOnline);
      window.addEventListener('offline', this.onOffline);
    }
  }

  ngOnDestroy(): void {
    if (typeof window !== 'undefined') {
      window.removeEventListener('online', this.onOnline);
      window.removeEventListener('offline', this.onOffline);
    }
  }
}
