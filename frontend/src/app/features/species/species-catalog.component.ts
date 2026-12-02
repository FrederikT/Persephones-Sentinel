import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import {
  ImportSpeciesProfileItem,
  SpeciesProfile,
  formatMoisturePreferenceLabel,
  formatSubstrateLabel
} from '../../core/models/plant.models';
import { I18nService } from '../../core/services/i18n.service';
import { PlantApiService } from '../../core/services/plant-api.service';

@Component({
  selector: 'ps-species-catalog',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSnackBarModule
  ],
  template: `
    <section class="ps-page-head">
      <div>
        <h1 class="ps-page-title">{{ i18n.t('species.title') }}</h1>
        <p class="ps-page-subtitle">
          {{ i18n.t('species.subtitle') }}
        </p>
      </div>
      <button mat-stroked-button type="button" (click)="showImport.set(!showImport())">
        <mat-icon>upload</mat-icon>
        {{ showImport() ? i18n.tx('Import schließen', 'Close import') : i18n.tx('JSON importieren', 'Import JSON') }}
      </button>
    </section>

    @if (showImport()) {
      <section class="ps-card ps-import-box">
        <h2>{{ i18n.tx('Artprofile per JSON importieren', 'Import species profiles via JSON') }}</h2>
        <p class="ps-import-box__hint">
          {{ i18n.tx('Gib ein JSON-Array mit Artprofilen ein (Mindestfeld:', 'Enter a JSON array of species profiles (minimum field:') }} <code>botanicalName</code>). {{ i18n.tx('Bestehende Profile mit gleichem botanischem Namen werden aktualisiert, pflanzenspezifische Überschreibungen bleiben unberührt.', 'Existing profiles with the same botanical name are updated while plant-specific overrides stay protected.') }}
        </p>
        <mat-form-field appearance="outline" class="ps-full-width">
          <mat-label>JSON-Array</mat-label>
          <textarea matInput rows="6" [ngModel]="importJson()" (ngModelChange)="importJson.set($event)"></textarea>
        </mat-form-field>
        <div class="ps-import-box__actions">
          <button mat-flat-button color="primary" type="button" [disabled]="importing()" (click)="runImport()">
            {{ importing() ? i18n.tx('Import läuft…', 'Importing…') : i18n.tx('Import ausführen', 'Run import') }}
          </button>
        </div>
      </section>
    }

    <section class="ps-card ps-search-box">
      <mat-form-field appearance="outline" class="ps-full-width">
        <mat-label>{{ i18n.tx('Art suchen (deutsch oder botanisch)', 'Search species (common or botanical name)') }}</mat-label>
        <input
          matInput
          [ngModel]="query()"
          (ngModelChange)="onQueryChange($event)"
          [placeholder]="i18n.tx('z. B. Fensterblatt, Orchidee, Monstera, Phalaenopsis', 'e.g. Monstera, Phalaenopsis, Calathea')" />
        <mat-icon matSuffix aria-hidden="true">search</mat-icon>
      </mat-form-field>
    </section>

    @if (errorMessage()) {
      <div class="ps-error-banner" role="alert">
        <span>{{ errorMessage() }}</span>
        <button mat-stroked-button type="button" (click)="reload()">{{ i18n.tx('Erneut versuchen', 'Try again') }}</button>
      </div>
    }

    @if (loading()) {
      <div class="ps-state-box">
        <mat-spinner diameter="36" />
        <p>{{ i18n.tx('Artprofile werden geladen…', 'Loading species profiles…') }}</p>
      </div>
    } @else if (!errorMessage() && profiles().length === 0) {
      <div class="ps-card ps-state-box">
        <p>
          @if (query().trim()) {
            {{ i18n.tx('Keine passenden Artprofile für', 'No matching species profiles found for') }} „{{ query() }}“.
          } @else {
            {{ i18n.tx('Noch keine Artprofile vorhanden.', 'No species profiles available yet.') }}
          }
        </p>
      </div>
    } @else if (profiles().length > 0) {
      <div class="ps-species-grid">
        @for (profile of profiles(); track profile.id) {
          <article class="ps-card ps-species-card">
            <div class="ps-species-card__head">
              <div>
                <h2>{{ profile.commonNameDe || profile.botanicalName }}</h2>
                @if (profile.commonNameDe) {
                  <p class="ps-species-card__botanical">{{ profile.botanicalName }}</p>
                }
              </div>
              <span class="ps-badge ps-badge--unknown">{{ profile.dataSource }}</span>
            </div>

            <dl class="ps-species-meta">
              <div>
                <dt>{{ i18n.tx('Feuchtigkeitspräferenz', 'Moisture preference') }}</dt>
                <dd>{{ i18n.formatMoisturePreference(profile.moisturePreference) }}</dd>
              </div>
              <div>
                <dt>{{ i18n.tx('Prüfintervall / Substrat', 'Check interval / Substrate') }}</dt>
                <dd>
                  {{ profile.recommendedCheckIntervalDays ? (i18n.isEnglish() ? 'approx. every ' + profile.recommendedCheckIntervalDays + ' days' : 'ca. alle ' + profile.recommendedCheckIntervalDays + ' Tage') : i18n.tx('Unbekannt', 'Unknown') }}
                  · {{ i18n.formatSubstrate(profile.preferredSubstrateType) }}
                </dd>
              </div>
              @if (profile.recommendedCheckMethod) {
                <div>
                  <dt>{{ i18n.tx('Kontrollmethode', 'Check method') }}</dt>
                  <dd>{{ profile.recommendedCheckMethod }}</dd>
                </div>
              }
              @if (profile.fertilizingGuidance) {
                <div>
                  <dt>{{ i18n.tx('Düngehinweis', 'Fertilizing guidance') }}</dt>
                  <dd>{{ profile.fertilizingGuidance }}</dd>
                </div>
              }
              @if (profile.seasonalGrowthNotes) {
                <div>
                  <dt>{{ i18n.tx('Saison & Wachstum', 'Season & growth') }}</dt>
                  <dd>{{ profile.seasonalGrowthNotes }}</dd>
                </div>
              }
              @if (profile.uncertaintyNotes) {
                <div>
                  <dt>{{ i18n.tx('Unsicherheit / Grenzen', 'Uncertainty / Limits') }}</dt>
                  <dd>{{ profile.uncertaintyNotes }}</dd>
                </div>
              }
            </dl>

            @if (profile.sourceUpdatedAtUtc) {
              <p class="ps-species-card__date">
                {{ i18n.tx('Stand der Quelle:', 'Source updated:') }} {{ profile.sourceUpdatedAtUtc | date:'dd.MM.yyyy' }}
              </p>
            }
          </article>
        }
      </div>
    }
  `,
  styles: [`
    .ps-page-head {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: flex-start;
      gap: 1rem;
      margin-bottom: 1.2rem;
    }

    .ps-page-title {
      margin: 0;
      font-size: 1.65rem;
      font-weight: 700;
    }

    .ps-page-subtitle {
      margin: 0.25rem 0 0;
      color: var(--ps-text-muted);
      max-width: 68ch;
    }

    .ps-import-box,
    .ps-search-box {
      padding: 1rem 1rem 0.4rem;
      margin-bottom: 1rem;

      h2 {
        margin: 0 0 0.35rem;
        font-size: 1.1rem;
      }
    }

    .ps-import-box__hint {
      margin: 0 0 0.75rem;
      font-size: 0.875rem;
      color: var(--ps-text-muted);
    }

    .ps-import-box__actions {
      padding-bottom: 0.65rem;
    }

    .ps-full-width {
      width: 100%;
    }

    .ps-state-box {
      padding: 2rem 1.25rem;
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.5rem;
      color: var(--ps-text-muted);
    }

    .ps-species-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(320px, 100%), 1fr));
      gap: 1rem;
    }

    .ps-species-card {
      padding: 1.1rem;
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }

    .ps-species-card__head {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      gap: 0.5rem;

      h2 {
        margin: 0;
        font-size: 1.1rem;
        color: var(--ps-brand);
      }
    }

    .ps-species-card__botanical {
      margin: 0.1rem 0 0;
      font-style: italic;
      font-size: 0.875rem;
      color: var(--ps-text-muted);
    }

    .ps-species-meta {
      margin: 0;
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      font-size: 0.875rem;

      dt {
        font-size: 0.75rem;
        text-transform: uppercase;
        letter-spacing: 0.04em;
        color: var(--ps-text-muted);
      }

      dd {
        margin: 0.1rem 0 0;
      }
    }

    .ps-species-card__date {
      margin: auto 0 0;
      padding-top: 0.5rem;
      border-top: 1px solid var(--ps-border);
      font-size: 0.78rem;
      color: var(--ps-text-muted);
    }
  `]
})
export class SpeciesCatalogComponent implements OnInit {
  private readonly api = inject(PlantApiService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);
  readonly i18n = inject(I18nService);
  private readonly searchTrigger$ = new Subject<string>();

