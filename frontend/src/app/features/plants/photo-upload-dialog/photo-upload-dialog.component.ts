import { DatePipe } from '@angular/common';
import { Component, OnDestroy, inject, signal } from '@angular/core';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import {
  CareEvent,
  PlantPhoto,
  formatBytes
} from '../../../core/models/plant.models';
import { I18nService } from '../../../core/services/i18n.service';

export interface PhotoUploadDialogData {
  plantLabel: string;
  careEvents: CareEvent[];
  maxUploadSizeMb?: number;
  existingPhoto?: PlantPhoto;
}

export interface PhotoUploadDialogResult {
  mode: 'upload' | 'edit';
  photoId?: string;
  file?: File;
  capturedAtUtc: string | null;
  careEventId: string | null;
  notes: string | null;
}

function toLocalDateTimeInput(isoUtc: string | undefined): string {
  if (!isoUtc) {
    return '';
  }
  const date = new Date(isoUtc);
  if (Number.isNaN(date.getTime())) {
    return '';
  }
  const pad = (n: number) => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}T${pad(date.getHours())}:${pad(date.getMinutes())}`;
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
  selector: 'ps-photo-upload-dialog',
  standalone: true,
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule,
    MatIconModule
  ],
  template: `
    <h2 mat-dialog-title>
      {{ isEdit ? i18n.tx('Foto-Metadaten bearbeiten', 'Edit photo metadata') : i18n.tx('Foto hochladen', 'Upload photo') }} – {{ data.plantLabel }}
    </h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-upload-form">
        @if (!isEdit) {
          <div class="ps-file-picker">
            <input
              #fileInput
              type="file"
              accept="image/jpeg,image/png,image/webp"
              class="ps-visually-hidden"
              (change)="onFileSelected($event)" />
            <button mat-stroked-button color="primary" type="button" (click)="fileInput.click()">
              <mat-icon>add_a_photo</mat-icon>
              {{ i18n.tx('Bilddatei auswählen (JPEG, PNG, WebP)', 'Select image (JPEG, PNG, WebP)') }}
            </button>

            @if (selectedFile(); as file) {
              <span class="ps-file-meta">{{ file.name }} ({{ formatBytes(file.size) }})</span>
            } @else if (data.maxUploadSizeMb) {
              <span class="ps-file-meta">{{ i18n.tx('Max.', 'Max.') }} {{ data.maxUploadSizeMb }} MB {{ i18n.tx('je Datei', 'per file') }}</span>
            }
          </div>

          @if (fileTooLarge()) {
            <p class="ps-upload-error" role="alert">
              {{ i18n.tx('Die ausgewählte Datei überschreitet das Limit von', 'The selected file exceeds the limit of') }} {{ data.maxUploadSizeMb }} MB.
            </p>
          }

          @if (previewUrl(); as url) {
            <div class="ps-preview-wrap">
              <img [src]="url" [alt]="i18n.tx('Vorschau des ausgewählten Fotos', 'Preview of selected photo')" class="ps-preview-img" />
            </div>
          }
        }

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Aufnahmezeitpunkt (optional, Standard: jetzt)', 'Captured timestamp (optional, default: now)') }}</mat-label>
          <input matInput type="datetime-local" formControlName="capturedAtLocal" />
          @if (form.controls.capturedAtLocal.hasError('futureDate')) {
            <mat-error>{{ i18n.tx('Der Aufnahmezeitpunkt darf nicht in der Zukunft liegen.', 'Captured timestamp cannot be in the future.') }}</mat-error>
          } @else if (form.controls.capturedAtLocal.hasError('invalidDate')) {
            <mat-error>{{ i18n.tx('Bitte einen gültigen Zeitpunkt angeben.', 'Please enter a valid timestamp.') }}</mat-error>
          }
        </mat-form-field>

        @if (data.careEvents.length > 0) {
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Mit Pflegeereignis verknüpfen (optional)', 'Link to care event (optional)') }}</mat-label>
            <mat-select formControlName="careEventId">
              <mat-option [value]="null">{{ i18n.tx('Keine Verknüpfung', 'No link') }}</mat-option>
              @for (ev of data.careEvents.slice(0, 20); track ev.id) {
                <mat-option [value]="ev.id">
                  {{ i18n.formatCareEventType(ev.eventType, ev.customEventLabel) }} · {{ ev.occurredAtUtc | date:'dd.MM.yyyy' }}
                </mat-option>
              }
            </mat-select>
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>{{ i18n.tx('Notiz zum Foto (optional)', 'Photo notes (optional)') }}</mat-label>
          <textarea
            matInput
            rows="2"
            formControlName="notes"
            maxlength="2000"
            [placeholder]="i18n.tx('z. B. neues Blatt, nach dem Umtopfen, Blattflecken beobachten', 'e.g. new leaf, after repotting, monitor leaf spots')"></textarea>
        </mat-form-field>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>{{ i18n.tx('Abbrechen', 'Cancel') }}</button>
        <button
          mat-flat-button
          color="primary"
          type="submit"
          [disabled]="(!isEdit && (!selectedFile() || fileTooLarge())) || form.invalid">
          {{ isEdit ? i18n.tx('Änderungen speichern', 'Save changes') : i18n.tx('Foto speichern', 'Save photo') }}
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: [`
    .ps-upload-form {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
      width: 100%;
      min-width: 0;
      padding-top: 0.25rem;
    }

    .ps-visually-hidden {
      position: absolute;
      width: 1px;
      height: 1px;
      overflow: hidden;
      clip: rect(0 0 0 0);
      white-space: nowrap;
    }

    .ps-file-picker {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.65rem;
    }

    .ps-file-meta {
      font-size: 0.85rem;
      color: var(--ps-text-muted);
    }

    .ps-upload-error {
      margin: 0;
      font-size: 0.85rem;
      color: var(--ps-danger-fg);
    }

    .ps-preview-wrap {
      border-radius: var(--ps-radius-sm);
      overflow: hidden;
      border: 1px solid var(--ps-border);
      background: var(--ps-surface-subtle);
      max-height: 220px;
      display: flex;
      justify-content: center;
    }

    .ps-preview-img {
      max-width: 100%;
      max-height: 220px;
      object-fit: contain;
    }
  `]
})
export class PhotoUploadDialogComponent implements OnDestroy {
  private readonly fb = inject(FormBuilder);
  private readonly dialogRef = inject(MatDialogRef<PhotoUploadDialogComponent, PhotoUploadDialogResult>);
  readonly data = inject<PhotoUploadDialogData>(MAT_DIALOG_DATA);
  readonly i18n = inject(I18nService);

