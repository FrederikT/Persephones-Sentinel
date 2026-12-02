import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  CareEvent,
  CareTarget,
  PhotoStorageSummary,
  PlantDetail,
  PlantPhoto,
  formatActionLabel,
  formatBytes,
  formatCareEventTypeLabel,
  formatCareTargetLabel,
  formatGrowthPhaseLabel,
  formatMoisturePreferenceLabel,
  formatMoistureStatusLabel,
  formatSensorFreshnessLabel,
  formatSensorSuitabilityLabel,
  formatSubstrateLabel
} from '../../../core/models/plant.models';
import { I18nService } from '../../../core/services/i18n.service';
import { PlantApiService } from '../../../core/services/plant-api.service';
import {
  CareEventDialogComponent,
  CareEventDialogResult
} from '../care-event-dialog/care-event-dialog.component';
import { ManualCheckDialogComponent } from '../manual-check-dialog/manual-check-dialog.component';
import { PhotoCompareDialogComponent } from '../photo-compare-dialog/photo-compare-dialog.component';
import {
  PhotoUploadDialogComponent,
  PhotoUploadDialogResult
} from '../photo-upload-dialog/photo-upload-dialog.component';
import { PlantFormDialogComponent } from '../plant-form-dialog/plant-form-dialog.component';
import { ProfileOverrideDialogComponent } from '../profile-override-dialog/profile-override-dialog.component';
import { WateringDialogComponent } from '../watering-dialog/watering-dialog.component';