  readonly profiles = signal<SpeciesProfile[]>([]);
  readonly query = signal<string>('');
  readonly loading = signal<boolean>(true);
  readonly errorMessage = signal<string | null>(null);
  readonly showImport = signal<boolean>(false);
  readonly importing = signal<boolean>(false);
  readonly importJson = signal<string>(
    JSON.stringify(
      [
        {
          botanicalName: 'Calathea orbifolia',
          commonNameDe: 'Korbmarante',
          moisturePreference: 'ConsistentlyMoist',
          recommendedCheckIntervalDays: 4,
          recommendedCheckMethod: 'Substratoberfläche regelmäßig auf leichte Restfeuchte prüfen.',
          preferredSubstrateType: 'AroidMix',
          fertilizingGuidance: 'In der Wachstumsphase schwach dosiert düngen.',
          dataSource: 'external-import',
          uncertaintyNotes: 'Empfindlich gegenüber kalkhaltigem Wasser.'
        }
      ],
      null,
      2
    )
  );

  readonly formatMoisturePreference = formatMoisturePreferenceLabel;
  readonly formatSubstrate = formatSubstrateLabel;

  ngOnInit(): void {
    this.searchTrigger$
      .pipe(
        debounceTime(200),
        switchMap((term) => {
          this.loading.set(true);
          this.errorMessage.set(null);
          return this.api.searchSpeciesProfiles(term).pipe(
            catchError(() => {
              this.errorMessage.set('Artprofile konnten nicht geladen werden. Läuft das Backend?');
              this.loading.set(false);
              return of(null);
            })
          );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((profiles) => {
        if (profiles !== null) {
          this.profiles.set(profiles);
          this.loading.set(false);
        }
      });

    this.reload();
  }

  onQueryChange(value: string): void {
    this.query.set(value);
    this.searchTrigger$.next(value);
  }

  reload(): void {
    this.searchTrigger$.next(this.query());
  }

  runImport(): void {
    if (this.importing()) {
      return;
    }

    let parsed: ImportSpeciesProfileItem[];
    try {
      const raw = JSON.parse(this.importJson());
      if (
        !Array.isArray(raw) ||
        raw.length === 0 ||
        raw.some((item) => !item || typeof item !== 'object' || typeof item.botanicalName !== 'string' || !item.botanicalName.trim())
      ) {
        throw new Error('Invalid');
      }
      parsed = raw;
    } catch {
      this.snackBar.open(
        'Ungültiges JSON-Format. Erwartet wird ein Array von Objekten mit nicht-leerem Feld "botanicalName".',
        'OK',
        { duration: 5000 }
      );
      return;
    }

    this.importing.set(true);
    this.api.importSpeciesProfiles(parsed).subscribe({
      next: (res) => {
        this.importing.set(false);
        this.snackBar.open(
          `Import abgeschlossen: ${res.createdCount} neu, ${res.updatedCount} aktualisiert.`,
          'OK',
          { duration: 4000 }
        );
        this.showImport.set(false);
        this.reload();
      },
      error: (err) => {
        this.importing.set(false);
        const detail = err?.error?.detail ?? 'Import fehlgeschlagen.';
        this.snackBar.open(detail, 'OK', { duration: 4500 });
      }
    });
  }
}
