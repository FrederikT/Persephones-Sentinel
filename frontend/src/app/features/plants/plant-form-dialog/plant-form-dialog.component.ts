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
  SpeciesProfile,
  SubstrateType,
  UpsertPlantRequest
} from '../../../core/models/plant.models';
import { I18nService } from '../../../core/services/i18n.service';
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
    <h2 mat-dialog-title>{{ isEdit ? i18n.tx('Pflanze bearbeiten', 'Edit plant') : i18n.tx('Neue Pflanze anlegen', 'Add new plant') }}</h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-form-grid">
        <p class="ps-form-hint">
          {{ i18n.tx('Wähle optional ein lokales Artprofil oder lege die Pflanze auch ohne vollständige Artbestimmung an.', 'Optionally select a local species profile, or add the plant without full species identification.') }}
        </p>

        <mat-form-field appearance="outline" class="ps-form-grid__full">
          <mat-label>{{ i18n.tx('Artprofil aus lokaler Bibliothek (optional)', 'Species profile from local catalog (optional)') }}</mat-label>
          <mat-select formControlName="speciesProfileId" (selectionChange)="onSpeciesSelected($event.value)">
            <mat-option [value]="null">{{ i18n.tx('Kein Artprofil / Unbekannt', 'No species profile / Unknown') }}</mat-option>
            @for (profile of speciesProfiles(); track profile.id) {
              <mat-option [value]="profile.id">
                {{ profile.commonNameDe ? profile.commonNameDe + ' – ' : '' }}{{ profile.botanicalName }}
              </mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Spitzname (optional)', 'Nickname (optional)') }}</mat-label>
          <input matInput formControlName="nickname" [placeholder]="i18n.tx('z. B. Alfons', 'e.g. Alfons')" maxlength="120" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Trivialname (optional)', 'Common name (optional)') }}</mat-label>
          <input matInput formControlName="commonName" [placeholder]="i18n.tx('z. B. Fensterblatt', 'e.g. Swiss cheese plant')" maxlength="120" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Botanischer Name (optional)', 'Botanical name (optional)') }}</mat-label>
          <input matInput formControlName="speciesName" [placeholder]="i18n.tx('z. B. Monstera deliciosa', 'e.g. Monstera deliciosa')" maxlength="120" />
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Raum / Standort (optional)', 'Room / Location (optional)') }}</mat-label>
          <input matInput formControlName="locationName" [placeholder]="i18n.tx('z. B. Wohnzimmer', 'e.g. Living room')" maxlength="100" />
        </mat-form-field>

        <mat-form-field appearance="outline" class="ps-form-grid__full">
          <mat-label>{{ i18n.tx('Gemeinsames Pflanzgefäß (optional)', 'Shared container (optional)') }}</mat-label>
          <mat-select formControlName="containerId">
            <mat-option [value]="null">{{ i18n.tx('Eigenes Gefäß (kein gemeinsamer Topf)', 'Own pot (no shared container)') }}</mat-option>
            @for (c of containers(); track c.id) {
              <mat-option [value]="c.id">
                {{ c.name }}{{ c.locationName ? ' (' + c.locationName + ')' : '' }}
              </mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Substrat (bei eigenem Gefäß)', 'Substrate (for own pot)') }}</mat-label>
          <mat-select formControlName="substrateType">
            @for (option of i18n.substrateOptions(); track option.value) {
              <mat-option [value]="option.value">{{ option.label }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Substratnotiz (optional)', 'Substrate notes (optional)') }}</mat-label>
          <input matInput formControlName="substrateNotes" [placeholder]="i18n.tx('z. B. Pinienrinde + Perlit', 'e.g. pine bark + perlite')" maxlength="2000" />
        </mat-form-field>

        <div class="ps-form-grid__full">
          <mat-checkbox formControlName="hasMossPole" (change)="onMossPoleToggle($event.checked)">
            {{ i18n.tx('Pflanze hat einen eigenen Moosstab (getrennter Gieß- & Kontrollzyklus)', 'Plant has its own moss pole (separate watering & check cycle)') }}
          </mat-checkbox>
        </div>

        @if (form.controls.hasMossPole.value) {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Moosstab-Substrat', 'Moss pole substrate') }}</mat-label>
            <mat-select formControlName="mossPoleSubstrateType">
              @for (opt of mossPoleSubstrateOptions(); track opt.value) {
                <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Moosstab-Kontrollintervall (Tage, 1–60)', 'Moss pole check interval (days, 1–60)') }}</mat-label>
            <input matInput type="number" step="1" min="1" max="60" formControlName="mossPoleCheckIntervalDays" [placeholder]="i18n.tx('Standard: 3', 'Default: 3')" />
            @if (form.controls.mossPoleCheckIntervalDays.invalid) {
              <mat-error>{{ i18n.tx('Bitte ganze Zahl zwischen 1 und 60 Tagen angeben (oder leer lassen).', 'Enter a whole number between 1 and 60 days (or leave blank).') }}</mat-error>
            }
          </mat-form-field>
        }

        <mat-form-field appearance="outline" class="ps-form-grid__full">
          <mat-label>{{ i18n.tx('Notizen (optional)', 'Notes (optional)') }}</mat-label>
          <textarea matInput formControlName="notes" rows="3" maxlength="2000"></textarea>
        </mat-form-field>

        @if (form.touched && form.hasError('missingName')) {
          <p class="ps-validation-error" role="alert">
            {{ i18n.tx('Bitte gib mindestens einen Spitznamen, Trivialnamen, botanischen Namen oder ein Artprofil an.', 'Please provide at least a nickname, common name, botanical name, or species profile.') }}
          </p>
        }
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ i18n.tx('Abbrechen', 'Cancel') }}</button>
        <button mat-flat-button color="primary" type="submit" [disabled]="form.invalid">
          {{ isEdit ? i18n.tx('Speichern', 'Save') : i18n.tx('Anlegen', 'Create') }}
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
  readonly i18n = inject(I18nService);

  readonly isEdit = Boolean(this.data?.plant);
  mossPoleSubstrateOptions() {
    return this.i18n.substrateOptions().filter((opt) => opt.value !== 'Unknown');
  }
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
