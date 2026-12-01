import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import {
  FERTILIZER_TYPE_OPTIONS,
  Fertilizer,
  FertilizerType,
  formatFertilizerTypeLabel
} from '../../core/models/plant.models';
import { I18nService } from '../../core/services/i18n.service';
import { PlantApiService } from '../../core/services/plant-api.service';

@Component({
  selector: 'ps-fertilizer-list',
  standalone: true,
  imports: [
    ReactiveFormsModule,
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
        <h1 class="ps-page-title">{{ i18n.t('fertilizers.title') }}</h1>
        <p class="ps-page-subtitle">
          {{ i18n.t('fertilizers.subtitle') }}
        </p>
      </div>
      <button mat-flat-button color="primary" type="button" (click)="showForm.set(!showForm())">
        <mat-icon>{{ showForm() ? 'close' : 'add' }}</mat-icon>
        {{ showForm() ? 'Formular schließen' : 'Dünger anlegen' }}
      </button>
    </section>

    @if (showForm()) {
      <section class="ps-card ps-form-card">
        <h2>Neuer Dünger</h2>
        <form [formGroup]="form" (ngSubmit)="createFertilizer()" class="ps-fert-form">
          <mat-form-field appearance="outline">
            <mat-label>Name</mat-label>
            <input matInput formControlName="name" placeholder="z. B. Bio-Grünpflanzendünger" maxlength="120" />
            @if (form.controls.name.touched && form.controls.name.hasError('required')) {
              <mat-error>Bitte gib einen Namen an.</mat-error>
            }
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>Düngertyp</mat-label>
            <mat-select formControlName="type">
              @for (opt of typeOptions; track opt.value) {
                <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>NPK-Verhältnis (optional)</mat-label>
            <input matInput formControlName="npkRatio" placeholder="z. B. 7-3-6" maxlength="32" />
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>Wirkungsdauer in Tagen (optional, 1–365)</mat-label>
            <input matInput type="number" step="1" min="1" max="365" formControlName="effectDurationDays" placeholder="z. B. 14 oder 60" />
            @if (form.controls.effectDurationDays.touched && form.controls.effectDurationDays.invalid) {
              <mat-error>Bitte eine ganze Zahl zwischen 1 und 365 eingeben.</mat-error>
            }
          </mat-form-field>

          <mat-form-field appearance="outline" class="ps-fert-form__full">
            <mat-label>Dosierungshinweis (optional)</mat-label>
            <input matInput formControlName="dosageGuidance" placeholder="z. B. 5 ml auf 1 L Gießwasser" maxlength="500" />
          </mat-form-field>

          <mat-form-field appearance="outline" class="ps-fert-form__full">
            <mat-label>Notizen (optional)</mat-label>
            <textarea matInput formControlName="notes" rows="2" maxlength="2000"></textarea>
          </mat-form-field>

          <div class="ps-fert-form__full">
            <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid || submitting()">
              {{ submitting() ? 'Speichert…' : 'Dünger speichern' }}
            </button>
          </div>
        </form>
      </section>
    }

    @if (errorMessage()) {
      <div class="ps-error-banner" role="alert">
        <span>{{ errorMessage() }}</span>
        <button mat-stroked-button type="button" (click)="loadFertilizers()">Erneut versuchen</button>
      </div>
    }

    @if (loading()) {
      <div class="ps-state-box">
        <mat-spinner diameter="36" />
        <p>Düngerbibliothek wird geladen…</p>
      </div>
    } @else if (!errorMessage() && fertilizers().length === 0) {
      <div class="ps-card ps-empty-box">
        <p>Noch keine Dünger angelegt. Du kannst Düngungen trotzdem jederzeit auch ohne Düngerbibliothek erfassen.</p>
      </div>
    } @else if (fertilizers().length > 0) {
      <div class="ps-fert-grid">
        @for (fert of fertilizers(); track fert.id) {
          <article class="ps-card ps-fert-card">
            <div class="ps-fert-card__head">
              <h2>{{ fert.name }}</h2>
              <span class="ps-badge ps-badge--unknown">{{ formatType(fert.type) }}</span>
            </div>
            <dl class="ps-fert-meta">
              @if (fert.npkRatio) {
                <div>
                  <dt>NPK</dt>
                  <dd>{{ fert.npkRatio }}</dd>
                </div>
              }
              @if (fert.effectDurationDays) {
                <div>
                  <dt>Wirkungsdauer</dt>
                  <dd>ca. {{ fert.effectDurationDays }} Tage</dd>
                </div>
              }
              @if (fert.dosageGuidance) {
                <div>
                  <dt>Dosierungshinweis</dt>
                  <dd>{{ fert.dosageGuidance }}</dd>
                </div>
              }
              @if (fert.notes) {
                <div>
                  <dt>Notizen</dt>
                  <dd>{{ fert.notes }}</dd>
                </div>
              }
            </dl>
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

    .ps-form-card {
      padding: 1.1rem;
      margin-bottom: 1rem;

      h2 {
        margin: 0 0 0.75rem;
        font-size: 1.1rem;
      }
    }

    .ps-fert-form {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(220px, 100%), 1fr));
      gap: 0.5rem 0.9rem;
    }

    .ps-fert-form__full {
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

    .ps-fert-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(300px, 100%), 1fr));
      gap: 1rem;
    }

    .ps-fert-card {
      padding: 1.1rem;
    }

    .ps-fert-card__head {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      gap: 0.5rem;
      margin-bottom: 0.65rem;

      h2 {
        margin: 0;
        font-size: 1.1rem;
        color: var(--ps-brand);
      }
    }

    .ps-fert-meta {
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
  `]
})
export class FertilizerListComponent implements OnInit {
  private readonly api = inject(PlantApiService);
  private readonly fb = inject(FormBuilder);
  private readonly snackBar = inject(MatSnackBar);
  readonly i18n = inject(I18nService);

  readonly fertilizers = signal<Fertilizer[]>([]);
  readonly loading = signal<boolean>(true);
  readonly errorMessage = signal<string | null>(null);
  readonly showForm = signal<boolean>(false);
  readonly submitting = signal<boolean>(false);

  readonly typeOptions = FERTILIZER_TYPE_OPTIONS;
  readonly formatType = formatFertilizerTypeLabel;

  readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(120)]],
    type: ['Liquid' as FertilizerType, Validators.required],
    npkRatio: [''],
    effectDurationDays: [
      null as number | null,
      [Validators.min(1), Validators.max(365), Validators.pattern(/^\d+$/)]
    ],
    dosageGuidance: [''],
    notes: ['']
  });

  ngOnInit(): void {
    this.loadFertilizers();
  }

  loadFertilizers(): void {
    this.loading.set(true);
    this.errorMessage.set(null);

    this.api.listFertilizers().subscribe({
      next: (list) => {
        this.fertilizers.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.errorMessage.set('Düngerbibliothek konnte nicht geladen werden. Läuft das Backend?');
        this.loading.set(false);
      }
    });
  }

  createFertilizer(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const duration =
      raw.effectDurationDays !== null &&
      raw.effectDurationDays !== undefined &&
      String(raw.effectDurationDays) !== ''
        ? Number(raw.effectDurationDays)
        : null;

    this.submitting.set(true);
    this.api
      .createFertilizer({
        name: raw.name!.trim(),
        type: raw.type ?? 'Liquid',
        npkRatio: raw.npkRatio?.trim() || null,
        effectDurationDays: duration,
        dosageGuidance: raw.dosageGuidance?.trim() || null,
        notes: raw.notes?.trim() || null
      })
      .subscribe({
        next: (created) => {
          this.submitting.set(false);
          this.snackBar.open(`Dünger „${created.name}“ wurde angelegt.`, 'OK', { duration: 3000 });
          this.form.reset({
            name: '',
            type: 'Liquid',
            npkRatio: '',
            effectDurationDays: null,
            dosageGuidance: '',
            notes: ''
          });
          this.showForm.set(false);
          this.loadFertilizers();
        },
        error: (err) => {
          this.submitting.set(false);
          const detail = err?.error?.detail ?? 'Dünger konnte nicht gespeichert werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
  }
}
