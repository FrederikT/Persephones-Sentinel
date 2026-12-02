import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import {
  PlantContainer,
  SUBSTRATE_OPTIONS,
  SubstrateType,
  formatMoisturePreferenceLabel,
  formatSubstrateLabel
} from '../../core/models/plant.models';
import { I18nService } from '../../core/services/i18n.service';
import { PlantApiService } from '../../core/services/plant-api.service';

@Component({
  selector: 'ps-container-list',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSnackBarModule
  ],
  template: `
    <section class="ps-page-head">
      <div>
        <h1 class="ps-page-title">{{ i18n.t('containers.title') }}</h1>
        <p class="ps-page-subtitle">
          {{ i18n.t('containers.subtitle') }}
        </p>
      </div>
      <button mat-flat-button color="primary" type="button" (click)="showForm.set(!showForm())">
        <mat-icon>{{ showForm() ? 'close' : 'add' }}</mat-icon>
        {{ showForm() ? i18n.tx('Formular schließen', 'Close form') : i18n.tx('Gefäß anlegen', 'Add container') }}
      </button>
    </section>

    @if (showForm()) {
      <section class="ps-card ps-container-form-card">
        <h2>{{ i18n.tx('Neues Pflanzgefäß', 'New container') }}</h2>
        <form [formGroup]="form" (ngSubmit)="createContainer()" class="ps-container-form">
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Gefäßname', 'Container name') }}</mat-label>
            <input matInput formControlName="name" [placeholder]="i18n.tx('z. B. Fensterbank-Schale Süd', 'e.g. South windowsill planter')" maxlength="120" />
            @if (form.controls.name.touched && form.controls.name.hasError('required')) {
              <mat-error>{{ i18n.tx('Bitte gib einen Gefäßnamen an.', 'Please enter a container name.') }}</mat-error>
            }
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Standort (optional)', 'Location (optional)') }}</mat-label>
            <input matInput formControlName="locationName" [placeholder]="i18n.tx('z. B. Wohnzimmer', 'e.g. Living room')" maxlength="100" />
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Gemeinsames Substrat', 'Shared substrate') }}</mat-label>
            <mat-select formControlName="substrateType">
              @for (opt of i18n.substrateOptions(); track opt.value) {
                <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Substratnotiz (optional)', 'Substrate notes (optional)') }}</mat-label>
            <input matInput formControlName="substrateNotes" maxlength="2000" />
          </mat-form-field>

          <div class="ps-container-form__actions">
            <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid || submitting()">
              {{ submitting() ? i18n.tx('Speichert…', 'Saving…') : i18n.tx('Gefäß speichern', 'Save container') }}
            </button>
          </div>
        </form>
      </section>
    }

    @if (errorMessage()) {
      <div class="ps-error-banner" role="alert">
        <span>{{ errorMessage() }}</span>
        <button mat-stroked-button type="button" (click)="loadContainers()">{{ i18n.tx('Erneut versuchen', 'Try again') }}</button>
      </div>
    }

    @if (loading()) {
      <div class="ps-state-box">
        <mat-spinner diameter="36" />
        <p>{{ i18n.tx('Pflanzgefäße werden geladen…', 'Loading containers…') }}</p>
      </div>
    } @else if (!errorMessage() && containers().length === 0) {
      <div class="ps-card ps-empty-box">
        <p>{{ i18n.tx('Noch keine gemeinsamen Pflanzgefäße angelegt. Einzelne Pflanzen funktionieren auch ohne gemeinsames Gefäß.', 'No shared containers created yet. Individual plants work fine without a shared container.') }}</p>
      </div>
    } @else if (containers().length > 0) {
      <div class="ps-container-grid">
        @for (c of containers(); track c.id) {
          <article class="ps-card ps-container-card">
            <div class="ps-container-card__head">
              <div>
                <h2>{{ c.name }}</h2>
                <p class="ps-container-card__meta">
                  {{ c.locationName || i18n.tx('Kein Standort', 'No location') }} · {{ i18n.formatSubstrate(c.substrateType) }}
                </p>
              </div>
              @if (c.conflict.hasConflict) {
                <span class="ps-badge ps-badge--conflict">{{ i18n.tx('Pflegekonflikt', 'Care conflict') }}</span>
              }
            </div>

            @if (c.conflict.hasConflict) {
              <div class="ps-error-banner" role="alert">
                <span>{{ i18n.localizeServerText(c.conflict.conflictSummary) }}</span>
              </div>
            }

            <h3>{{ i18n.tx('Zugeordnete Pflanzen', 'Assigned plants') }} ({{ c.plants.length }})</h3>
            @if (c.plants.length === 0) {
              <p class="ps-container-card__empty">{{ i18n.tx('Noch keine Pflanzen zugeordnet.', 'No plants assigned yet.') }}</p>
            } @else {
              <ul class="ps-member-list">
                @for (m of c.plants; track m.plantId) {
                  <li>
                    <div class="ps-member-list__head">
                      <a [routerLink]="['/plants', m.plantId]">{{ m.primaryLabel }}</a>
                      @if (m.isArchived) {
                        <span class="ps-badge ps-badge--archived">{{ i18n.tx('Archiviert', 'Archived') }}</span>
                      }
                    </div>
                    <span>{{ i18n.formatMoisturePreference(m.effectiveMoisturePreference) }}</span>
                  </li>
                }
              </ul>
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

    .ps-container-form-card {
      padding: 1.1rem;
      margin-bottom: 1rem;

      h2 {
        margin: 0 0 0.75rem;
        font-size: 1.1rem;
      }
    }

    .ps-container-form {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(220px, 100%), 1fr));
      gap: 0.5rem 0.9rem;
    }

    .ps-container-form__actions {
      grid-column: 1 / -1;
    }

    .ps-state-box {
      padding: 2rem 1.25rem;
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.5rem;
      color: var(--ps-text-muted);
    }

    .ps-empty-box {
      padding: 1.5rem;
      color: var(--ps-text-muted);
    }

    .ps-container-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(340px, 100%), 1fr));
      gap: 1rem;
    }

    .ps-container-card {
      padding: 1.1rem;

      h2 {
        margin: 0;
        font-size: 1.15rem;
        color: var(--ps-brand);
      }

      h3 {
        margin: 0.75rem 0 0.45rem;
        font-size: 0.92rem;
      }
    }

    .ps-container-card__head {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      gap: 0.5rem;
      margin-bottom: 0.6rem;
    }

    .ps-container-card__meta,
    .ps-container-card__empty {
      margin: 0.15rem 0 0;
      font-size: 0.85rem;
      color: var(--ps-text-muted);
    }

    .ps-badge--conflict {
      background: var(--ps-danger-bg);
      color: var(--ps-danger-fg);
    }

    .ps-member-list {
      list-style: none;
      padding: 0;
      margin: 0;
      display: flex;
      flex-direction: column;
      gap: 0.45rem;

      li {
        padding: 0.5rem 0.65rem;
        border: 1px solid var(--ps-border);
        border-radius: var(--ps-radius-sm);
        display: flex;
        flex-direction: column;
        gap: 0.15rem;
      }

      a {
        font-weight: 600;
        color: var(--ps-brand);
        text-decoration: none;

        &:hover {
          text-decoration: underline;
        }
      }

      span {
        font-size: 0.8rem;
        color: var(--ps-text-muted);
      }
    }

    .ps-member-list__head {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
    }
  `]
})
export class ContainerListComponent implements OnInit {
  private readonly api = inject(PlantApiService);
  private readonly fb = inject(FormBuilder);
  private readonly snackBar = inject(MatSnackBar);
  readonly i18n = inject(I18nService);

