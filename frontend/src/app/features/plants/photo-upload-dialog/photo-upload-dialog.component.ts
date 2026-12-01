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
  formatBytes,
  formatCareEventTypeLabel
} from '../../../core/models/plant.models';

export interface PhotoUploadDialogData {
  plantLabel: string;
  careEvents: CareEvent[];
}

export interface PhotoUploadDialogResult {
  file: File;
  capturedAtUtc: string | null;
  careEventId: string | null;
  notes: string | null;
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
    ReactiveFormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatButtonModule,
    MatIconModule
  ],
  template: `
    <h2 mat-dialog-title>Foto hochladen – {{ data.plantLabel }}</h2>

    <form [formGroup]="form" (ngSubmit)="submit()">
      <mat-dialog-content class="ps-upload-form">
        <div class="ps-file-picker">
          <input
            #fileInput
            type="file"
            accept="image/jpeg,image/png,image/webp"
            class="ps-visually-hidden"
            (change)="onFileSelected($event)" />
          <button mat-stroked-button color="primary" type="button" (click)="fileInput.click()">
            <mat-icon>add_a_photo</mat-icon>
            Bilddatei auswählen (JPEG, PNG, WebP)
          </button>

          @if (selectedFile(); as file) {
            <span class="ps-file-meta">{{ file.name }} ({{ formatBytes(file.size) }})</span>
          }
        </div>

        @if (previewUrl(); as url) {
          <div class="ps-preview-wrap">
            <img [src]="url" alt="Vorschau des ausgewählten Fotos" class="ps-preview-img" />
          </div>
        }

        <mat-form-field appearance="outline">
          <mat-label>Aufnahmezeitpunkt (optional, Standard: jetzt)</mat-label>
          <input matInput type="datetime-local" formControlName="capturedAtLocal" />
          @if (form.controls.capturedAtLocal.hasError('futureDate')) {
            <mat-error>Der Aufnahmezeitpunkt darf nicht in der Zukunft liegen.</mat-error>
          } @else if (form.controls.capturedAtLocal.hasError('invalidDate')) {
            <mat-error>Bitte einen gültigen Zeitpunkt angeben.</mat-error>
          }
        </mat-form-field>

        @if (data.careEvents.length > 0) {
          <mat-form-field appearance="outline">
            <mat-label>Mit Pflegeereignis verknüpfen (optional)</mat-label>
            <mat-select formControlName="careEventId">
              <mat-option [value]="null">Keine Verknüpfung</mat-option>
              @for (ev of data.careEvents.slice(0, 20); track ev.id) {
                <mat-option [value]="ev.id">
                  {{ formatCareEventType(ev.eventType, ev.customEventLabel) }} · {{ ev.occurredAtUtc.slice(0, 10) }}
                </mat-option>
              }
            </mat-select>
          </mat-form-field>
        }

        <mat-form-field appearance="outline">
          <mat-label>Notiz zum Foto (optional)</mat-label>
          <textarea
            matInput
            rows="2"
            formControlName="notes"
            maxlength="2000"
            placeholder="z. B. neues Blatt, nach dem Umtopfen, Blattflecken beobachten"></textarea>
        </mat-form-field>
      </mat-dialog-content>

      <mat-dialog-actions align="end">
        <button mat-button type="button" mat-dialog-close>Abbrechen</button>
        <button mat-flat-button color="primary" type="submit" [disabled]="!selectedFile() || form.invalid">
          Foto speichern
        </button>
      </mat-dialog-actions>
    </form>
  `,
  styles: [`
    .ps-upload-form {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
      min-width: min(460px, 88vw);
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

  readonly selectedFile = signal<File | null>(null);
  readonly previewUrl = signal<string | null>(null);

  readonly formatBytes = formatBytes;
  readonly formatCareEventType = formatCareEventTypeLabel;

  readonly form = this.fb.group({
    capturedAtLocal: ['', notInFutureValidator],
    careEventId: [null as string | null],
    notes: ['', Validators.maxLength(2000)]
  });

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
    const file = this.selectedFile();
    if (!file || this.form.invalid) {
      return;
    }

    const raw = this.form.getRawValue();
    const capturedAtUtc = raw.capturedAtLocal?.trim()
      ? new Date(raw.capturedAtLocal.trim()).toISOString()
      : null;

    this.dialogRef.close({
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
