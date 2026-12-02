import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { Router } from '@angular/router';
import {
  AuthStatus,
  BackupArchiveInfo,
  formatBytes
} from '../../core/models/plant.models';
import { I18nService } from '../../core/services/i18n.service';
import { PlantApiService } from '../../core/services/plant-api.service';
import { ThemeService } from '../../core/services/theme.service';

@Component({
  selector: 'ps-backup-admin',
  standalone: true,
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatSnackBarModule
  ],
  template: `
    <section class="ps-page-head">
      <div>
        <h1 class="ps-page-title">{{ i18n.t('backups.title') }}</h1>
        <p class="ps-page-subtitle">
          {{ i18n.t('backups.subtitle') }}
        </p>
      </div>
      <button mat-flat-button color="primary" type="button" [disabled]="busy()" (click)="createBackup()">
        <mat-icon>backup</mat-icon>
        {{ i18n.t('backups.createNow') }}
      </button>
    </section>

    <section class="ps-card ps-admin-section">
      <h2>{{ i18n.t('settings.title') }}</h2>
      <p class="ps-muted">{{ i18n.t('settings.description') }}</p>
      <div class="ps-settings-row">
        <div class="ps-settings-group">
          <span class="ps-settings-label">{{ i18n.t('settings.languageLabel') }}</span>
          <div class="ps-settings-buttons">
            <button
              mat-stroked-button
              [color]="i18n.lang() === 'de' ? 'primary' : undefined"
              type="button"
              [class.ps-settings-btn--active]="i18n.lang() === 'de'"
              (click)="i18n.setLanguage('de')">
              {{ i18n.t('settings.langDe') }}
            </button>
            <button
              mat-stroked-button
              [color]="i18n.lang() === 'en' ? 'primary' : undefined"
              type="button"
              [class.ps-settings-btn--active]="i18n.lang() === 'en'"
              (click)="i18n.setLanguage('en')">
              {{ i18n.t('settings.langEn') }}
            </button>
          </div>
        </div>
        <div class="ps-settings-group">
          <span class="ps-settings-label">{{ i18n.t('settings.themeLabel') }}</span>
          <button mat-stroked-button type="button" (click)="theme.toggle()">
            <mat-icon>{{ theme.mode() === 'light' ? 'dark_mode' : 'light_mode' }}</mat-icon>
            {{ theme.mode() === 'light' ? i18n.t('app.darkMode') : i18n.t('app.lightMode') }}
          </button>
        </div>
      </div>
    </section>

    @if (authStatus(); as auth) {
      <section class="ps-card ps-admin-section">
        <h2>{{ i18n.tx('Sicherheitsmodus', 'Security Mode') }}</h2>
        @if (!auth.isAuthRequired) {
          <p class="ps-security-warn" role="status">
            <mat-icon aria-hidden="true">warning</mat-icon>
            <strong>{{ i18n.tx('Modus LocalTrusted aktiv:', 'LocalTrusted mode active:') }}</strong>
            {{ i18n.tx('Kein Login erforderlich – ausschließlich für vertrauenswürdiges lokales LAN oder Entwicklung nutzen. Für Fernzugriff', 'No login required — use only on trusted local networks or development. For remote access enable') }}
            <code>Sentinel__Security__AuthMode=Required</code>
            {{ i18n.tx('hinter einem HTTPS-Reverse-Proxy aktivieren.', 'behind an HTTPS reverse proxy.') }}
          </p>
        } @else {
          <div class="ps-auth-row">
            <span>
              <strong>{{ i18n.tx('Modus Required aktiv', 'Required mode active') }}</strong> · {{ i18n.tx('Angemeldet als', 'Signed in as') }} <strong>{{ auth.displayName || auth.username }}</strong>
            </span>
            <button mat-stroked-button type="button" [disabled]="busy()" (click)="logout()">
              <mat-icon>logout</mat-icon>
              {{ i18n.tx('Abmelden', 'Sign out') }}
            </button>
          </div>

          <form [formGroup]="pwForm" (ngSubmit)="changePassword()" class="ps-pw-form">
            <mat-form-field appearance="outline">
              <mat-label>{{ i18n.tx('Aktuelles Passwort', 'Current password') }}</mat-label>
              <input matInput type="password" formControlName="currentPassword" autocomplete="current-password" required />
            </mat-form-field>
            <mat-form-field appearance="outline">
              <mat-label>{{ i18n.tx('Neues Passwort (mind. 10 Zeichen)', 'New password (min. 10 chars)') }}</mat-label>
              <input matInput type="password" formControlName="newPassword" autocomplete="new-password" required />
            </mat-form-field>
            <button mat-stroked-button color="primary" type="submit" [disabled]="busy() || pwForm.invalid">
              {{ i18n.tx('Passwort ändern', 'Change password') }}
            </button>
          </form>
        }
      </section>
    }

    <div class="ps-admin-grid">
      <section class="ps-card ps-admin-section">
        <h2>{{ i18n.tx('Lokale Komplettbackups', 'Local Full Backups') }} ({{ backups().length }})</h2>
        @if (backups().length === 0) {
          <p class="ps-muted">{{ i18n.tx('Noch keine Backup-Archive vorhanden.', 'No backup archives available yet.') }}</p>
        } @else {
          <ul class="ps-backup-list">
            @for (b of backups(); track b.fileName) {
              <li class="ps-backup-item">
                <div>
                  <strong>{{ b.fileName }}</strong>
                  <div class="ps-muted">
                    {{ b.createdAtUtc | date:'dd.MM.yyyy, HH:mm' }} · {{ formatBytes(b.sizeBytes) }}
                    @if (b.photoCount !== null) {
                      · {{ b.photoCount }} {{ i18n.tx('Originalfotos', 'original photos') }}
                    }
                  </div>
                </div>
                <div class="ps-backup-actions">
                  <a mat-stroked-button [href]="b.downloadUrl" download>{{ i18n.tx('Herunterladen', 'Download') }}</a>
                  <button mat-button type="button" [disabled]="busy()" (click)="deleteBackup(b)">{{ i18n.tx('Löschen', 'Delete') }}</button>
                </div>
              </li>
            }
          </ul>
        }
      </section>

      <section class="ps-card ps-admin-section">
        <h2>{{ i18n.tx('Wiederherstellung (Restore)', 'Restore from Backup') }}</h2>
        <p class="ps-muted">
          {{ i18n.tx('Lädt ein versioniertes Sentinel-ZIP-Archiv hoch, prüft vorab alle SHA-256-Prüfsummen im Manifest sowie die SQLite-Integrität und stellt Datenbank und Originalfotos gemeinsam wieder her.', 'Uploads a versioned Sentinel ZIP archive, verifies all SHA-256 manifest checksums and SQLite integrity upfront, and restores the database and original photos together.') }}
        </p>

        <input
          #restoreInput
          type="file"
          accept=".zip,application/zip"
          class="ps-visually-hidden"
          (change)="onRestoreFileSelected($event)" />
        <button mat-stroked-button color="primary" type="button" [disabled]="busy()" (click)="restoreInput.click()">
          <mat-icon>restore</mat-icon>
          {{ i18n.tx('Backup-Archiv (.zip) wiederherstellen', 'Restore backup archive (.zip)') }}
        </button>

        <hr class="ps-divider" />

        <h2>{{ i18n.tx('Pflegehistorie exportieren', 'Export Care History') }}</h2>
        <p class="ps-muted">
          {{ i18n.tx('Eigenständiger Export aller Pflanzen und Pflegeereignisse (inkl. Topf/Moosstab-Ziel) ohne Passwort-Hashes oder Geheimnisse.', 'Standalone export of all plants and care events (including pot/moss pole target) without password hashes or secrets.') }}
        </p>
        <div class="ps-export-actions">
          <a mat-stroked-button href="/api/v1/exports/care-history?format=csv" download>
            <mat-icon>table_view</mat-icon>
            {{ i18n.tx('CSV herunterladen', 'Download CSV') }}
          </a>
          <a mat-stroked-button href="/api/v1/exports/care-history?format=json" target="_blank" rel="noopener noreferrer">
            <mat-icon>data_object</mat-icon>
            {{ i18n.tx('JSON exportieren', 'Export JSON') }}
          </a>
        </div>
      </section>
    </div>
  `,
  styles: [`
    .ps-page-head {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: flex-start;
      gap: 1rem;
      margin-bottom: 1rem;
    }

    .ps-page-title {
      margin: 0;
      font-size: 1.6rem;
    }

    .ps-page-subtitle {
      margin: 0.25rem 0 0;
      color: var(--ps-text-muted);
      max-width: 68ch;
    }

    .ps-admin-section {
      padding: 1.15rem;
      margin-bottom: 1rem;

      h2 {
        margin: 0 0 0.75rem;
        font-size: 1.1rem;
      }
    }

    .ps-admin-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(310px, 100%), 1fr));
      gap: 1rem;
    }

    .ps-security-warn {
      margin: 0;
      padding: 0.75rem 0.9rem;
      border-radius: var(--ps-radius-sm);
      background: var(--ps-surface-subtle);
      display: flex;
      align-items: flex-start;
      gap: 0.5rem;
      font-size: 0.9rem;
    }

    .ps-auth-row {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: center;
      gap: 0.75rem;
      margin-bottom: 0.85rem;
    }

    .ps-pw-form {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.65rem;
    }

    .ps-backup-list {
      list-style: none;
      margin: 0;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 0.65rem;
    }

    .ps-backup-item {
      padding: 0.7rem 0.85rem;
      border: 1px solid var(--ps-border);
      border-radius: var(--ps-radius-sm);
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: center;
      gap: 0.5rem;
    }

    .ps-backup-actions,
    .ps-export-actions {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
    }

    .ps-muted {
      color: var(--ps-text-muted);
      font-size: 0.88rem;
    }

    .ps-divider {
      border: 0;
      border-top: 1px solid var(--ps-border);
      margin: 1.25rem 0;
    }

    .ps-settings-row {
      display: flex;
      flex-wrap: wrap;
      gap: 1rem 2rem;
      margin-top: 0.75rem;
    }

    .ps-settings-group {
      display: flex;
      flex-direction: column;
      gap: 0.45rem;
    }

    .ps-settings-label {
      font-size: 0.8rem;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.04em;
      color: var(--ps-text-muted);
    }

    .ps-settings-buttons {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
    }

    .ps-settings-btn--active {
      background: var(--ps-nav-active-bg);
      border-color: var(--ps-brand);
      color: var(--ps-brand);
      font-weight: 600;
    }

    .ps-visually-hidden {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip: rect(0 0 0 0);
    }
  `]
})
export class BackupAdminComponent implements OnInit {
  private readonly api = inject(PlantApiService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  readonly i18n = inject(I18nService);
  readonly theme = inject(ThemeService);

  readonly backups = signal<BackupArchiveInfo[]>([]);
  readonly authStatus = signal<AuthStatus | null>(null);
  readonly busy = signal<boolean>(false);

  readonly formatBytes = formatBytes;

  readonly pwForm = this.fb.nonNullable.group({
    currentPassword: ['', Validators.required],
    newPassword: ['', [Validators.required, Validators.minLength(10)]]
  });

  ngOnInit(): void {
    this.loadAll();
  }

  loadAll(): void {
    this.api.getAuthStatus().subscribe({
      next: (s) => this.authStatus.set(s),
      error: () => {
        // Non-blocking
      }
    });

    this.api.listBackups().subscribe({
      next: (list) => this.backups.set(list),
      error: () => {
        this.snackBar.open('Backup-Liste konnte nicht geladen werden.', 'OK', { duration: 4000 });
      }
    });
  }

  createBackup(): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api.createBackup().subscribe({
      next: (created) => {
        this.busy.set(false);
        this.snackBar.open(`Backup erstellt: ${created.fileName}`, 'OK', { duration: 3500 });
        this.loadAll();
      },
      error: (err) => {
        this.busy.set(false);
        this.snackBar.open(err?.error?.detail ?? 'Backup fehlgeschlagen.', 'OK', { duration: 4500 });
      }
    });
  }