  readonly isEdit = Boolean(this.data.existingPhoto);
  readonly selectedFile = signal<File | null>(null);
  readonly previewUrl = signal<string | null>(null);

  readonly formatBytes = formatBytes;

  readonly form = this.fb.group({
    capturedAtLocal: [toLocalDateTimeInput(this.data.existingPhoto?.capturedAtUtc), notInFutureValidator],
    careEventId: [this.data.existingPhoto?.careEventId ?? (null as string | null)],
    notes: [this.data.existingPhoto?.notes ?? '', Validators.maxLength(2000)]
  });

  fileTooLarge(): boolean {
    const file = this.selectedFile();
    const maxMb = this.data.maxUploadSizeMb;
    if (!file || !maxMb) {
      return false;
    }
    return file.size > maxMb * 1024 * 1024;
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    this.revokePreview();
    this.selectedFile.set(file);

    if (file) {
      this.previewUrl.set(URL.createObjectURL(file));
    }
  }

  submit(): void {
    if (this.form.invalid) {
      return;
    }

    const raw = this.form.getRawValue();
    const capturedAtUtc = raw.capturedAtLocal?.trim()
      ? new Date(raw.capturedAtLocal.trim()).toISOString()
      : null;

    if (this.isEdit && this.data.existingPhoto) {
      this.dialogRef.close({
        mode: 'edit',
        photoId: this.data.existingPhoto.id,
        capturedAtUtc,
        careEventId: raw.careEventId ?? null,
        notes: raw.notes?.trim() || null
      });
      return;
    }

    const file = this.selectedFile();
    if (!file || this.fileTooLarge()) {
      return;
    }

    this.dialogRef.close({
      mode: 'upload',
      file,
      capturedAtUtc,
      careEventId: raw.careEventId ?? null,
      notes: raw.notes?.trim() || null
    });
  }

  ngOnDestroy(): void {
    this.revokePreview();
  }

  private revokePreview(): void {
    const url = this.previewUrl();
    if (url) {
      URL.revokeObjectURL(url);
      this.previewUrl.set(null);
    }
  }
}
