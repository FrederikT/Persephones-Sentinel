import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { environment } from '../environments/environment';
import { resetDemoState } from './core/demo/demo-backend.interceptor';
import { ThemeService } from './core/services/theme.service';

@Component({
  selector: 'ps-root',
  standalone: true,
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatTooltipModule
  ],
  template: `
    <header class="ps-header">
      <div class="ps-header__inner">
        <a routerLink="/" class="ps-brand" aria-label="Persephone's Sentinel Startseite">
          <img src="logo.png" alt="Persephone's Sentinel Logo" class="ps-brand__logo" width="40" height="40" />
          <div class="ps-brand__text">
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
          <a mat-button routerLink="/tasks" routerLinkActive="ps-nav__link--active">
            Aufgaben
          </a>
          <a mat-button routerLink="/sensors" routerLinkActive="ps-nav__link--active">
            Sensoren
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
          <a mat-button routerLink="/backups" routerLinkActive="ps-nav__link--active">
            Backup
          </a>
        </nav>

        <div class="ps-header__actions">
          @if (!isOnline()) {
            <span class="ps-offline-pill" role="status">
              <mat-icon aria-hidden="true">cloud_off</mat-icon>
              <span>Offline</span>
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

    @if (isDemoMode) {
      <aside class="ps-demo-bar" role="status" aria-label="Demo-Modus-Hinweis">
        <div class="ps-demo-bar__inner">
          <span class="ps-demo-bar__text">
            <mat-icon aria-hidden="true">science</mat-icon>
            <strong>Demo-Modus:</strong> Synthetische Beispieldaten lokal im Browser (ohne Server).
          </span>
          <button mat-stroked-button type="button" (click)="resetDemo()">
            Demo zurücksetzen
          </button>
        </div>
      </aside>
    }

    <main class="ps-container">
      <router-outlet />
    </main>

    <nav class="ps-bottom-nav" aria-label="Mobile Navigation">
      <a
        routerLink="/"
        routerLinkActive="ps-bottom-nav__item--active"
        [routerLinkActiveOptions]="{ exact: true }"
        class="ps-bottom-nav__item">
        <mat-icon aria-hidden="true">yard</mat-icon>
        <span>Pflanzen</span>
      </a>
      <a
        routerLink="/tasks"
        routerLinkActive="ps-bottom-nav__item--active"
        class="ps-bottom-nav__item">
        <mat-icon aria-hidden="true">checklist</mat-icon>
        <span>Aufgaben</span>
      </a>
      <a
        routerLink="/sensors"
        routerLinkActive="ps-bottom-nav__item--active"
        class="ps-bottom-nav__item">
        <mat-icon aria-hidden="true">sensors</mat-icon>
        <span>Sensoren</span>
      </a>
      <a
        routerLink="/species"
        routerLinkActive="ps-bottom-nav__item--active"
        class="ps-bottom-nav__item">
        <mat-icon aria-hidden="true">menu_book</mat-icon>
        <span>Arten</span>
      </a>
      <button
        type="button"
        class="ps-bottom-nav__item"
        [matMenuTriggerFor]="mobileMoreMenu"
        aria-label="Weitere Bereiche öffnen">
        <mat-icon aria-hidden="true">more_horiz</mat-icon>
        <span>Mehr</span>
      </button>
    </nav>

    <mat-menu #mobileMoreMenu="matMenu" yPosition="above">
      <a mat-menu-item routerLink="/containers">
        <mat-icon>inventory_2</mat-icon>
        <span>Gefäße</span>
      </a>
      <a mat-menu-item routerLink="/fertilizers">
        <mat-icon>science</mat-icon>
        <span>Dünger</span>
      </a>
      <a mat-menu-item routerLink="/backups">
        <mat-icon>backup</mat-icon>
        <span>Backup & Sicherheit</span>
      </a>
    </mat-menu>
  `,
  styles: [`
    .ps-header {
      position: sticky;
      top: 0;
      z-index: 20;
      background: var(--ps-header-bg);
      border-bottom: 1px solid var(--ps-border);
      backdrop-filter: blur(8px);
      padding-top: env(safe-area-inset-top);
    }

    .ps-header__inner {
      max-width: 1120px;
      margin: 0 auto;
      padding: 0.55rem 1rem;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
    }

    .ps-brand {
      display: flex;
      align-items: center;
      gap: 0.65rem;
      text-decoration: none;
      min-width: 0;
    }

    .ps-brand__logo {
      border-radius: 50%;
      flex-shrink: 0;
      object-fit: contain;
      display: block;
    }

    .ps-brand__text {
      min-width: 0;
    }

    .ps-brand__title {
      display: block;
      font-weight: 700;
      font-size: 1.02rem;
      letter-spacing: -0.01em;
      color: var(--ps-brand);
      white-space: nowrap;
      overflow: hidden;
      text-overflow: ellipsis;
    }

    .ps-brand__sub {
      display: block;
      font-size: 0.72rem;
      color: var(--ps-text-muted);
    }

    .ps-nav {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: center;
      gap: 0.2rem;
    }

    .ps-nav__link--active {
      background: var(--ps-nav-active-bg);
      color: var(--ps-brand);
      font-weight: 600;
    }

    .ps-header__actions {
      display: flex;
      align-items: center;
      gap: 0.35rem;
      flex-shrink: 0;
    }

    .ps-offline-pill {
      display: inline-flex;
      align-items: center;
      gap: 0.3rem;
      font-size: 0.78rem;
      font-weight: 600;
      padding: 0.2rem 0.55rem;
      border-radius: 999px;
      background: var(--ps-danger-bg);
      color: var(--ps-danger-fg);

      mat-icon {
        font-size: 15px;
        width: 15px;
        height: 15px;
      }
    }

    .ps-demo-bar {
      background: var(--ps-surface-subtle);
      border-bottom: 1px solid var(--ps-border);
      font-size: 0.84rem;
      color: var(--ps-text);
    }

    .ps-demo-bar__inner {
      max-width: 1120px;
      margin: 0 auto;
      padding: 0.45rem 1rem;
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem 0.75rem;
    }

    .ps-demo-bar__text {
      display: inline-flex;
      align-items: center;
      gap: 0.4rem;
      flex-wrap: wrap;

      mat-icon {
        font-size: 18px;
        width: 18px;
        height: 18px;
        color: var(--ps-accent);
      }
    }

    .ps-bottom-nav {
      display: none;
    }

    @media (max-width: 899px) {
      .ps-nav {
        display: none;
      }

      .ps-header__inner {
        padding: 0.5rem 0.85rem;
      }

      .ps-brand__logo {
        width: 36px;
        height: 36px;
      }

      .ps-brand__title {
        font-size: 0.98rem;
      }

      .ps-demo-bar__inner {
        padding: 0.5rem 0.85rem;
      }

      .ps-bottom-nav {
        position: fixed;
        left: 0;
        right: 0;
        bottom: 0;
        z-index: 30;
        display: grid;
        grid-template-columns: repeat(5, 1fr);
        background: var(--ps-header-bg);
        border-top: 1px solid var(--ps-border);
        box-shadow: 0 -2px 12px rgba(18, 34, 24, 0.09);
        padding: 0.35rem 0.25rem calc(0.35rem + env(safe-area-inset-bottom));
      }

      .ps-bottom-nav__item {
        appearance: none;
        border: none;
        background: transparent;
        color: var(--ps-text-muted);
        text-decoration: none;
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        gap: 0.15rem;
        padding: 0.35rem 0.15rem;
        border-radius: var(--ps-radius-sm);
        font-family: inherit;
        font-size: 0.68rem;
        font-weight: 600;
        cursor: pointer;
        min-height: 48px;
        -webkit-tap-highlight-color: transparent;

        mat-icon {
          font-size: 22px;
          width: 22px;
          height: 22px;
        }
      }

      .ps-bottom-nav__item--active {
        color: var(--ps-brand);
        background: var(--ps-nav-active-bg);
      }
    }
  `]
})
export class AppComponent implements OnInit, OnDestroy {
  readonly theme = inject(ThemeService);
  readonly isDemoMode = environment.demoMode;
  readonly isOnline = signal<boolean>(typeof navigator !== 'undefined' ? navigator.onLine : true);

  resetDemo(): void {
    resetDemoState();
    if (typeof window !== 'undefined') {
      window.location.reload();
    }
  }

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
