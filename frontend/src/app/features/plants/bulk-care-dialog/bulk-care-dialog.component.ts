import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  BulkCareEventsRequest,
  CareEventType,
  CareTarget,
  Fertilizer,
  PlantSummary
} from '../../../core/models/plant.models';
import { I18nService } from '../../../core/services/i18n.service';
import { PlantApiService } from '../../../core/services/plant-api.service';

export interface BulkCareDialogData {
  plants: PlantSummary[];
}

interface BulkPlantRow {
  plant: PlantSummary;
  waterAmountMl: number | null;
  dosageText: string;
  notes: string;
}

@Component({
  selector: 'ps-bulk-care-dialog',
  standalone: true,
  imports: [
    FormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule
  ],
  template: `
    <h2 mat-dialog-title>{{ i18n.tx('Sammelaktion für', 'Bulk care for') }} {{ rows.length }} {{ i18n.tx('Pflanzen', 'plants') }}</h2>

    <mat-dialog-content class="ps-bulk-content">
      <p class="ps-bulk-intro">
        {{ i18n.tx('Prüfe die betroffenen Pflanzen vor dem Bestätigen. Individuelle Wassermengen oder Dosierungen können je Pflanze angepasst werden.', 'Review the affected plants before confirming. Individual water amounts or dosages can be customized per plant.') }}
      </p>

      <div class="ps-bulk-defaults">
        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Aktion', 'Action') }}</mat-label>
          <mat-select [ngModel]="eventType()" (ngModelChange)="onEventTypeChange($event)">
            <mat-option value="Watering">{{ i18n.formatCareEventType('Watering') }}</mat-option>
            <mat-option value="Fertilizing">{{ i18n.formatCareEventType('Fertilizing') }}</mat-option>
          </mat-select>
        </mat-form-field>

        @if (eventType() === 'Watering') {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Pflegeziel', 'Care target') }}</mat-label>
            <mat-select [ngModel]="target()" (ngModelChange)="target.set($event)">
              <mat-option value="Pot">{{ i18n.tx('Topf / Substrat', 'Pot / Substrate') }}</mat-option>
              <mat-option value="MossPole">{{ i18n.tx('Moosstab', 'Moss pole') }}</mat-option>
            </mat-select>
          </mat-form-field>
        }

        @if (eventType() === 'Fertilizing') {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Standard-Dünger (optional)', 'Default fertilizer (optional)') }}</mat-label>
            <mat-select [ngModel]="defaultFertilizerId()" (ngModelChange)="defaultFertilizerId.set($event)">
              <mat-option [value]="null">{{ i18n.tx('Kein Dünger', 'No fertilizer') }}</mat-option>
              @for (f of fertilizers(); track f.id) {
                <mat-option [value]="f.id">{{ f.name }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Standard-Dosierung (optional)', 'Default dosage (optional)') }}</mat-label>
            <input matInput [ngModel]="defaultDosageText()" (ngModelChange)="defaultDosageText.set($event)" maxlength="120" />
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Gemeinsame Notiz (optional)', 'Shared note (optional)') }}</mat-label>
          <input matInput [ngModel]="defaultNotes()" (ngModelChange)="defaultNotes.set($event)" maxlength="2000" />
        </mat-form-field>
      </div>

      <h3>{{ i18n.tx('Betroffene Pflanzen (Vorschau)', 'Affected plants (preview)') }}</h3>
      <ul class="ps-bulk-list">
        @for (row of rows; track row.plant.id) {
          <li class="ps-bulk-item">
            <div class="ps-bulk-item__name">
              <strong>{{ row.plant.primaryLabel }}</strong>
              @if (row.plant.locationName) {
                <span>{{ row.plant.locationName }}</span>
              }
            </div>

            <div class="ps-bulk-item__inputs">
              @if (eventType() === 'Watering') {
                <mat-form-field appearance="outline" class="ps-compact-field">
                  <mat-label>{{ i18n.tx('Menge (ml)', 'Amount (ml)') }}</mat-label>
                  <input matInput type="number" step="1" min="1" max="50000" [(ngModel)]="row.waterAmountMl" />
                </mat-form-field>
              }
              @if (eventType() === 'Fertilizing') {
                <mat-form-field appearance="outline" class="ps-compact-field">
                  <mat-label>{{ i18n.tx('Abw. Dosierung', 'Custom dosage') }}</mat-label>
                  <input matInput [(ngModel)]="row.dosageText" maxlength="120" [placeholder]="i18n.tx('Standard', 'Default')" />
                </mat-form-field>
              }
              <mat-form-field appearance="outline" class="ps-compact-field">
                <mat-label>{{ i18n.tx('Individuelle Notiz', 'Individual note') }}</mat-label>
                <input matInput [(ngModel)]="row.notes" maxlength="2000" placeholder="Optional" />
              </mat-form-field>
            </div>
          </li>
        }
      </ul>
      @if (hasMissingMossPolePlants()) {
        <p class="ps-bulk-error" role="alert">
          {{ i18n.tx('Nicht alle ausgewählten Pflanzen besitzen einen Moosstab. Bitte Auswahl anpassen oder „Topf / Substrat“ wählen.', 'Not all selected plants have a moss pole. Adjust your selection or choose "Pot / Substrate".') }}
        </p>
      }
      @if (hasInvalidWaterAmounts()) {
        <p class="ps-bulk-error" role="alert">
          {{ i18n.tx('Bitte nur ganze Zahlen zwischen 1 und 50.000 ml angeben (oder Feld leer lassen).', 'Enter whole numbers between 1 and 50,000 ml (or leave blank).') }}
        </p>
      }
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>{{ i18n.tx('Abbrechen', 'Cancel') }}</button>
      <button
        mat-flat-button
        color="primary"
        type="button"
        [disabled]="hasInvalidWaterAmounts() || hasMissingMossPolePlants()"
        (click)="confirm()">
        {{ i18n.tx('Für', 'Save for') }} {{ rows.length }} {{ i18n.tx('Pflanzen speichern', 'plants') }}
      </button>
    </mat-dialog-actions>
  `,
  styles: [`
    .ps-bulk-content {
      min-width: min(620px, 90vw);
    }

    .ps-bulk-intro {
      margin: 0 0 0.75rem;
      font-size: 0.9rem;
      color: var(--ps-text-muted);
    }

    .ps-bulk-defaults {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(190px, 1fr));
      gap: 0.5rem 0.75rem;
      margin-bottom: 0.75rem;
    }

    h3 {
      margin: 0.5rem 0;
      font-size: 0.95rem;
    }

    .ps-bulk-list {
      list-style: none;
      padding: 0;
      margin: 0;
      display: flex;
      flex-direction: column;
      gap: 0.55rem;
    }

    .ps-bulk-item {
      border: 1px solid var(--ps-border);
      border-radius: var(--ps-radius-sm);
      padding: 0.65rem 0.75rem;
      display: flex;
      flex-direction: column;
      gap: 0.45rem;
    }

    .ps-bulk-item__name {
      display: flex;
      justify-content: space-between;
      gap: 0.5rem;
      font-size: 0.9rem;

      span {
        color: var(--ps-text-muted);
      }
    }

    .ps-bulk-item__inputs {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
      gap: 0.4rem 0.6rem;
    }

    .ps-compact-field {
      width: 100%;
    }

    .ps-bulk-error {
      margin: 0.75rem 0 0;
      font-size: 0.85rem;
      color: var(--ps-danger-fg);
    }
  `]
})
export class BulkCareDialogComponent implements OnInit {
  private readonly api = inject(PlantApiService);
  private readonly dialogRef = inject(MatDialogRef<BulkCareDialogComponent, BulkCareEventsRequest>);
  readonly data = inject<BulkCareDialogData>(MAT_DIALOG_DATA);
  readonly i18n = inject(I18nService);