  readonly containers = signal<PlantContainer[]>([]);
  readonly loading = signal<boolean>(true);
  readonly errorMessage = signal<string | null>(null);
  readonly showForm = signal<boolean>(false);
  readonly submitting = signal<boolean>(false);
  readonly substrateOptions = SUBSTRATE_OPTIONS;

  readonly formatSubstrate = formatSubstrateLabel;
  readonly formatMoisturePreference = formatMoisturePreferenceLabel;

  readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(120)]],
    locationName: [''],
    substrateType: ['Unknown' as SubstrateType],
    substrateNotes: ['']
  });

  ngOnInit(): void {
    this.loadContainers();
  }

  loadContainers(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.api.listContainers().subscribe({
      next: (list) => {
        this.containers.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.errorMessage.set('Pflanzgefäße konnten nicht geladen werden. Läuft das Backend?');
        this.loading.set(false);
      }
    });
  }

  createContainer(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    this.submitting.set(true);
    this.api
      .createContainer({
        name: raw.name!.trim(),
        locationName: raw.locationName?.trim() || null,
        substrateType: raw.substrateType ?? 'Unknown',
        substrateNotes: raw.substrateNotes?.trim() || null,
        notes: null
      })
      .subscribe({
        next: (created) => {
          this.submitting.set(false);
          this.snackBar.open(`Gefäß „${created.name}“ wurde angelegt.`, 'OK', { duration: 3000 });
          this.form.reset({ name: '', locationName: '', substrateType: 'Unknown', substrateNotes: '' });
          this.showForm.set(false);
          this.loadContainers();
        },
        error: (err) => {
          this.submitting.set(false);
          const detail = err?.error?.detail ?? 'Gefäß konnte nicht angelegt werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
  }
}
