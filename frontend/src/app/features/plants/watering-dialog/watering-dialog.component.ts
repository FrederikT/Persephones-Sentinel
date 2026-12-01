import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { CareTarget, RecordWateringRequest } from '../../../core/models/plant.models';

export interface WateringDialogData {
  plantLabel: string;
  hasMossPole?: boolean;
  defaultTarget?: CareTarget;
}

function toLocalDateTimeInputValue(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

@Component({
  selector: 'ps-watering-dialog',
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
    <h2 mat-dialog-title>Gießen protokollieren</h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-watering-form">
        <p class="ps-watering-form__intro">
          Für <strong>{{ data.plantLabel }}</strong>. Wassermenge und Notiz sind optional; rückwirkende Zeitpunkte sind möglich.
        </p>

        @if (data.hasMossPole) {
          <mat-form-field appearance="outline">
            <mat-label>Pflegeziel</mat-label>
            <mat-select formControlName="target" required>
              <mat-option value="Pot">Topf / Substrat</mat-option>
              <mat-option value="MossPole">Moosstab</mat-option>
            </mat-select>
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>Zeitpunkt</mat-label>
          <input matInput type="datetime-local" formControlName="occurredAtLocal" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Gießmenge in ml (optional)</mat-label>
          <input matInput type="number" min="1" max="50000" formControlName="waterAmountMl" placeholder="z. B. 250" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Notiz (optional)</mat-label>
          <textarea matInput formControlName="notes" rows="2" maxlength="2000" placeholder="z. B. durchdringend gegossen, Überschuss abgegossen"></textarea>
        </mat-form-field>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Abbrechen</button>
        <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">
          Gießen speichern
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: [`
    .ps-watering-form {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      min-width: min(420px, 82vw);
    }

    .ps-watering-form__intro {
      margin: 0 0 0.5rem;
      font-size: 0.9rem;
      color: var(--ps-text-muted);
    }
  `]
})
export class WateringDialogComponent {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject(MatDialogRef<WateringDialogComponent, RecordWateringRequest>);
  readonly data = inject<WateringDialogData>(MAT_DIALOG_DATA);

  readonly form = this.fb.group({
    target: [(this.data.hasMossPole && this.data.defaultTarget ? this.data.defaultTarget : 'Pot') as CareTarget, Validators.required],
    occurredAtLocal: [toLocalDateTimeInputValue(new Date()), Validators.required],
    waterAmountMl: [null as number | null, [Validators.min(1), Validators.max(50000)]],
    notes: ['']
  });

  submit(): void {
    if (this.form.invalid) {
      return;
    }

    const raw = this.form.getRawValue();
    const occurredAtUtc = raw.occurredAtLocal
      ? new Date(raw.occurredAtLocal).toISOString()
      : null;

    const amount = raw.waterAmountMl !== null && raw.waterAmountMl !== undefined && String(raw.waterAmountMl) !== ''
      ? Number(raw.waterAmountMl)
      : null;

    this.dialogRef.close({
      occurredAtUtc,
      waterAmountMl: amount,
      notes: raw.notes?.trim() || null,
      target: this.data.hasMossPole ? (raw.target ?? 'Pot') : 'Pot'
    });
  }
}