  deleteBackup(item: BackupArchiveInfo): void {
    if (this.busy() || !globalThis.confirm(`Backup „${item.fileName}“ dauerhaft löschen?`)) {
      return;
    }

    this.busy.set(true);
    this.api.deleteBackup(item.fileName).subscribe({
      next: () => {
        this.busy.set(false);
        this.snackBar.open('Backup gelöscht.', 'OK', { duration: 3000 });
        this.loadAll();
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Löschen fehlgeschlagen.', 'OK', { duration: 4000 });
      }
    });
  }

  onRestoreFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || this.busy()) {
      return;
    }

    if (!globalThis.confirm('Alle aktuellen Daten und Originalfotos werden durch dieses Backup ersetzt. Fortfahren?')) {
      return;
    }

    this.busy.set(true);
    this.api.restoreBackup(file).subscribe({
      next: (res) => {
        this.busy.set(false);
        this.snackBar.open(
          `Wiederherstellung erfolgreich (${res.verifiedFileCount} Dateien geprüft, ${res.restoredPhotoCount} Fotos).`,
          'OK',
          { duration: 5000 }
        );
        this.loadAll();
      },
      error: (err) => {
        this.busy.set(false);
        this.snackBar.open(err?.error?.detail ?? 'Wiederherstellung fehlgeschlagen.', 'OK', { duration: 5000 });
      }
    });
  }

  changePassword(): void {
    if (this.pwForm.invalid || this.busy()) {
      return;
    }

    const v = this.pwForm.getRawValue();
    this.busy.set(true);
    this.api.changePassword(v.currentPassword, v.newPassword).subscribe({
      next: () => {
        this.busy.set(false);
        this.pwForm.reset();
        this.snackBar.open('Passwort wurde geändert.', 'OK', { duration: 3500 });
      },
      error: (err) => {
        this.busy.set(false);
        this.snackBar.open(err?.error?.detail ?? 'Passwortänderung fehlgeschlagen.', 'OK', { duration: 4500 });
      }
    });
  }

  logout(): void {
    this.busy.set(true);
    this.api.logout().subscribe({
      next: () => {
        this.busy.set(false);
        void this.router.navigate(['/login']);
      },
      error: () => {
        this.busy.set(false);
      }
    });
  }
}