  readonly eventType = signal<CareEventType>('Watering');
  readonly target = signal<CareTarget>('Pot');
  readonly defaultFertilizerId = signal<string | null>(null);
  readonly defaultDosageText = signal<string>('');
  readonly defaultNotes = signal<string>('');
  readonly fertilizers = signal<Fertilizer[]>([]);

  readonly rows: BulkPlantRow[] = this.data.plants.map((plant) => ({
    plant,
    waterAmountMl: null,
    dosageText: '',
    notes: ''
  }));

  ngOnInit(): void {
    this.api.listFertilizers().subscribe({
      next: (list) => this.fertilizers.set(list),
      error: () => {
        // Non-blocking
      }
    });
  }

  onEventTypeChange(nextType: CareEventType): void {
    this.eventType.set(nextType);
    if (nextType !== 'Watering') {
      this.target.set('Pot');
    }
  }

  hasMissingMossPolePlants(): boolean {
    return this.eventType() === 'Watering' && this.target() === 'MossPole' && this.rows.some((row) => !row.plant.hasMossPole);
  }

  hasInvalidWaterAmounts(): boolean {
    if (this.eventType() !== 'Watering') {
      return false;
    }

    return this.rows.some((row) => {
      if (row.waterAmountMl === null || row.waterAmountMl === undefined || String(row.waterAmountMl) === '') {
        return false;
      }
      const num = Number(row.waterAmountMl);
      return !Number.isInteger(num) || num < 1 || num > 50000;
    });
  }

  confirm(): void {
    if (this.hasInvalidWaterAmounts() || this.hasMissingMossPolePlants()) {
      return;
    }

    const type = this.eventType();
    this.dialogRef.close({
      eventType: type,
      occurredAtUtc: null,
      target: type === 'Watering' ? this.target() : 'Pot',
      defaultFertilizerId: type === 'Fertilizing' ? this.defaultFertilizerId() : null,
      defaultDosageText: type === 'Fertilizing' ? this.defaultDosageText().trim() || null : null,
      defaultNotes: this.defaultNotes().trim() || null,
      items: this.rows.map((row) => ({
        plantId: row.plant.id,
        waterAmountMl:
          type === 'Watering' &&
          row.waterAmountMl !== null &&
          row.waterAmountMl !== undefined &&
          String(row.waterAmountMl) !== ''
            ? Number(row.waterAmountMl)
            : null,
        fertilizerId: null,
        dosageText: type === 'Fertilizing' ? row.dosageText.trim() || null : null,
        notes: row.notes.trim() || null
      }))
    });
  }
}
