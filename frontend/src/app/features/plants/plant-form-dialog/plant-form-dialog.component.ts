import { Component, OnInit, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  PlantContainer,
  PlantDetail,
  SUBSTRATE_OPTIONS,
  SpeciesProfile,
  SubstrateType,
  UpsertPlantRequest
} from '../../../core/models/plant.models';
import { PlantApiService } from '../../../core/services/plant-api.service';

export interface PlantFormDialogData {
  plant?: PlantDetail;
}

function atLeastOneNameValidator(group: AbstractControl): ValidationErrors | null {
  const nickname = (group.get('nickname')?.value as string | null)?.trim();
  const commonName = (group.get('commonName')?.value as string | null)?.trim();
  const speciesName = (group.get('speciesName')?.value as string | null)?.trim();
  const speciesProfileId = group.get('speciesProfileId')?.value as string | null;
  return nickname || commonName || speciesName || speciesProfileId ? null : { missingName: true };
}

@Component({
  selector: 'ps-plant-form-dialog',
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
    <h2 mat-dialog-title>{{ isEdit ? 'Pflanze bearbeiten' : 'Neue Pflanze anlegen' }}</h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-form-grid">
        <p class="ps-form-hint">
          Wähle optional ein lokales Artprofil oder lege die Pflanze auch ohne vollständige Artbestimmung an.
        </p>

        <mat-form-field appearance="outline" class="ps-form-grid__full">
          <mat-label>Artprofil aus lokaler Bibliothek (optional)</mat-label>
          <mat-select formControlName="speciesProfileId" (selectionChange)="onSpeciesSelected($event.value)">
            <mat-option [value]="null">Kein Artprofil / Unbekannt</mat-option>
            @for (profile of speciesProfiles(); track profile.id) {
              <mat-option [value]="profile.id">
                {{ profile.commonNameDe ? profile.commonNameDe + ' – ' : '' }}{{ profile.botanicalName }}
              </mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Spitzname (optional)</mat-label>
          <input matInput formControlName="nickname" placeholder="z. B. Alfons" maxlength="120" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Trivialname (optional)</mat-label>
          <input matInput formControlName="commonName" placeholder="z. B. Fensterblatt" maxlength="120" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Botanischer Name (optional)</mat-label>
          <input matInput formControlName="speciesName" placeholder="z. B. Monstera deliciosa" maxlength="120" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Raum / Standort (optional)</mat-label>
          <input matInput formControlName="locationName" placeholder="z. B. Wohnzimmer" maxlength="100" />
        </mat-form-field>

        <mat-form-field appearance="outline" class="ps-form-grid__full">
          <mat-label>Gemeinsames Pflanzgefäß (optional)</mat-label>
          <mat-select formControlName="containerId">
            <mat-option [value]="null">Eigenes Gefäß (kein gemeinsamer Topf)</mat-option>
            @for (c of containers(); track c.id) {
              <mat-option [value]="c.id">
                {{ c.name }}{{ c.locationName ? ' (' + c.locationName + ')' : '' }}
              </mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Substrat (bei eigenem Gefäß)</mat-label>
          <mat-select formControlName="substrateType">
            @for (option of substrateOptions; track option.value) {
              <mat-option [value]="option.value">{{ option.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>Substratnotiz (optional)</mat-label>
          <input matInput formControlName="substrateNotes" placeholder="z. B. Pinienrinde + Perlit" maxlength="2000" />
        </mat-form-field>

        <div class="ps-form-grid__full">
          <mat-checkbox formControlName="hasMossPole" (change)="onMossPoleToggle($event.checked)">
            Pflanze hat einen eigenen Moosstab (getrennter Gieß- & Kontrollzyklus)
          </mat-checkbox>
        </div>

        @if (form.controls.hasMossPole.value) {
          <mat-form-field appearance="outline">
            <mat-label>Moosstab-Substrat</mat-label>
            <mat-select formControlName="mossPoleSubstrateType">
              @for (opt of mossPoleSubstrateOptions; track opt.value) {
                <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>Moosstab-Kontrollintervall (Tage, 1–60)</mat-label>
            <input matInput type="number" step="1" min="1" max="60" formControlName="mossPoleCheckIntervalDays" placeholder="Standard: 3" />
            @if (form.controls.mossPoleCheckIntervalDays.invalid) {
              <mat-error>Bitte ganze Zahl zwischen 1 und 60 Tagen angeben (oder leer lassen).</mat-error>
            }
          </mat-form-field>
        }

        <mat-form-field appearance="outline" class="ps-form-grid__full">
          <mat-label>Notizen (optional)</mat-label>
          <textarea matInput formControlName="notes" rows="3" maxlength="2000"></textarea>
        </mat-form-field>

        @if (form.touched && form.hasError('missingName')) {
          <p class="ps-validation-error" role="alert">
            Bitte gib mindestens einen Spitznamen, Trivialnamen, botanischen Namen oder ein Artprofil an.
          </p>
        }
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Abbrechen</button>
        <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">
          {{ isEdit ? 'Speichern' : 'Anlegen' }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: [`
    .ps-form-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
      gap: 0.5rem 0.9rem;
      padding-top: 0.4rem;
    }

    .ps-form-hint,
    .ps-form-grid__full,
    .ps-validation-error {
      grid-column: 1 / -1;
    }

    .ps-form-hint {
      margin: 0 0 0.4rem;
      font-size: 0.875rem;
      color: var(--ps-text-muted);
    }

    .ps-validation-error {
      margin: 0;
      font-size: 0.85rem;
      color: var(--ps-danger-fg);
    }
  `]
})
export class PlantFormDialogComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(PlantApiService);
  private readonly dialogRef = inject(MatDialogRef<PlantFormDialogComponent, UpsertPlantRequest>);
  private readonly data = inject<PlantFormDialogData | null>(MAT_DIALOG_DATA, { optional: true });

  readonly isEdit = Boolean(this.data?.plant);
  readonly substrateOptions = SUBSTRATE_OPTIONS;
  readonly mossPoleSubstrateOptions = SUBSTRATE_OPTIONS.filter((opt) => opt.value !== 'Unknown');
  readonly speciesProfiles = signal<SpeciesProfile[]>([]);
  readonly containers = signal<PlantContainer[]>([]);

  readonly form = this.fb.group(
    {
      speciesProfileId: [this.data?.plant?.speciesProfileId ?? (null as string | null)],
      containerId: [this.data?.plant?.containerId ?? (null as string | null)],
      nickname: [this.data?.plant?.nickname ?? ''],
      commonName: [this.data?.plant?.commonName ?? ''],
      speciesName: [this.data?.plant?.speciesName ?? ''],
      locationName: [this.data?.plant?.locationName ?? ''],
      substrateType: [this.data?.plant?.substrateType ?? ('Unknown' as SubstrateType)],
      substrateNotes: [this.data?.plant?.substrateNotes ?? ''],
      hasMossPole: [this.data?.plant?.hasMossPole ?? false],
      mossPoleSubstrateType: [this.data?.plant?.mossPoleSubstrateType ?? ('SphagnumMoss' as SubstrateType)],
      mossPoleCheckIntervalDays: [
        this.data?.plant?.mossPoleCheckIntervalDays ?? (null as number | null),
        [Validators.min(1), Validators.max(60), Validators.pattern(/^\d+$/)]
      ],
      notes: [this.data?.plant?.notes ?? '']
    },
    { validators: [atLeastOneNameValidator] }
  );

  ngOnInit(): void {
    this.api.searchSpeciesProfiles().subscribe({
      next: (profiles) => this.speciesProfiles.set(profiles),
      error: () => {
        // Non-blocking
      }
    });

    this.api.listContainers().subscribe({
      next: (containers) => this.containers.set(containers),
      error: () => {
        // Non-blocking
      }
    });
  }

  onMossPoleToggle(enabled: boolean): void {
    if (!enabled) {
      this.form.controls.mossPoleCheckIntervalDays.setValue(null);
      this.form.controls.mossPoleCheckIntervalDays.markAsPristine();
      this.form.controls.mossPoleCheckIntervalDays.updateValueAndValidity();
    } else if (this.form.controls.mossPoleSubstrateType.value === 'Unknown') {
      this.form.controls.mossPoleSubstrateType.setValue('SphagnumMoss');
    }
  }

  onSpeciesSelected(profileId: string | null): void {
    if (!profileId) {
      return;
    }

    const match = this.speciesProfiles().find((p) => p.id === profileId);
    if (!match) {
      return;
    }

    if (!this.form.controls.speciesName.value?.trim()) {
      this.form.controls.speciesName.setValue(match.botanicalName);
    }
    if (!this.form.controls.commonName.value?.trim() && match.commonNameDe) {
      this.form.controls.commonName.setValue(match.commonNameDe);
    }
    if (this.form.controls.substrateType.value === 'Unknown' && match.preferredSubstrateType) {
      this.form.controls.substrateType.setValue(match.preferredSubstrateType);
    }
  }

  submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const mossPoleIntervalRaw = raw.mossPoleCheckIntervalDays;
    const mossPoleCheckIntervalDays =
      raw.hasMossPole &&
      mossPoleIntervalRaw !== null &&
      mossPoleIntervalRaw !== undefined &&
      String(mossPoleIntervalRaw) !== ''
        ? Number(mossPoleIntervalRaw)
        : null;

    this.dialogRef.close({
      nickname: raw.nickname?.trim() || null,
      commonName: raw.commonName?.trim() || null,
      speciesName: raw.speciesName?.trim() || null,
      locationName: raw.locationName?.trim() || null,
      substrateType: raw.substrateType ?? 'Unknown',
      substrateNotes: raw.substrateNotes?.trim() || null,
      notes: raw.notes?.trim() || null,
      speciesProfileId: raw.speciesProfileId ?? null,
      containerId: raw.containerId ?? null,
      hasMossPole: Boolean(raw.hasMossPole),
      mossPoleSubstrateType: raw.hasMossPole ? (raw.mossPoleSubstrateType ?? 'SphagnumMoss') : 'SphagnumMoss',
      mossPoleCheckIntervalDays
    });
  }
}
