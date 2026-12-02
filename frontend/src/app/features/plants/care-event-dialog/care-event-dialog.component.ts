import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  CareEvent,
  CareEventType,
  CreateCareEventRequest,
  Fertilizer,
  SubstrateType,
  UpdateCareEventRequest
} from '../../../core/models/plant.models';
import { I18nService } from '../../../core/services/i18n.service';
import { PlantApiService } from '../../../core/services/plant-api.service';

export interface CareEventDialogData {
  plantLabel: string;
  event?: CareEvent;
}

export type CareEventDialogResult =
  | { mode: 'create'; payload: CreateCareEventRequest }
  | { mode: 'edit'; eventId: string; payload: UpdateCareEventRequest };

function toLocalDateTimeInputValue(date: Date): string {
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
}

@Component({
  selector: 'ps-care-event-dialog',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatCheckboxModule,
    MatButtonModule
  ],
  template: `
    <h2 mat-dialog-title>
      {{ isEdit ? i18n.tx('Pflegeereignis korrigieren', 'Edit care event') : i18n.tx('Pflegeereignis protokollieren', 'Log care event') }}
    </h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-care-form">
        <p class="ps-care-form__intro">
          {{ i18n.tx('Für', 'For') }} <strong>{{ data.plantLabel }}</strong>. {{ i18n.tx('Mengen, Dosierungen und Notizen sind optional; rückwirkende Zeitpunkte sind möglich.', 'Amounts, dosages, and notes are optional; retroactive timestamps are supported.') }}
        </p>

        @if (!isEdit) {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Ereignistyp', 'Event type') }}</mat-label>
            <mat-select formControlName="eventType" (selectionChange)="onEventTypeChange()">
              <mat-option value="Watering">{{ i18n.formatCareEventType('Watering') }}</mat-option>
              <mat-option value="Fertilizing">{{ i18n.formatCareEventType('Fertilizing') }}</mat-option>
              <mat-option value="Repotting">{{ i18n.formatCareEventType('Repotting') }}</mat-option>
              <mat-option value="Pruning">{{ i18n.formatCareEventType('Pruning') }}</mat-option>
              <mat-option value="Note">{{ i18n.tx('Freies Ereignis / Notiz', 'Custom event / Note') }}</mat-option>
            </mat-select>
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Zeitpunkt', 'Timestamp') }}</mat-label>
          <input matInput type="datetime-local" formControlName="occurredAtLocal" />
        </mat-form-field>

        @if (currentType === 'Watering') {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Gießmenge in ml (optional)', 'Water amount in ml (optional)') }}</mat-label>
            <input matInput type="number" step="1" min="1" max="50000" formControlName="waterAmountMl" [placeholder]="i18n.tx('z. B. 250', 'e.g. 250')" />
            @if (form.controls.waterAmountMl.touched && form.controls.waterAmountMl.invalid) {
              <mat-error>{{ i18n.tx('Bitte eine ganze Zahl zwischen 1 und 50.000 ml eingeben.', 'Enter a whole number between 1 and 50,000 ml.') }}</mat-error>
            }
          </mat-form-field>
        }

        @if (currentType === 'Fertilizing') {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Verwendeter Dünger (optional)', 'Fertilizer used (optional)') }}</mat-label>
            <mat-select formControlName="fertilizerId">
              <mat-option [value]="null">{{ i18n.tx('Kein Dünger aus Bibliothek gewählt', 'No fertilizer selected') }}</mat-option>
              @for (f of fertilizers(); track f.id) {
                <mat-option [value]="f.id">{{ f.name }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Dosierung / Konzentration (optional)', 'Dosage / Concentration (optional)') }}</mat-label>
            <input matInput formControlName="dosageText" [placeholder]="i18n.tx('z. B. halbe Dosierung, 5 ml / L', 'e.g. half strength, 5 ml / L')" maxlength="120" />
          </mat-form-field>
        }

        @if (currentType === 'Repotting') {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Neues Substrat (optional)', 'New substrate (optional)') }}</mat-label>
            <mat-select formControlName="newSubstrateType">
              <mat-option [value]="null">{{ i18n.tx('Unverändert / nicht angeben', 'Unchanged / unspecified') }}</mat-option>
              @for (opt of i18n.substrateOptions(); track opt.value) {
                <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-checkbox formControlName="repottingPreFertilized" (change)="onPreFertilizedToggle($event.checked)">
            {{ i18n.tx('Neues Substrat ist vorgedüngt', 'New substrate is pre-fertilized') }}
          </mat-checkbox>

          @if (form.controls.repottingPreFertilized.value) {
            <mat-form-field appearance="outline">
              <mat-label>{{ i18n.tx('Vordüngungsdauer in Wochen (optional, 1–52)', 'Pre-fertilized duration in weeks (optional, 1–52)') }}</mat-label>
              <input matInput type="number" step="1" min="1" max="52" formControlName="preFertilizedDurationWeeks" [placeholder]="i18n.tx('z. B. 4 oder 6', 'e.g. 4 or 6')" />
              @if (form.controls.preFertilizedDurationWeeks.touched && form.controls.preFertilizedDurationWeeks.invalid) {
                <mat-error>{{ i18n.tx('Bitte eine ganze Zahl zwischen 1 und 52 Wochen eingeben.', 'Enter a whole number between 1 and 52 weeks.') }}</mat-error>
              }
            </mat-form-field>
          }
        }

        @if (currentType === 'Note') {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Bezeichnung (optional)', 'Label (optional)') }}</mat-label>
            <input matInput formControlName="customEventLabel" [placeholder]="i18n.tx('z. B. Blätter abgeduscht', 'e.g. rinsed leaves')" maxlength="80" />
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Notiz (optional)', 'Notes (optional)') }}</mat-label>
          <textarea matInput formControlName="notes" rows="2" maxlength="2000"></textarea>
        </mat-form-field>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ i18n.tx('Abbrechen', 'Cancel') }}</button>
        <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">
          {{ isEdit ? i18n.tx('Korrektur speichern', 'Save changes') : i18n.tx('Ereignis speichern', 'Save event') }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: [`
    .ps-care-form {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
      min-width: min(460px, 86vw);
    }

    .ps-care-form__intro {
      margin: 0 0 0.4rem;
      font-size: 0.9rem;
      color: var(--ps-text-muted);
    }
  `]
})
export class CareEventDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(PlantApiService);
  private readonly dialogRef = inject(MatDialogRef<CareEventDialogComponent, CareEventDialogResult>);
  readonly data = inject<CareEventDialogData>(MAT_DIALOG_DATA);
  readonly i18n = inject(I18nService);

  readonly isEdit = Boolean(this.data.event);
  readonly fertilizers = signal<Fertilizer[]>([]);

  readonly form = this.fb.group({
    eventType: [this.data.event?.eventType ?? ('Fertilizing' as CareEventType), Validators.required],
    occurredAtLocal: [
      toLocalDateTimeInputValue(this.data.event ? new Date(this.data.event.occurredAtUtc) : new Date()),
      Validators.required
    ],
    waterAmountMl: [
      this.data.event?.waterAmountMl ?? (null as number | null),
      [Validators.min(1), Validators.max(50000), Validators.pattern(/^\d+$/)]
    ],
    fertilizerId: [this.data.event?.fertilizerId ?? (null as string | null)],
    dosageText: [this.data.event?.dosageText ?? ''],
    repottingPreFertilized: [Boolean(this.data.event?.repottingPreFertilized)],
    preFertilizedDurationWeeks: [
      this.data.event?.preFertilizedDurationWeeks ?? (null as number | null),
      [Validators.min(1), Validators.max(52), Validators.pattern(/^\d+$/)]
    ],
    newSubstrateType: [this.data.event?.newSubstrateType ?? (null as SubstrateType | null)],
    customEventLabel: [this.data.event?.customEventLabel ?? ''],
    notes: [this.data.event?.notes ?? '']
  });

  get currentType(): CareEventType {
    return this.form.controls.eventType.value ?? 'Watering';
  }

  ngOnInit(): void {
    this.api.listFertilizers().subscribe({
      next: (list) => this.fertilizers.set(list),
      error: () => {
        // Non-blocking
      }
    });
  }

  onEventTypeChange(): void {
    this.form.controls.waterAmountMl.reset(null);
    this.form.controls.fertilizerId.reset(null);
    this.form.controls.dosageText.reset('');
    this.form.controls.repottingPreFertilized.reset(false);
    this.form.controls.preFertilizedDurationWeeks.reset(null);
    this.form.controls.newSubstrateType.reset(null);
    this.form.controls.customEventLabel.reset('');
  }

  onPreFertilizedToggle(checked: boolean): void {
    if (!checked) {
      this.form.controls.preFertilizedDurationWeeks.reset(null);
    }
  }

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const parsedDate = new Date(raw.occurredAtLocal ?? '');
    if (Number.isNaN(parsedDate.getTime())) {
      this.form.controls.occurredAtLocal.setErrors({ invalidDate: true });
      return;
    }

    const occurredAtUtc = parsedDate.toISOString();
    const waterAmountMl = this.parseOptionalInt(raw.waterAmountMl);
    const preFertWeeks = this.parseOptionalInt(raw.preFertilizedDurationWeeks);

    if (this.isEdit && this.data.event) {
      this.dialogRef.close({
        mode: 'edit',
        eventId: this.data.event.id,
        payload: {
          occurredAtUtc,
          waterAmountMl: this.currentType === 'Watering' ? waterAmountMl : null,
          fertilizerId: this.currentType === 'Fertilizing' ? raw.fertilizerId ?? null : null,
          dosageText: this.currentType === 'Fertilizing' ? raw.dosageText?.trim() || null : null,
          repottingPreFertilized:
            this.currentType === 'Repotting' ? Boolean(raw.repottingPreFertilized) : null,
          preFertilizedDurationWeeks:
            this.currentType === 'Repotting' && raw.repottingPreFertilized ? preFertWeeks : null,
          newSubstrateType: this.currentType === 'Repotting' ? raw.newSubstrateType ?? null : null,
          customEventLabel: this.currentType === 'Note' ? raw.customEventLabel?.trim() || null : null,
          notes: raw.notes?.trim() || null
        }
      });
      return;
    }

    this.dialogRef.close({
      mode: 'create',
      payload: {
        eventType: this.currentType,
        occurredAtUtc,
        waterAmountMl: this.currentType === 'Watering' ? waterAmountMl : null,
        fertilizerId: this.currentType === 'Fertilizing' ? raw.fertilizerId ?? null : null,
        dosageText: this.currentType === 'Fertilizing' ? raw.dosageText?.trim() || null : null,
        repottingPreFertilized:
          this.currentType === 'Repotting' ? Boolean(raw.repottingPreFertilized) : null,
        preFertilizedDurationWeeks:
          this.currentType === 'Repotting' && raw.repottingPreFertilized ? preFertWeeks : null,
        newSubstrateType: this.currentType === 'Repotting' ? raw.newSubstrateType ?? null : null,
        customEventLabel: this.currentType === 'Note' ? raw.customEventLabel?.trim() || null : null,
        notes: raw.notes?.trim() || null
      }
    });
  }

  private parseOptionalInt(value: number | null | undefined): number | null {
    if (value === null || value === undefined || String(value) === '') {
      return null;
    }
    return Number(value);
  }
}
