import { Component, inject } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  CareTarget,
  MoistureStatus,
  RecordManualCheckRequest
} from '../../../core/models/plant.models';
import { I18nService } from '../../../core/services/i18n.service';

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
    <h2 mat-dialog-title>{{ i18n.tx('Feuchtigkeit manuell prüfen', 'Manual moisture check') }} – {{ data.plantLabel }}</h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-dialog-form">
        @if (data.recommendedCheckMethod) {
          <p class="ps-method-hint">
            <strong>{{ i18n.tx('Empfohlene Kontrollmethode:', 'Recommended check method:') }}</strong> {{ data.recommendedCheckMethod }}
          </p>
        }

        @if (data.hasMossPole) {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Kontrollziel', 'Check target') }}</mat-label>
            <mat-select formControlName="target" required>
              <mat-option value="Pot">{{ i18n.tx('Topf / Substrat', 'Pot / Substrate') }}</mat-option>
              <mat-option value="MossPole">{{ i18n.tx('Moosstab', 'Moss pole') }}</mat-option>
            </mat-select>
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Beobachteter Feuchtigkeitszustand', 'Observed moisture status') }}</mat-label>
          <mat-select formControlName="moistureStatus" required>
            @for (opt of i18n.manualMoistureOptions(); track opt.value) {
              <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Kontrollzeitpunkt (optional, Standard: jetzt)', 'Check timestamp (optional, default: now)') }}</mat-label>
          <input matInput type="datetime-local" formControlName="observedAtLocal" />
          @if (form.controls.observedAtLocal.hasError('futureDate')) {
            <mat-error>{{ i18n.tx('Der Kontrollzeitpunkt darf nicht in der Zukunft liegen.', 'Check timestamp cannot be in the future.') }}</mat-error>
          } @else if (form.controls.observedAtLocal.hasError('invalidDate')) {
            <mat-error>{{ i18n.tx('Bitte einen gültigen Zeitpunkt angeben.', 'Please enter a valid timestamp.') }}</mat-error>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Verwendete Kontrollmethode (optional)', 'Check method used (optional)') }}</mat-label>
          <input
            matInput
            formControlName="checkMethod"
            maxlength="200"
            [placeholder]="i18n.tx('z. B. Fingerprobe, Topfgewicht, Wurzelfarbe', 'e.g. finger test, pot weight, root color')" />
          @if (form.controls.checkMethod.hasError('maxlength')) {
            <mat-error>{{ i18n.tx('Maximal 200 Zeichen erlaubt.', 'Maximum 200 characters allowed.') }}</mat-error>
          }
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Notiz (optional)', 'Notes (optional)') }}</mat-label>
          <textarea
            matInput
            rows="2"
            formControlName="notes"
            maxlength="1000"
            [placeholder]="i18n.tx('z. B. obere 3 cm trocken, Wurzeln silbrig', 'e.g. top 3 cm dry, roots silvery')"></textarea>
        </mat-form-field>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" (click)="dialogRef.close()">{{ i18n.tx('Abbrechen', 'Cancel') }}</button>
        <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">
          {{ i18n.tx('Kontrolle speichern', 'Save check') }}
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
  readonly i18n = inject(I18nService);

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