@Component({
  selector: 'ps-plant-detail',
  standalone: true,
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatDialogModule,
    MatIconModule,
    MatProgressSpinnerModule,
    MatSnackBarModule
  ],
  template: `
    <div class="ps-back-row">
      <a mat-button routerLink="/">
        <mat-icon>arrow_back</mat-icon>
        {{ i18n.t('detail.back') }}
      </a>
    </div>

    @if (errorMessage()) {
      <div class="ps-error-banner" role="alert">
        <span>{{ errorMessage() }}</span>
        <button mat-stroked-button type="button" (click)="loadPlant()">{{ i18n.t('plants.retry') }}</button>
      </div>
    }

    @if (loading()) {
      <div class="ps-detail-loading">
        <mat-spinner diameter="36" />
        <p>{{ i18n.t('detail.loading') }}</p>
      </div>
    } @else if (plant(); as p) {
      @if (p.assessment.containerConflict?.hasConflict) {
        <div class="ps-error-banner" role="alert">
          <span>
            <strong>{{ i18n.t('plants.containerConflict') }}:</strong> {{ i18n.localizeServerText(p.assessment.containerConflict?.conflictSummary) }}
          </span>
        </div>
      }

      <section class="ps-detail-hero ps-card">
        <div class="ps-detail-hero__top">
          <div>
            <h1 class="ps-detail-title">{{ p.primaryLabel }}</h1>
            @if (p.secondaryLabel) {
              <p class="ps-detail-subtitle">{{ p.secondaryLabel }}</p>
            }
          </div>

          <div class="ps-detail-hero__badges">
            <span
              class="ps-badge"
              [class.ps-badge--unknown]="p.assessment.moistureStatus === 'Unknown'"
              [class.ps-badge--check]="p.assessment.moistureStatus === 'Dry' || p.assessment.moistureStatus === 'TooWet'"
              [class.ps-badge--ok]="p.assessment.moistureStatus === 'Optimal' || p.assessment.moistureStatus === 'Moist' || p.assessment.moistureStatus === 'SlightlyMoist'">
              {{ i18n.formatMoistureStatus(p.assessment.moistureStatus) }}
            </span>
            @if (p.isArchived) {
              <span class="ps-badge ps-badge--archived">{{ i18n.t('plants.archivedBadge') }}</span>
            } @else {
              <span
                class="ps-badge"
                [class.ps-badge--check]="p.assessment.recommendedAction === 'CheckMoisture' || p.assessment.recommendedAction === 'Water' || p.assessment.recommendedAction === 'HoldWatering'"
                [class.ps-badge--ok]="p.assessment.recommendedAction === 'None'">
                {{ i18n.formatAction(p.assessment.recommendedAction) }}
              </span>
            }
          </div>
        </div>

        <div class="ps-assessment-box">
          <strong>{{ i18n.tx('Einschätzung', 'Assessment') }} ({{ i18n.localizeServerText(p.assessment.dataBasisLabel) }}):</strong>
          <p>{{ i18n.localizeServerText(p.assessment.recommendationReason) }}</p>
          @if (p.assessment.fertilizingStatusNote) {
            <p class="ps-assessment-box__fert">
              <mat-icon aria-hidden="true">eco</mat-icon>
              {{ i18n.localizeServerText(p.assessment.fertilizingStatusNote) }}
            </p>
          }
          <p class="ps-assessment-box__hint">
            <mat-icon aria-hidden="true">info</mat-icon>
            {{ i18n.localizeServerText(p.assessment.sensorSuitabilityWarning) || i18n.formatSensorSuitability(p.assessment.substrateSensorSuitability) }}
          </p>
          @if (p.activeSensor; as sensor) {
            <p class="ps-assessment-box__hint">
              <mat-icon aria-hidden="true">sensors</mat-icon>
              Sensor „{{ sensor.displayName }}“: {{ i18n.formatSensorFreshness(p.assessment.sensorFreshness) }}
              @if (sensor.latestMoistureMeasurement; as latest) {
                · {{ i18n.tx('Rohwert', 'Raw value') }} {{ latest.rawValue }} {{ latest.unit }}
                · {{ p.assessment.isSensorCalibrated ? i18n.tx('kalibriert', 'calibrated') : (latest.valueKind === 'Calibrated' ? i18n.tx('geräteseitig skaliert', 'device-scaled') : i18n.tx('unkalibriert', 'uncalibrated')) }}
                · {{ i18n.tx('Stand', 'As of') }} {{ latest.observedAtUtc | date:'dd.MM.yyyy, HH:mm' }}
              }
            </p>
          }
          @if (p.assessment.adaptiveInterval?.explanation; as adaptiveHint) {
            <p class="ps-assessment-box__hint">
              <mat-icon aria-hidden="true">auto_graph</mat-icon>
              {{ adaptiveHint }}
            </p>
          }
        </div>

        <div class="ps-detail-actions">
          @if (!p.isArchived) {
            <button mat-flat-button color="primary" type="button" [disabled]="busy()" (click)="quickWater(p)">
              <mat-icon>water_drop</mat-icon>
              {{ i18n.tx('Jetzt gegossen', 'Watered now') }}
            </button>
            <button mat-stroked-button color="primary" type="button" [disabled]="busy()" (click)="openManualCheckDialog(p)">
              <mat-icon>opacity</mat-icon>
              {{ i18n.tx('Feuchtigkeit prüfen', 'Check moisture') }}
            </button>
            <button mat-stroked-button color="primary" type="button" [disabled]="busy()" (click)="openCareEventDialog(p)">
              <mat-icon>event_note</mat-icon>
              {{ i18n.tx('Pflege / Düngen / Umtopfen', 'Care / Fertilize / Repot') }}
            </button>
            <button mat-stroked-button type="button" [disabled]="busy()" (click)="openWateringDialog(p)">
              <mat-icon>schedule</mat-icon>
              {{ i18n.tx('Gießen mit Details', 'Water with details') }}
            </button>
          }

          <button mat-stroked-button type="button" [disabled]="busy()" (click)="openOverrideDialog(p)">
            <mat-icon>tune</mat-icon>
            {{ i18n.tx('Profil individuell anpassen', 'Customize profile') }}
          </button>

          <button mat-stroked-button type="button" [disabled]="busy()" (click)="openEditDialog(p)">
            <mat-icon>edit</mat-icon>
            {{ i18n.tx('Bearbeiten', 'Edit') }}
          </button>

          @if (p.isArchived) {
            <button mat-stroked-button type="button" [disabled]="busy()" (click)="restorePlant(p)">
              <mat-icon>unarchive</mat-icon>
              {{ i18n.tx('Wiederherstellen', 'Restore') }}
            </button>
          } @else {
            <button mat-button type="button" [disabled]="busy()" (click)="archivePlant(p)">
              <mat-icon>archive</mat-icon>
              {{ i18n.tx('Archivieren', 'Archive') }}
            </button>
          }
        </div>
      </section>

      @if (p.hasMossPole && p.assessment.mossPole; as mp) {
        <section class="ps-detail-hero ps-card ps-mosspole-card" [attr.aria-label]="i18n.tx('Moosstab-Status', 'Moss pole status')">
          <div class="ps-detail-hero__top">
            <div>
              <h2 class="ps-mosspole-title">{{ i18n.tx('Moosstab', 'Moss pole') }}</h2>
              <p class="ps-detail-subtitle">
                {{ i18n.formatSubstrate(mp.substrateType) }}
                @if (mp.checkIntervalDays) {
                  · {{ i18n.tx('Kontrolle alle', 'Check every') }} {{ mp.checkIntervalDays }} {{ i18n.tx('Tage', 'days') }}
                }
              </p>
            </div>

            <div class="ps-detail-hero__badges">
              <span
                class="ps-badge"
                [class.ps-badge--unknown]="mp.moistureStatus === 'Unknown'"
                [class.ps-badge--check]="mp.moistureStatus === 'Dry' || mp.moistureStatus === 'TooWet'"
                [class.ps-badge--ok]="mp.moistureStatus === 'Optimal' || mp.moistureStatus === 'Moist' || mp.moistureStatus === 'SlightlyMoist'">
                {{ i18n.formatMoistureStatus(mp.moistureStatus) }}
              </span>
              @if (!p.isArchived) {
                <span
                  class="ps-badge"
                  [class.ps-badge--check]="mp.recommendedAction === 'CheckMoisture' || mp.recommendedAction === 'Water' || mp.recommendedAction === 'HoldWatering'"
                  [class.ps-badge--ok]="mp.recommendedAction === 'None'">
                  {{ i18n.formatAction(mp.recommendedAction) }}
                </span>
              }
            </div>
          </div>

          <div class="ps-assessment-box">
            <strong>{{ i18n.tx('Moosstab-Einschätzung', 'Moss pole assessment') }} ({{ i18n.localizeServerText(mp.dataBasisLabel) }}):</strong>
            <p>{{ i18n.localizeServerText(mp.recommendationReason) }}</p>
            <p class="ps-assessment-box__hint">
              <mat-icon aria-hidden="true">water_drop</mat-icon>
              @if (mp.lastWateredAtUtc) {
                {{ i18n.tx('Moosstab zuletzt gegossen:', 'Moss pole last watered:') }} {{ mp.lastWateredAtUtc | date:'dd.MM.yyyy, HH:mm' }}
              } @else {
                {{ i18n.tx('Moosstab noch nicht separat gegossen', 'Moss pole not watered separately yet') }}
              }
            </p>
          </div>

          @if (!p.isArchived) {
            <div class="ps-detail-actions">
              <button mat-flat-button color="primary" type="button" [disabled]="busy()" (click)="quickWater(p, 'MossPole')">
                <mat-icon>water_drop</mat-icon>
                {{ i18n.tx('Moosstab gegossen', 'Watered moss pole') }}
              </button>
              <button mat-stroked-button color="primary" type="button" [disabled]="busy()" (click)="openManualCheckDialog(p, 'MossPole')">
                <mat-icon>opacity</mat-icon>
                {{ i18n.tx('Moosstab prüfen', 'Check moss pole') }}
              </button>
              <button mat-stroked-button type="button" [disabled]="busy()" (click)="openWateringDialog(p, 'MossPole')">
                <mat-icon>schedule</mat-icon>
                {{ i18n.tx('Moosstab mit Details', 'Moss pole details') }}
              </button>
            </div>
          }
        </section>
      }

      <div class="ps-detail-columns">
        <section class="ps-card ps-detail-section">
          <h2>{{ i18n.tx('Stammdaten, Gefäß & Substrat', 'Details, Container & Substrate') }}</h2>
          <dl class="ps-meta-list">
            <div>
              <dt>{{ i18n.tx('Standort', 'Location') }}</dt>
              <dd>{{ p.locationName || i18n.tx('Nicht zugeordnet', 'Unassigned') }}</dd>
            </div>
            <div>
              <dt>{{ i18n.tx('Pflanzgefäß', 'Container') }}</dt>
              <dd>
                @if (p.containerName) {
                  {{ p.containerName }} ({{ i18n.tx('gemeinsames Gefäß – Substrat wird geteilt', 'shared container – substrate is shared') }})
                } @else {
                  {{ i18n.tx('Eigenes Gefäß', 'Own pot') }}
                }
              </dd>
            </div>
            <div>
              <dt>{{ i18n.tx('Effektives Substrat', 'Effective substrate') }}</dt>
              <dd>{{ i18n.formatSubstrate(p.effectiveSubstrateType) }}</dd>
            </div>
            @if (p.effectiveSubstrateNotes) {
              <div>
                <dt>{{ i18n.tx('Substratnotiz', 'Substrate notes') }}</dt>
                <dd>{{ p.effectiveSubstrateNotes }}</dd>
              </div>
            }
            <div>
              <dt>{{ i18n.tx('Zuletzt gegossen', 'Last watered') }}</dt>
              <dd>
                @if (p.assessment.lastWateredAtUtc) {
                  {{ p.assessment.lastWateredAtUtc | date:'dd.MM.yyyy, HH:mm' }}
                } @else {
                  {{ i18n.tx('Noch nicht protokolliert', 'Not logged yet') }}
                }
              </dd>
            </div>
            @if (p.notes) {
              <div>
                <dt>{{ i18n.tx('Notizen', 'Notes') }}</dt>
                <dd>{{ p.notes }}</dd>
              </div>
            }
          </dl>
        </section>

        <section class="ps-card ps-detail-section">
          <h2>{{ i18n.tx('Effektives Pflegeprofil', 'Effective Care Profile') }}</h2>
          <dl class="ps-meta-list">
            <div>
              <dt>{{ i18n.tx('Feuchtigkeitspräferenz', 'Moisture preference') }}</dt>
              <dd>
                {{ i18n.formatMoisturePreference(p.assessment.effectiveProfile.moisturePreference) }}
                @if (p.assessment.effectiveProfile.isMoisturePreferenceOverridden) {
                  <span class="ps-inline-tag">{{ i18n.tx('Individuell', 'Custom') }}</span>
                }
              </dd>
            </div>
            <div>
              <dt>{{ i18n.tx('Kontrollintervall', 'Check interval') }}</dt>
              <dd>
                @if (p.assessment.effectiveProfile.checkIntervalDays) {
                  {{ i18n.tx('Alle', 'Check every') }} {{ p.assessment.effectiveProfile.checkIntervalDays }} {{ i18n.tx('Tage prüfen', 'days') }}
                } @else {
                  {{ i18n.tx('Kein artspezifisches Intervall hinterlegt', 'No species-specific interval configured') }}
                }
                @if (p.assessment.effectiveProfile.isCheckIntervalOverridden) {
                  <span class="ps-inline-tag">{{ i18n.tx('Individuell', 'Custom') }}</span>
                }
              </dd>
            </div>
            <div>
              <dt>{{ i18n.tx('Wachstumsphase', 'Growth phase') }}</dt>
              <dd>{{ i18n.formatGrowthPhase(p.assessment.effectiveProfile.growthPhase) }}</dd>
            </div>
            @if (p.assessment.effectiveProfile.recommendedCheckMethod) {
              <div>
                <dt>{{ i18n.tx('Empfohlene Kontrollmethode', 'Recommended check method') }}</dt>
                <dd>{{ p.assessment.effectiveProfile.recommendedCheckMethod }}</dd>
              </div>
            }
            @if (p.assessment.effectiveProfile.fertilizingGuidance) {
              <div>
                <dt>{{ i18n.tx('Düngehinweis', 'Fertilizing guidance') }}</dt>
                <dd>{{ p.assessment.effectiveProfile.fertilizingGuidance }}</dd>
              </div>
            }
            @if (p.assessment.effectiveProfile.seasonalGrowthNotes) {
              <div>
                <dt>{{ i18n.tx('Saison & Wachstum', 'Season & growth') }}</dt>
                <dd>{{ p.assessment.effectiveProfile.seasonalGrowthNotes }}</dd>
              </div>
            }
            @if (p.assessment.effectiveProfile.profileDataSource) {
              <div>
                <dt>{{ i18n.tx('Datenherkunft', 'Data source') }}</dt>
                <dd>
                  {{ p.assessment.effectiveProfile.profileDataSource }}
                  @if (p.assessment.effectiveProfile.profileSourceUpdatedAtUtc) {
                    · {{ i18n.tx('Stand', 'Updated') }} {{ p.assessment.effectiveProfile.profileSourceUpdatedAtUtc | date:'dd.MM.yyyy' }}
                  }
                </dd>
              </div>
            }
            @if (p.assessment.effectiveProfile.profileUncertaintyNotes) {
              <div>
                <dt>{{ i18n.tx('Unsicherheit / Hinweise', 'Uncertainty / Notes') }}</dt>
                <dd>{{ p.assessment.effectiveProfile.profileUncertaintyNotes }}</dd>
              </div>
            }
          </dl>
        </section>

        <section class="ps-card ps-detail-section">
          <h2>{{ i18n.tx('Manuelle Feuchtigkeitskontrollen', 'Manual Moisture Checks') }} ({{ p.manualChecks.length }})</h2>

          @if (p.manualChecks.length === 0) {
            <p class="ps-empty-history">{{ i18n.tx('Noch keine manuellen Feuchtigkeitskontrollen dokumentiert.', 'No manual moisture checks logged yet.') }}</p>
          } @else {
            <ul class="ps-history-list">
              @for (check of p.manualChecks; track check.id) {
                <li class="ps-history-item">
                  <div class="ps-history-item__head">
                    <strong>
                      {{ i18n.formatMoistureStatus(check.moistureStatus) }}
                      @if (check.target === 'MossPole') {
                        <span class="ps-inline-tag">{{ i18n.formatCareTarget(check.target) }}</span>
                      }
                    </strong>
                    <span>{{ check.observedAtUtc | date:'dd.MM.yyyy, HH:mm' }}</span>
                  </div>
                  @if (check.checkMethod) {
                    <span class="ps-history-item__amount">{{ check.checkMethod }}</span>
                  }
                  @if (check.notes) {
                    <p class="ps-history-item__notes">{{ check.notes }}</p>
                  }
                </li>
              }
            </ul>
          }
        </section>

        <section class="ps-card ps-detail-section">
          <h2>{{ i18n.tx('Pflegehistorie', 'Care History') }} ({{ p.careEvents.length }})</h2>

          @if (p.careEvents.length === 0) {
            <p class="ps-empty-history">{{ i18n.tx('Noch keine Pflegeereignisse dokumentiert.', 'No care events logged yet.') }}</p>
          } @else {
            <ul class="ps-history-list">
              @for (event of p.careEvents; track event.id) {
                <li class="ps-history-item" [class.ps-history-item--cancelled]="event.isCancelled">
                  <div class="ps-history-item__head">
                    <strong>
                      {{ i18n.formatCareEventType(event.eventType, event.customEventLabel) }}
                      @if (event.target === 'MossPole') {
                        <span class="ps-inline-tag">{{ i18n.formatCareTarget(event.target) }}</span>
                      }
                      @if (event.isCancelled) {
                        <span class="ps-badge ps-badge--archived">{{ i18n.tx('Storniert', 'Cancelled') }}</span>
                      }
                    </strong>
                    <span>{{ event.occurredAtUtc | date:'dd.MM.yyyy, HH:mm' }}</span>
                  </div>
                  @if (event.waterAmountMl) {
                    <span class="ps-history-item__amount">{{ event.waterAmountMl }} ml</span>
                  }
                  @if (event.fertilizerName || event.dosageText) {
                    <span class="ps-history-item__amount">
                      {{ event.fertilizerName || i18n.tx('Dünger', 'Fertilizer') }}{{ event.dosageText ? ' · ' + event.dosageText : '' }}
                    </span>
                  }
                  @if (event.eventType === 'Repotting' && event.repottingPreFertilized) {
                    <span class="ps-history-item__amount">
                      {{ i18n.tx('Vorgedüngtes Substrat', 'Pre-fertilized substrate') }}{{ event.preFertilizedDurationWeeks ? ' (' + event.preFertilizedDurationWeeks + (i18n.isEnglish() ? ' wks' : ' Wo.') + ')' : '' }}
                    </span>
                  }
                  @if (event.notes) {
                    <p class="ps-history-item__notes">{{ event.notes }}</p>
                  }
                  @if (!event.isCancelled) {
                    <div class="ps-history-item__actions">
                      <button mat-button type="button" [disabled]="busy()" (click)="openCareEventDialog(p, event)">
                        {{ i18n.tx('Korrigieren', 'Edit') }}
                      </button>
                      <button mat-button type="button" [disabled]="busy()" (click)="cancelEvent(event)">
                        {{ i18n.tx('Stornieren', 'Cancel') }}
                      </button>
                    </div>
                  }
                </li>
              }
            </ul>
          }
        </section>

        <section class="ps-card ps-detail-section ps-photo-gallery-section">
          <div class="ps-section-head">
            <div>
              <h2>{{ i18n.tx('Fotogalerie', 'Photo Gallery') }} ({{ photos().length }})</h2>
              @if (photoStorageSummary(); as storage) {
                <p class="ps-photo-storage-hint">
                  {{ i18n.tx('Gesamter Fotospeicher:', 'Total photo storage:') }} {{ formatBytes(storage.totalBytes) }} ({{ storage.totalPhotoCount }} {{ i18n.tx('Fotos, Limit', 'photos, limit') }} {{ storage.maxUploadSizeMb }} MB/{{ i18n.tx('Foto', 'photo') }})
                </p>
              }
            </div>
            <div class="ps-section-head__actions">
              <button mat-stroked-button color="primary" type="button" [disabled]="busy()" (click)="openPhotoUploadDialog(p)">
                <mat-icon>add_a_photo</mat-icon>
                {{ i18n.tx('Foto hochladen', 'Upload photo') }}
              </button>
              @if (photos().length >= 2) {
                <button mat-stroked-button type="button" [disabled]="busy()" (click)="openPhotoCompareDialog(p)">
                  <mat-icon>compare</mat-icon>
                  {{ i18n.tx('Vorher-Nachher', 'Before & After') }}
                </button>
              }
            </div>
          </div>

          @if (photosError()) {
            <div class="ps-error-banner" role="alert">
              <span>{{ photosError() }}</span>
              <button mat-stroked-button type="button" (click)="loadPhotos()">{{ i18n.tx('Erneut laden', 'Reload') }}</button>
            </div>
          } @else if (photosLoading()) {
            <p class="ps-empty-history">{{ i18n.tx('Fotos werden geladen…', 'Loading photos…') }}</p>
          } @else if (photos().length === 0) {
            <p class="ps-empty-history">
              {{ i18n.tx('Noch keine Fotos gespeichert. Lade das erste Foto hoch, um Wachstum und Pflegezustand chronologisch zu dokumentieren.', 'No photos saved yet. Upload the first photo to chronologically document growth and condition.') }}
            </p>
          } @else {
            <div class="ps-photo-grid">
              @for (photo of photos(); track photo.id) {
                <figure class="ps-photo-card">
                  <a [href]="photo.originalUrl" target="_blank" rel="noopener noreferrer" class="ps-photo-card__link">
                    <img
                      [src]="photo.thumbnailUrl"
                      [alt]="p.primaryLabel + ' – ' + photo.capturedAtUtc"
                      loading="lazy" />
                  </a>
                  <figcaption class="ps-photo-card__caption">
                    <div class="ps-photo-card__meta">
                      <strong>{{ photo.capturedAtUtc | date:'dd.MM.yyyy, HH:mm' }}</strong>
                      <span>{{ formatBytes(photo.fileSizeBytes) }}</span>
                    </div>
                    <span class="ps-photo-card__upload-date">
                      Upload: {{ photo.uploadedAtUtc | date:'dd.MM.yyyy, HH:mm' }}
                    </span>
                    @if (findLinkedCareEventLabel(p, photo.careEventId); as careLabel) {
                      <span class="ps-inline-tag">{{ careLabel }}</span>
                    }
                    @if (photo.notes) {
                      <p class="ps-photo-card__notes">{{ photo.notes }}</p>
                    }
                    <div class="ps-photo-card__actions">
                      <a mat-button [href]="photo.originalUrl" target="_blank" rel="noopener noreferrer">Original</a>
                      <button mat-button type="button" [disabled]="busy()" (click)="openPhotoUploadDialog(p, photo)">{{ i18n.tx('Bearbeiten', 'Edit') }}</button>
                      <button mat-button type="button" [disabled]="busy()" (click)="deletePhoto(photo)">{{ i18n.tx('Löschen', 'Delete') }}</button>
                    </div>
                  </figcaption>
                </figure>
              }
            </div>
          }
        </section>

        <section class="ps-card ps-detail-section">
          <h2>{{ i18n.tx('Standorthistorie', 'Location History') }} ({{ p.locationHistory.length }})</h2>

          @if (p.locationHistory.length === 0) {
            <p class="ps-empty-history">{{ i18n.tx('Noch kein Standortwechsel dokumentiert.', 'No location changes recorded yet.') }}</p>
          } @else {
            <ul class="ps-history-list">
              @for (entry of p.locationHistory; track entry.id) {
                <li class="ps-history-item">
                  <div class="ps-history-item__head">
                    <strong>
                      {{ entry.previousLocationName || i18n.tx('Kein Standort', 'No location') }} → {{ entry.newLocationName || i18n.tx('Kein Standort', 'No location') }}
                    </strong>
                    <span>{{ entry.changedAtUtc | date:'dd.MM.yyyy, HH:mm' }}</span>
                  </div>
                </li>
              }
            </ul>
          }
        </section>
      </div>
    }
  `,
  styles: [`
    .ps-back-row {
      margin-bottom: 0.75rem;
    }

    .ps-detail-loading {
      display: flex;
      flex-direction: column;
      align-items: center;
      padding: 3rem 1rem;
      color: var(--ps-text-muted);
    }

    .ps-detail-hero {
      padding: 1.25rem;
      margin-bottom: 1rem;
    }

    .ps-mosspole-title {
      margin: 0;
      font-size: 1.25rem;
      color: var(--ps-brand);
    }

    .ps-detail-hero__top {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: flex-start;
      gap: 0.75rem;
    }

    .ps-detail-title {
      margin: 0;
      font-size: 1.7rem;
      color: var(--ps-brand);
    }

    .ps-detail-subtitle {
      margin: 0.2rem 0 0;
      color: var(--ps-text-muted);
    }

    .ps-detail-hero__badges {
      display: flex;
      flex-wrap: wrap;
      gap: 0.45rem;
    }

    .ps-assessment-box {
      margin: 1rem 0;
      padding: 0.9rem 1rem;
      background: var(--ps-surface-subtle);
      border-radius: var(--ps-radius-sm);

      p {
        margin: 0.25rem 0 0;
      }
    }

    .ps-assessment-box__fert {
      display: flex;
      align-items: center;
      gap: 0.35rem;
      font-size: 0.88rem;
      font-weight: 500;
      color: var(--ps-brand);

      mat-icon {
        font-size: 16px;
        width: 16px;
        height: 16px;
      }
    }

    .ps-assessment-box__hint {
      display: flex;
      align-items: center;
      gap: 0.35rem;
      font-size: 0.85rem;
      color: var(--ps-text-muted);

      mat-icon {
        font-size: 16px;
        width: 16px;
        height: 16px;
      }
    }

    .ps-detail-actions {
      display: flex;
      flex-wrap: wrap;
      gap: 0.6rem;
    }

    .ps-detail-columns {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(300px, 100%), 1fr));
      gap: 1rem;
    }

    .ps-detail-section {
      padding: 1.15rem;

      h2 {
        margin: 0 0 0.85rem;
        font-size: 1.1rem;
      }
    }

    .ps-inline-tag {
      display: inline-block;
      margin-left: 0.4rem;
      padding: 0.1rem 0.45rem;
      border-radius: 999px;
      font-size: 0.72rem;
      font-weight: 600;
      background: var(--ps-surface-subtle);
      color: var(--ps-brand);
    }

    .ps-meta-list {
      margin: 0;
      display: flex;
      flex-direction: column;
      gap: 0.65rem;

      dt {
        font-size: 0.78rem;
        text-transform: uppercase;
        letter-spacing: 0.04em;
        color: var(--ps-text-muted);
      }

      dd {
        margin: 0.1rem 0 0;
      }
    }

    .ps-empty-history {
      color: var(--ps-text-muted);
      margin: 0;
    }

    .ps-history-list {
      list-style: none;
      padding: 0;
      margin: 0;
      display: flex;
      flex-direction: column;
      gap: 0.65rem;
    }

    .ps-history-item {
      padding: 0.7rem 0.85rem;
      border: 1px solid var(--ps-border);
      border-radius: var(--ps-radius-sm);

      &--cancelled {
        opacity: 0.6;
        text-decoration: line-through;
      }
    }

    .ps-history-item__actions {
      display: flex;
      gap: 0.35rem;
      margin-top: 0.35rem;
    }

    .ps-history-item__head {
      display: flex;
      justify-content: space-between;
      gap: 0.5rem;
      font-size: 0.9rem;
    }

    .ps-history-item__amount {
      display: inline-block;
      margin-top: 0.25rem;
      font-size: 0.82rem;
      font-weight: 600;
      color: var(--ps-brand);
    }

    .ps-history-item__notes {
      margin: 0.3rem 0 0;
      font-size: 0.85rem;
      color: var(--ps-text-muted);
    }

    .ps-photo-gallery-section {
      grid-column: 1 / -1;
    }

    .ps-section-head {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.65rem;
      margin-bottom: 0.85rem;

      h2 {
        margin: 0;
      }
    }

    .ps-section-head__actions {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
    }

    .ps-photo-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(210px, 100%), 1fr));
      gap: 0.85rem;
    }

    .ps-photo-card {
      margin: 0;
      border: 1px solid var(--ps-border);
      border-radius: var(--ps-radius-sm);
      overflow: hidden;
      display: flex;
      flex-direction: column;
      background: var(--ps-surface-subtle);
    }

    .ps-photo-card__link {
      display: block;
      aspect-ratio: 4 / 3;
      overflow: hidden;
      background: #00000010;

      img {
        width: 100%;
        height: 100%;
        object-fit: cover;
        display: block;
      }
    }

    .ps-photo-card__caption {
      padding: 0.6rem 0.7rem;
      display: flex;
      flex-direction: column;
      gap: 0.35rem;
      flex: 1;
    }

    .ps-photo-card__meta {
      display: flex;
      justify-content: space-between;
      gap: 0.4rem;
      font-size: 0.82rem;

      span {
        color: var(--ps-text-muted);
      }
    }

    .ps-photo-card__notes {
      margin: 0;
      font-size: 0.84rem;
      color: var(--ps-text-muted);
    }

    .ps-photo-card__actions {
      margin-top: auto;
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      gap: 0.25rem;
    }

    .ps-photo-storage-hint {
      margin: 0.2rem 0 0;
      font-size: 0.8rem;
      color: var(--ps-text-muted);
    }

    .ps-photo-card__upload-date {
      font-size: 0.76rem;
      color: var(--ps-text-muted);
    }
  `]
})
export class PlantDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(PlantApiService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  readonly i18n = inject(I18nService);

  readonly plant = signal<PlantDetail | null>(null);
  readonly photos = signal<PlantPhoto[]>([]);
  readonly photosLoading = signal<boolean>(false);
  readonly photosError = signal<string | null>(null);
  readonly photoStorageSummary = signal<PhotoStorageSummary | null>(null);
  readonly loading = signal<boolean>(true);
  readonly busy = signal<boolean>(false);
  readonly errorMessage = signal<string | null>(null);

  readonly formatSubstrate = formatSubstrateLabel;
  readonly formatMoisture = formatMoistureStatusLabel;
  readonly formatAction = formatActionLabel;
  readonly formatCareEventType = formatCareEventTypeLabel;
  readonly formatCareTarget = formatCareTargetLabel;
  readonly formatBytes = formatBytes;
  readonly formatSensorSuitability = formatSensorSuitabilityLabel;
  readonly formatSensorFreshness = formatSensorFreshnessLabel;
  readonly formatMoisturePreference = formatMoisturePreferenceLabel;
  readonly formatGrowthPhase = formatGrowthPhaseLabel;

  private plantId = '';

  ngOnInit(): void {
    this.plantId = this.route.snapshot.paramMap.get('id') ?? '';
    this.loadPlant();
  }

  loadPlant(): void {
    if (!this.plantId) {
      this.errorMessage.set('Ungültige Pflanzen-ID.');
      this.loading.set(false);
      return;
    }

    this.loading.set(true);
    this.errorMessage.set(null);

    this.api.getPlant(this.plantId).subscribe({
      next: (plant) => {
        this.plant.set(plant);
        this.loading.set(false);
        this.loadPhotos();
      },
      error: () => {
        this.errorMessage.set('Pflanze konnte nicht geladen werden.');
        this.loading.set(false);
      }
    });
  }

  loadPhotos(): void {
    if (!this.plantId) {
      return;
    }

    this.photosLoading.set(true);
    this.photosError.set(null);
    this.api.listPlantPhotos(this.plantId).subscribe({
      next: (list) => {
        this.photos.set(list);
        this.photosLoading.set(false);
      },
      error: () => {
        this.photosError.set('Fotogalerie konnte nicht geladen werden.');
        this.photosLoading.set(false);
      }
    });

    this.api.getPhotoStorageSummary().subscribe({
      next: (summary) => this.photoStorageSummary.set(summary),
      error: () => {
        // Non-blocking storage summary
      }
    });
  }

  findLinkedCareEventLabel(plant: PlantDetail, careEventId: string | null): string | null {
    if (!careEventId) {
      return null;
    }
    const ev = plant.careEvents.find((e) => e.id === careEventId);
    if (!ev) {
      return null;
    }
    return this.formatCareEventType(ev.eventType, ev.customEventLabel);
  }

  openPhotoUploadDialog(plant: PlantDetail, existingPhoto?: PlantPhoto): void {
    if (this.busy()) {
      return;
    }

    const ref = this.dialog.open(PhotoUploadDialogComponent, {
      width: 'min(520px, 95vw)',
      data: {
        plantLabel: plant.primaryLabel,
        careEvents: plant.careEvents.filter((e) => !e.isCancelled),
        maxUploadSizeMb: this.photoStorageSummary()?.maxUploadSizeMb ?? 15,
        existingPhoto
      }
    });

    ref.afterClosed().subscribe((result: PhotoUploadDialogResult | undefined) => {
      if (!result) {
        return;
      }

      this.busy.set(true);
      if (result.mode === 'edit' && result.photoId) {
        this.api
          .updatePlantPhoto(result.photoId, {
            capturedAtUtc: result.capturedAtUtc,
            careEventId: result.careEventId,
            notes: result.notes
          })
          .subscribe({
            next: () => {
              this.busy.set(false);
              this.snackBar.open('Foto-Metadaten gespeichert.', 'OK', { duration: 3000 });
              this.loadPhotos();
            },
            error: (err) => {
              this.busy.set(false);
              const detail = err?.error?.detail ?? 'Metadaten konnten nicht gespeichert werden.';
              this.snackBar.open(detail, 'OK', { duration: 4500 });
            }
          });
        return;
      }

      if (!result.file) {
        this.busy.set(false);
        return;
      }

      this.api
        .uploadPlantPhoto(plant.id, result.file, result.capturedAtUtc, result.careEventId, result.notes)
        .subscribe({
          next: () => {
            this.busy.set(false);
            this.snackBar.open('Foto erfolgreich hochgeladen.', 'OK', { duration: 3000 });
            this.loadPhotos();
          },
          error: (err) => {
            this.busy.set(false);
            const detail = err?.error?.detail ?? 'Foto konnte nicht hochgeladen werden.';
            this.snackBar.open(detail, 'OK', { duration: 4500 });
          }
        });
    });
  }

  openPhotoCompareDialog(plant: PlantDetail): void {
    if (this.photos().length < 2) {
      return;
    }

    this.dialog.open(PhotoCompareDialogComponent, {
      width: 'min(920px, 95vw)',
      data: {
        plantLabel: plant.primaryLabel,
        photos: this.photos()
      }
    });
  }

  deletePhoto(photo: PlantPhoto): void {
    if (this.busy()) {
      return;
    }

    if (!globalThis.confirm('Foto und Originaldatei dauerhaft löschen?')) {
      return;
    }

    this.busy.set(true);
    this.api.deletePlantPhoto(photo.id).subscribe({
      next: () => {
        this.busy.set(false);
        this.snackBar.open('Foto gelöscht.', 'OK', { duration: 3000 });
        this.loadPhotos();
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Foto konnte nicht gelöscht werden.', 'OK', { duration: 4000 });
      }
    });
  }

  quickWater(plant: PlantDetail, target: CareTarget = 'Pot'): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api
      .recordWatering(plant.id, { occurredAtUtc: null, waterAmountMl: null, notes: null, target })
      .subscribe({
        next: () => {
          this.busy.set(false);
          const msg = target === 'MossPole' ? 'Moosstab-Gießen protokolliert.' : 'Gießen protokolliert.';
          this.snackBar.open(msg, 'OK', { duration: 3000 });
          this.loadPlant();
        },
        error: () => {
          this.busy.set(false);
          this.snackBar.open('Gießen konnte nicht gespeichert werden.', 'OK', { duration: 4000 });
        }
      });
  }

  openManualCheckDialog(plant: PlantDetail, defaultTarget: CareTarget = 'Pot'): void {
    if (this.busy()) {
      return;
    }

    const ref = this.dialog.open(ManualCheckDialogComponent, {
      data: {
        plantId: plant.id,
        plantLabel: plant.primaryLabel,
        recommendedCheckMethod: plant.assessment.effectiveProfile.recommendedCheckMethod,
        hasMossPole: plant.hasMossPole,
        defaultTarget
      }
    });

    ref.afterClosed().subscribe((payload) => {
      if (!payload) {
        return;
      }

      this.busy.set(true);
      this.api.recordManualCheck(payload).subscribe({
        next: () => {
          this.busy.set(false);
          this.snackBar.open('Manuelle Feuchtigkeitskontrolle gespeichert.', 'OK', { duration: 3000 });
          this.loadPlant();
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Kontrolle konnte nicht gespeichert werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
    });
  }

  openCareEventDialog(plant: PlantDetail, existingEvent?: CareEvent): void {
    if (this.busy()) {
      return;
    }

    const ref = this.dialog.open(CareEventDialogComponent, {
      data: { plantLabel: plant.primaryLabel, event: existingEvent }
    });

    ref.afterClosed().subscribe((result: CareEventDialogResult | undefined) => {
      if (!result) {
        return;
      }

      this.busy.set(true);
      const req$ =
        result.mode === 'edit'
          ? this.api.updateCareEvent(result.eventId, result.payload)
          : this.api.recordCareEvent(plant.id, result.payload);

      req$.subscribe({
        next: () => {
          this.busy.set(false);
          this.snackBar.open(
            result.mode === 'edit' ? 'Pflegeereignis korrigiert.' : 'Pflegeereignis gespeichert.',
            'OK',
            { duration: 3000 }
          );
          this.loadPlant();
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Pflegeereignis konnte nicht gespeichert werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
    });
  }

  cancelEvent(event: CareEvent): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api.cancelCareEvent(event.id, 'Manuell storniert').subscribe({
      next: () => {
        this.busy.set(false);
        this.snackBar.open('Pflegeereignis wurde storniert.', 'OK', { duration: 3000 });
        this.loadPlant();
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Stornierung fehlgeschlagen.', 'OK', { duration: 4000 });
      }
    });
  }

  openWateringDialog(plant: PlantDetail, defaultTarget: CareTarget = 'Pot'): void {
    if (this.busy()) {
      return;
    }

    const ref = this.dialog.open(WateringDialogComponent, {
      data: {
        plantLabel: plant.primaryLabel,
        hasMossPole: plant.hasMossPole,
        defaultTarget
      }
    });

    ref.afterClosed().subscribe((payload) => {
      if (!payload) {
        return;
      }

      this.busy.set(true);
      this.api.recordWatering(plant.id, payload).subscribe({
        next: () => {
          this.busy.set(false);
          this.snackBar.open('Gießereignis gespeichert.', 'OK', { duration: 3000 });
          this.loadPlant();
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Gießereignis konnte nicht gespeichert werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
    });
  }

  openOverrideDialog(plant: PlantDetail): void {
    if (this.busy()) {
      return;
    }

    const ref = this.dialog.open(ProfileOverrideDialogComponent, {
      data: { plant }
    });

    ref.afterClosed().subscribe((payload) => {
      if (!payload) {
        return;
      }

      this.busy.set(true);
      this.api.updateProfileOverride(plant.id, payload).subscribe({
        next: (updated) => {
          this.busy.set(false);
          this.plant.set(updated);
          this.snackBar.open('Individuelle Profilanpassung gespeichert.', 'OK', { duration: 3000 });
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Anpassung konnte nicht gespeichert werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
    });
  }

  openEditDialog(plant: PlantDetail): void {
    if (this.busy()) {
      return;
    }

    const ref = this.dialog.open(PlantFormDialogComponent, {
      width: 'min(620px, 94vw)',
      data: { plant }
    });

    ref.afterClosed().subscribe((payload) => {
      if (!payload) {
        return;
      }

      this.busy.set(true);
      this.api.updatePlant(plant.id, payload).subscribe({
        next: (updated) => {
          this.busy.set(false);
          this.plant.set(updated);
          this.snackBar.open('Pflanze aktualisiert.', 'OK', { duration: 3000 });
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Änderungen konnten nicht gespeichert werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
    });
  }

  archivePlant(plant: PlantDetail): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api.archivePlant(plant.id).subscribe({
      next: (archived) => {
        this.busy.set(false);
        this.plant.set(archived);
        this.snackBar.open('Pflanze archiviert. Historie bleibt erhalten.', 'OK', { duration: 3500 });
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Archivierung fehlgeschlagen.', 'OK', { duration: 4000 });
      }
    });
  }

  restorePlant(plant: PlantDetail): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api.restorePlant(plant.id).subscribe({
      next: (restored) => {
        this.busy.set(false);
        this.plant.set(restored);
        this.snackBar.open('Pflanze wiederhergestellt.', 'OK', { duration: 3000 });
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Wiederherstellung fehlgeschlagen.', 'OK', { duration: 4000 });
      }
    });
  }
}
