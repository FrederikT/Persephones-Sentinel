import { Component, inject } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  CareTarget,
  MANUAL_MOISTURE_STATUS_OPTIONS,
  MoistureStatus,
  RecordManualCheckRequest
} from '../../../core/models/plant.models';

export interface ManualCheckDialogData {
  plantId: string;
  plantLabel: string;
  recommendedCheckMethod: string | null;
  hasMossPole?: boolean;
  defaultTarget?: CareTarget;
}

function notInFutureValidator(control: AbstractControl): ValidationErrors | null {
  const raw = String(control.value ?? '').trim();
  if (!raw) {
    return null;
  }

  const parsed = new Date(raw);
  if (Number.isNaN(parsed.getTime())) {
    return { invalidDate: true };
  }

  if (parsed.getTime() > Date.now() + 5 * 60 * 1000) {
    return { futureDate: true };
  }

  return null;
}

@Component({
  selector: 'ps-manual-check-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule
  ],
  template: `
    <h2 mat-dialog-title>Feuchtigkeit manuell prüfen – {{ data.plantLabel }}</h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-dialog-form">
        @if (data.recommendedCheckMethod) {
          <p class="ps-method-hint">
            <strong>Empfohlene Kontrollmethode:</strong> {{ data.recommendedCheckMethod }}
          </p>
        }

        @if (data.hasMossPole) {
          <mat-form-field appearance="outline">
            <mat-label>Kontrollziel</mat-label>
            <mat-select formControlName="target" required>
              <mat-option value="Pot">Topf / Substrat</mat-option>
              <mat-option value="MossPole">Moosstab</mat-option>
            </mat-select>
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>Beobachteter Feuchtigkeitszustand</mat-label>
          <mat-select formControlName="moistureStatus" required>
            @for (opt of statusOptions; track opt.value) {
              <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Kontrollzeitpunkt (optional, Standard: jetzt)</mat-label>
          <input matInput type="datetime-local" formControlName="observedAtLocal" />
          @if (form.controls.observedAtLocal.hasError('futureDate')) {
            <mat-error>Der Kontrollzeitpunkt darf nicht in der Zukunft liegen.</mat-error>
          } @else if (form.controls.observedAtLocal.hasError('invalidDate')) {
            <mat-error>Bitte einen gültigen Zeitpunkt angeben.</mat-error>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Verwendete Kontrollmethode (optional)</mat-label>
          <input
            matInput
            formControlName="checkMethod"
            maxlength="200"
            placeholder="z. B. Fingerprobe, Topfgewicht, Wurzelfarbe" />
          @if (form.controls.checkMethod.hasError('maxlength')) {
            <mat-error>Maximal 200 Zeichen erlaubt.</mat-error>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Notiz (optional)</mat-label>
          <textarea
            matInput
            rows="2"
            formControlName="notes"
            maxlength="1000"
            placeholder="z. B. obere 3 cm trocken, Wurzeln silbrig"></textarea>
        </mat-form-field>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" (click)="dialogRef.close()">Abbrechen</button>
        <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">
          Kontrolle speichern
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: [`
    .ps-dialog-form {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
      min-width: min(440px, 84vw);
      padding-top: 0.25rem;
    }

    .ps-method-hint {
      margin: 0;
      padding: 0.65rem 0.85rem;
      border-radius: 8px;
      background: var(--ps-surface-subtle);
      color: var(--ps-text);
      font-size: 0.88rem;
    }
  `]
})
export class ManualCheckDialogComponent {
  readonly dialogRef = inject(MatDialogRef<ManualCheckDialogComponent, RecordManualCheckRequest>);
  readonly data = inject<ManualCheckDialogData>(MAT_DIALOG_DATA);
  private readonly fb = inject(FormBuilder);

  readonly statusOptions = MANUAL_MOISTURE_STATUS_OPTIONS;

  readonly form = this.fb.nonNullable.group({
    target: [(this.data.hasMossPole && this.data.defaultTarget ? this.data.defaultTarget : 'Pot') as CareTarget, Validators.required],
    moistureStatus: ['SlightlyMoist' as MoistureStatus, Validators.required],
    observedAtLocal: ['', notInFutureValidator],
    checkMethod: [
      (this.data.defaultTarget === 'MossPole' ? '' : (this.data.recommendedCheckMethod ?? '')).trim().slice(0, 200),
      Validators.maxLength(200)
    ],
    notes: ['', Validators.maxLength(1000)]
  });

  submit(): void {
    if (this.form.invalid) {
      return;
    }

    const v = this.form.getRawValue();
    const observedAtUtc = v.observedAtLocal.trim()
      ? new Date(v.observedAtLocal.trim()).toISOString()
      : null;

    this.dialogRef.close({
      plantId: this.data.plantId,
      containerId: null,
      moistureStatus: v.moistureStatus,
      observedAtUtc,
      checkMethod: v.checkMethod.trim() || null,
      notes: v.notes.trim() || null,
      target: this.data.hasMossPole ? v.target : 'Pot'
    });
  }
}
