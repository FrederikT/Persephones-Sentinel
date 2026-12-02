import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { PlantPhoto } from '../../../core/models/plant.models';
import { I18nService } from '../../../core/services/i18n.service';

export interface PhotoCompareDialogData {
  plantLabel: string;
  photos: PlantPhoto[];
}

@Component({
  selector: 'ps-photo-compare-dialog',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    MatDialogModule,
    MatFormFieldModule,
    MatSelectModule,
    MatButtonModule
  ],
  template: `
    <h2 mat-dialog-title>{{ i18n.tx('Vorher-Nachher-Vergleich', 'Before & After Comparison') }} – {{ data.plantLabel }}</h2>

    <mat-dialog-content class="ps-compare-content">
      <p class="ps-compare-intro">
        {{ i18n.tx('Wähle zwei beliebige Fotos aus der chronologischen Galerie zum direkten visuellen Vergleich aus.', 'Select any two photos from the chronological gallery for side-by-side comparison.') }}
      </p>

      <div class="ps-compare-grid">
        <div class="ps-compare-pane">
          <mat-form-field appearance="outline" class="ps-full-width">
            <mat-label>{{ i18n.tx('Vorher (Foto A)', 'Before (Photo A)') }}</mat-label>
            <mat-select [ngModel]="leftPhotoId()" (ngModelChange)="leftPhotoId.set($event)">
              @for (p of data.photos; track p.id) {
                <mat-option [value]="p.id">
                  {{ p.capturedAtUtc | date:'dd.MM.yyyy, HH:mm' }} {{ p.notes ? '· ' + p.notes : '' }}
                </mat-option>
              }
            </mat-select>
          </mat-form-field>

          @if (leftPhoto(); as lp) {
            <figure class="ps-compare-figure">
              <img [src]="lp.originalUrl" [alt]="lp.capturedAtUtc" />
              <figcaption>
                <strong>{{ i18n.tx('Aufnahme:', 'Captured:') }} {{ lp.capturedAtUtc | date:'dd.MM.yyyy, HH:mm' }}</strong>
                <div class="ps-compare-meta">
                  Upload: {{ lp.uploadedAtUtc | date:'dd.MM.yyyy, HH:mm' }}
                  @if (lp.widthPx && lp.heightPx) {
                    · {{ lp.widthPx }} × {{ lp.heightPx }} px
                  }
                </div>
                @if (lp.notes) {
                  <p>{{ lp.notes }}</p>
                }
              </figcaption>
            </figure>
          }
        </div>

        <div class="ps-compare-pane">
          <mat-form-field appearance="outline" class="ps-full-width">
            <mat-label>{{ i18n.tx('Nachher (Foto B)', 'After (Photo B)') }}</mat-label>
            <mat-select [ngModel]="rightPhotoId()" (ngModelChange)="rightPhotoId.set($event)">
              @for (p of data.photos; track p.id) {
                <mat-option [value]="p.id">
                  {{ p.capturedAtUtc | date:'dd.MM.yyyy, HH:mm' }} {{ p.notes ? '· ' + p.notes : '' }}
                </mat-option>
              }
            </mat-select>
          </mat-form-field>

          @if (rightPhoto(); as rp) {
            <figure class="ps-compare-figure">
              <img [src]="rp.originalUrl" [alt]="rp.capturedAtUtc" />
              <figcaption>
                <strong>{{ i18n.tx('Aufnahme:', 'Captured:') }} {{ rp.capturedAtUtc | date:'dd.MM.yyyy, HH:mm' }}</strong>
                <div class="ps-compare-meta">
                  Upload: {{ rp.uploadedAtUtc | date:'dd.MM.yyyy, HH:mm' }}
                  @if (rp.widthPx && rp.heightPx) {
                    · {{ rp.widthPx }} × {{ rp.heightPx }} px
                  }
                </div>
                @if (rp.notes) {
                  <p>{{ rp.notes }}</p>
                }
              </figcaption>
            </figure>
          }
        </div>
      </div>
    </mat-dialog-content>

    <mat-dialog-actions align="end">
      <button mat-flat-button color="primary" type="button" mat-dialog-close>{{ i18n.tx('Schließen', 'Close') }}</button>
    </mat-dialog-actions>
  `,
  styles: [`
    .ps-compare-content {
      width: 100%;
      min-width: 0;
    }

    .ps-compare-intro {
      margin: 0 0 0.75rem;
      font-size: 0.9rem;
      color: var(--ps-text-muted);
    }

    .ps-compare-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(260px, 100%), 1fr));
      gap: 1rem;
    }

    .ps-compare-meta {
      margin-top: 0.15rem;
      font-size: 0.78rem;
      color: var(--ps-text-muted);
    }

    .ps-full-width {
      width: 100%;
    }

    .ps-compare-figure {
      margin: 0;
      border: 1px solid var(--ps-border);
      border-radius: var(--ps-radius-sm);
      overflow: hidden;
      background: var(--ps-surface-subtle);

      img {
        display: block;
        width: 100%;
        max-height: 440px;
        object-fit: contain;
        background: #00000012;
      }

      figcaption {
        padding: 0.65rem 0.8rem;
        font-size: 0.85rem;

        p {
          margin: 0.3rem 0 0;
          color: var(--ps-text-muted);
        }
      }
    }
  `]
})
export class PhotoCompareDialogComponent {
  readonly data = inject<PhotoCompareDialogData>(MAT_DIALOG_DATA);
  readonly i18n = inject(I18nService);

  // Default: oldest on left ("Vorher"), newest on right ("Nachher")
  readonly leftPhotoId = signal<string>(
    this.data.photos[this.data.photos.length - 1]?.id ?? ''
  );
  readonly rightPhotoId = signal<string>(
    this.data.photos[0]?.id ?? ''
  );

  readonly leftPhoto = computed(() =>
    this.data.photos.find((p) => p.id === this.leftPhotoId()) ?? null
  );
  readonly rightPhoto = computed(() =>
    this.data.photos.find((p) => p.id === this.rightPhotoId()) ?? null
  );
}
