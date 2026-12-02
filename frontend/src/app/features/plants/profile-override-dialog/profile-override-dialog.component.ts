import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  GrowthPhase,
  MoisturePreference,
  PlantDetail,
  UpdatePlantProfileOverrideRequest
} from '../../../core/models/plant.models';
import { I18nService } from '../../../core/services/i18n.service';

export interface ProfileOverrideDialogData {
  plant: PlantDetail;
}

@Component({
  selector: 'ps-profile-override-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule,
    MatCheckboxModule
  ],
  template: `
    <h2 mat-dialog-title>{{ i18n.tx('Individuelle Profilanpassung', 'Custom profile override') }}</h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-override-form">
        <p class="ps-override-form__hint">
          {{ i18n.tx('Änderungen gelten ausschließlich für', 'Changes apply exclusively to') }} <strong>{{ data.plant.primaryLabel }}</strong> {{ i18n.tx('und verändern weder das allgemeine Artprofil noch andere Pflanzen derselben Art.', 'and do not affect the shared species profile or other plants.') }}
        </p>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Feuchtigkeitspräferenz (Überschreibung)', 'Moisture preference (override)') }}</mat-label>
          <mat-select formControlName="moisturePreferenceOverride">
            <mat-option [value]="null">{{ i18n.tx('Wert aus Artprofil übernehmen', 'Inherit from species profile') }}</mat-option>
            @for (opt of i18n.moisturePreferenceOptions(); track opt.value) {
              <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Kontrollintervall in Tagen (optional, 1–90)', 'Check interval in days (optional, 1–90)') }}</mat-label>
          <input matInput type="number" step="1" min="1" max="90" formControlName="checkIntervalDaysOverride" [placeholder]="i18n.tx('leer = aus Artprofil', 'empty = from species profile')" />
          @if (form.controls.checkIntervalDaysOverride.touched && form.controls.checkIntervalDaysOverride.invalid) {
            <mat-error>{{ i18n.tx('Bitte eine ganze Zahl zwischen 1 und 90 Tagen eingeben.', 'Enter a whole number between 1 and 90 days.') }}</mat-error>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Aktuelle Wachstumsphase', 'Current growth phase') }}</mat-label>
          <mat-select formControlName="growthPhaseOverride">
            @for (opt of i18n.growthPhaseOptions(); track opt.value) {
              <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Eigene Kontrollmethode (optional)', 'Custom check method (optional)') }}</mat-label>
          <textarea matInput formControlName="checkMethodOverride" rows="2" maxlength="2000"></textarea>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Eigener Düngehinweis (optional)', 'Custom fertilizing guidance (optional)') }}</mat-label>
          <textarea matInput formControlName="fertilizingGuidanceOverride" rows="2" maxlength="2000"></textarea>
        </mat-form-field>

        <mat-checkbox formControlName="adaptiveIntervalEnabled">
          {{ i18n.tx('Vorsichtig adaptive Kontrollintervalle aktivieren (mit biologischen Schutzgrenzen)', 'Enable cautious adaptive check intervals (with biological guardrails)') }}
        </mat-checkbox>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Notiz zur Anpassung (optional)', 'Override notes (optional)') }}</mat-label>
          <textarea matInput formControlName="customNotes" rows="2" maxlength="2000"></textarea>
        </mat-form-field>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ i18n.tx('Abbrechen', 'Cancel') }}</button>
        <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">
          {{ i18n.tx('Anpassung speichern', 'Save override') }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: [`
    .ps-override-form {
      display: flex;
      flex-direction: column;
      gap: 0.45rem;
      min-width: min(480px, 86vw);
    }

    .ps-override-form__hint {
      margin: 0 0 0.5rem;
      font-size: 0.875rem;
      color: var(--ps-text-muted);
    }
  `]
})
export class ProfileOverrideDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject(
    MatDialogRef<ProfileOverrideDialogComponent, UpdatePlantProfileOverrideRequest>
  );
  readonly data = inject<ProfileOverrideDialogData>(MAT_DIALOG_DATA);
  readonly i18n = inject(I18nService);

  readonly form = this.fb.group({
    moisturePreferenceOverride: [
      this.data.plant.profileOverride?.moisturePreferenceOverride ?? (null as MoisturePreference | null)
    ],
    checkIntervalDaysOverride: [
      this.data.plant.profileOverride?.checkIntervalDaysOverride ?? (null as number | null),
      [Validators.min(1), Validators.max(90), Validators.pattern(/^\d+$/)]
    ],
    growthPhaseOverride: [
      this.data.plant.profileOverride?.growthPhaseOverride ?? ('Unknown' as GrowthPhase)
    ],
    checkMethodOverride: [this.data.plant.profileOverride?.checkMethodOverride ?? ''],
    fertilizingGuidanceOverride: [this.data.plant.profileOverride?.fertilizingGuidanceOverride ?? ''],
    adaptiveIntervalEnabled: [this.data.plant.profileOverride?.adaptiveIntervalEnabled ?? true],
    customNotes: [this.data.plant.profileOverride?.customNotes ?? '']
  });

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const interval =
      raw.checkIntervalDaysOverride !== null &&
      raw.checkIntervalDaysOverride !== undefined &&
      String(raw.checkIntervalDaysOverride) !== ''
        ? Number(raw.checkIntervalDaysOverride)
        : null;

    this.dialogRef.close({
      moisturePreferenceOverride: raw.moisturePreferenceOverride ?? null,
      checkIntervalDaysOverride: interval,
      checkMethodOverride: raw.checkMethodOverride?.trim() || null,
      fertilizingGuidanceOverride: raw.fertilizingGuidanceOverride?.trim() || null,
      growthPhaseOverride: raw.growthPhaseOverride ?? 'Unknown',
      customNotes: raw.customNotes?.trim() || null,
      adaptiveIntervalEnabled: raw.adaptiveIntervalEnabled ?? true
    });
  }
}
