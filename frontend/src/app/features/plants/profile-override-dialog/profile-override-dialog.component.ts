import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  GROWTH_PHASE_OPTIONS,
  GrowthPhase,
  MOISTURE_PREFERENCE_OPTIONS,
  MoisturePreference,
  PlantDetail,
  UpdatePlantProfileOverrideRequest
} from '../../../core/models/plant.models';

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
    <h2 mat-dialog-title>Individuelle Profilanpassung</h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-override-form">
        <p class="ps-override-form__hint">
          Änderungen gelten ausschließlich für <strong>{{ data.plant.primaryLabel }}</strong> und verändern weder das allgemeine Artprofil noch andere Pflanzen derselben Art.
        </p>

        <mat-form-field appearance="outline">
          <mat-label>Feuchtigkeitspräferenz (Überschreibung)</mat-label>
          <mat-select formControlName="moisturePreferenceOverride">
            <mat-option [value]="null">Wert aus Artprofil übernehmen</mat-option>
            @for (opt of moistureOptions; track opt.value) {
              <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Kontrollintervall in Tagen (optional, 1–90)</mat-label>
          <input matInput type="number" step="1" min="1" max="90" formControlName="checkIntervalDaysOverride" placeholder="leer = aus Artprofil" />
          @if (form.controls.checkIntervalDaysOverride.touched && form.controls.checkIntervalDaysOverride.invalid) {
            <mat-error>Bitte eine ganze Zahl zwischen 1 und 90 Tagen eingeben.</mat-error>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Aktuelle Wachstumsphase</mat-label>
          <mat-select formControlName="growthPhaseOverride">
            @for (opt of growthPhaseOptions; track opt.value) {
              <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Eigene Kontrollmethode (optional)</mat-label>
          <textarea matInput formControlName="checkMethodOverride" rows="2" maxlength="2000"></textarea>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Eigener Düngehinweis (optional)</mat-label>
          <textarea matInput formControlName="fertilizingGuidanceOverride" rows="2" maxlength="2000"></textarea>
        </mat-form-field>

        <mat-checkbox formControlName="adaptiveIntervalEnabled">
          Vorsichtig adaptive Kontrollintervalle aktivieren (mit biologischen Schutzgrenzen)
        </mat-checkbox>

        <mat-form-field appearance="outline">
          <mat-label>Notiz zur Anpassung (optional)</mat-label>
          <textarea matInput formControlName="customNotes" rows="2" maxlength="2000"></textarea>
        </mat-form-field>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Abbrechen</button>
        <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">
          Anpassung speichern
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

  readonly moistureOptions = MOISTURE_PREFERENCE_OPTIONS;
  readonly growthPhaseOptions = GROWTH_PHASE_OPTIONS;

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
