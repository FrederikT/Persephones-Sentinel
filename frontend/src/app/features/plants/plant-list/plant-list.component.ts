import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import { Subject, catchError, debounceTime, of, switchMap } from 'rxjs';
import {
  PlantSummary
} from '../../../core/models/plant.models';
import { I18nService } from '../../../core/services/i18n.service';
import { PlantApiService } from '../../../core/services/plant-api.service';
import { BulkCareDialogComponent } from '../bulk-care-dialog/bulk-care-dialog.component';
import { PlantFormDialogComponent } from '../plant-form-dialog/plant-form-dialog.component';

@Component({
  selector: 'ps-plant-list',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    RouterLink,
    MatButtonModule,
    MatCheckboxModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSlideToggleModule,
    MatSnackBarModule
  ],
  template: `
    <section class="ps-page-head">
      <div>
        <h1 class="ps-page-title">{{ i18n.t('plants.title') }}</h1>
        <p class="ps-page-subtitle">
          {{ i18n.t('plants.subtitle') }}
        </p>
      </div>
      <button mat-flat-button color="primary" type="button" (click)="openCreateDialog()">
        <mat-icon>add</mat-icon>
        {{ i18n.t('plants.add') }}
      </button>
    </section>

    <section class="ps-filters ps-card" [attr.aria-label]="i18n.t('plants.filtersAria')">
      <mat-form-field appearance="outline" class="ps-filters__search">
        <mat-label>{{ i18n.t('plants.searchLabel') }}</mat-label>
        <input
          matInput
          [ngModel]="searchTerm()"
          (ngModelChange)="onSearchChange($event)"
          [placeholder]="i18n.t('plants.searchPlaceholder')" />
        <mat-icon matSuffix aria-hidden="true">search</mat-icon>
      </mat-form-field>

      <mat-form-field appearance="outline" class="ps-filters__location">
        <mat-label>{{ i18n.t('plants.locationLabel') }}</mat-label>
        <mat-select [ngModel]="selectedLocation()" (ngModelChange)="onLocationChange($event)">
          <mat-option value="">{{ i18n.t('plants.allLocations') }}</mat-option>
          @for (loc of locations(); track loc) {
            <mat-option [value]="loc">{{ loc }}</mat-option>
          }
        </mat-select>
      </mat-form-field>

      <mat-slide-toggle
        [checked]="includeArchived()"
        (change)="onIncludeArchivedChange($event.checked)">
        {{ i18n.t('plants.includeArchived') }}
      </mat-slide-toggle>
    </section>

    @if (selectedCount() > 0) {
      <section class="ps-bulk-bar ps-card" aria-label="Sammelaktion">
        <span><strong>{{ i18n.t('plants.selectedCount', { count: selectedCount() }) }}</strong></span>
        <div class="ps-bulk-bar__actions">
          <button mat-flat-button color="primary" type="button" [disabled]="bulkSubmitting() || loading()" (click)="openBulkDialog()">
            <mat-icon>checklist</mat-icon>
            {{ bulkSubmitting() ? i18n.t('plants.saving') : i18n.t('plants.bulkStart') }}
          </button>
          <button mat-button type="button" (click)="clearSelection()">{{ i18n.t('plants.clearSelection') }}</button>
        </div>
      </section>
    } @else if (activeVisiblePlants().length > 1) {
      <div class="ps-select-all-row">
        <button mat-button type="button" (click)="selectAllVisible()">
          <mat-icon>select_all</mat-icon>
          {{ i18n.t('plants.selectAll', { count: activeVisiblePlants().length }) }}
        </button>
      </div>
    }

    @if (errorMessage()) {
      <div class="ps-error-banner" role="alert">
        <span>{{ errorMessage() }}</span>
        <button mat-stroked-button type="button" (click)="loadPlants()">{{ i18n.t('plants.retry') }}</button>
      </div>
    }

    @if (loading()) {
      <div class="ps-state-box">
        <mat-spinner diameter="36" />
        <p>{{ i18n.t('plants.loading') }}</p>
      </div>
    } @else if (!errorMessage() && plants().length === 0) {
      <div class="ps-state-box ps-card">
        <mat-icon class="ps-state-box__icon" aria-hidden="true">yard</mat-icon>
        <h2>{{ i18n.t('plants.emptyTitle') }}</h2>
        <p>{{ i18n.t('plants.emptyText') }}</p>
        <button mat-flat-button color="primary" type="button" (click)="openCreateDialog()">
          {{ i18n.t('plants.emptyCta') }}
        </button>
      </div>
    } @else if (plants().length > 0) {
      <div class="ps-plant-grid">
        @for (plant of plants(); track plant.id) {
          <article class="ps-plant-card ps-card" [class.ps-plant-card--archived]="plant.isArchived">
            @if (plant.primaryPhotoThumbnailUrl; as thumbUrl) {
              <a [routerLink]="['/plants', plant.id]" class="ps-plant-card__thumb">
                <img [src]="thumbUrl" [alt]="plant.primaryLabel" loading="lazy" />
              </a>
            }
            <div class="ps-plant-card__head">
              <div class="ps-plant-card__title-wrap">
                @if (!plant.isArchived) {
                  <mat-checkbox
                    [checked]="isSelected(plant.id)"
                    (change)="toggleSelection(plant.id, $event.checked)"
                    [aria-label]="plant.primaryLabel" />
                }
                <div>
                  <a [routerLink]="['/plants', plant.id]" class="ps-plant-card__title">
                    {{ plant.primaryLabel }}
                  </a>
                  @if (plant.secondaryLabel) {
                    <p class="ps-plant-card__secondary">{{ plant.secondaryLabel }}</p>
                  }
                </div>
              </div>

              @if (plant.isArchived) {
                <span class="ps-badge ps-badge--archived">{{ i18n.t('plants.archivedBadge') }}</span>
              }
            </div>

            <div class="ps-plant-card__meta">
              @if (plant.locationName) {
                <span><mat-icon aria-hidden="true">room</mat-icon> {{ plant.locationName }}</span>
              }
              @if (plant.containerName) {
                <span><mat-icon aria-hidden="true">inventory_2</mat-icon> {{ plant.containerName }}</span>
              }
              <span><mat-icon aria-hidden="true">layers</mat-icon> {{ i18n.formatSubstrate(plant.effectiveSubstrateType) }}</span>
            </div>

            <div class="ps-plant-card__badges">
              <span
                class="ps-badge"
                [class.ps-badge--unknown]="plant.assessment.moistureStatus === 'Unknown'"
                [class.ps-badge--check]="plant.assessment.moistureStatus === 'Dry' || plant.assessment.moistureStatus === 'TooWet'"
                [class.ps-badge--ok]="plant.assessment.moistureStatus === 'Optimal' || plant.assessment.moistureStatus === 'Moist' || plant.assessment.moistureStatus === 'SlightlyMoist'">
                {{ i18n.formatMoistureStatus(plant.assessment.moistureStatus) }}
              </span>

              @if (plant.assessment.containerConflict?.hasConflict) {
                <span class="ps-badge ps-badge--conflict">{{ i18n.t('plants.containerConflict') }}</span>
              } @else if (!plant.isArchived) {
                <span
                  class="ps-badge"
                  [class.ps-badge--check]="plant.assessment.recommendedAction === 'CheckMoisture' || plant.assessment.recommendedAction === 'Water' || plant.assessment.recommendedAction === 'HoldWatering'"
                  [class.ps-badge--ok]="plant.assessment.recommendedAction === 'None'">
                  {{ i18n.formatAction(plant.assessment.recommendedAction) }}
                </span>
              }

              @if (!plant.isArchived && plant.hasMossPole && plant.assessment.mossPole; as mp) {
                <span
                  class="ps-badge"
                  [class.ps-badge--check]="mp.recommendedAction === 'CheckMoisture' || mp.recommendedAction === 'Water' || mp.recommendedAction === 'HoldWatering'"
                  [class.ps-badge--unknown]="mp.recommendedAction === 'None' && mp.moistureStatus === 'Unknown'"
                  [class.ps-badge--ok]="mp.recommendedAction === 'None' && mp.moistureStatus !== 'Unknown'">
                  {{ i18n.t('plants.mossPolePrefix') }}: {{ mp.recommendedAction === 'None' && mp.moistureStatus === 'Unknown' ? i18n.formatMoistureStatus(mp.moistureStatus) : i18n.formatAction(mp.recommendedAction) }}
                </span>
              }
            </div>

            <p class="ps-plant-card__reason">
              <strong>{{ i18n.localizeServerText(plant.assessment.dataBasisLabel) }}:</strong> {{ i18n.localizeServerText(plant.assessment.recommendationReason) }}
            </p>

            <div class="ps-plant-card__footer">
              <span class="ps-plant-card__watered">
                @if (plant.assessment.lastWateredAtUtc) {
                  {{ i18n.t('plants.lastWatered') }} {{ plant.assessment.lastWateredAtUtc | date:'dd.MM.yyyy, HH:mm' }}
                } @else {
                  {{ i18n.t('plants.noWateringYet') }}
                }
              </span>

              <div class="ps-plant-card__actions">
                @if (!plant.isArchived) {
                  <button
                    mat-stroked-button
                    color="primary"
                    type="button"
                    [disabled]="wateringPlantId() === plant.id"
                    (click)="quickWater(plant)">
                    <mat-icon>water_drop</mat-icon>
                    {{ i18n.t('plants.quickWater') }}
                  </button>
                }
                <a mat-button [routerLink]="['/plants', plant.id]">{{ i18n.t('plants.details') }}</a>
              </div>
            </div>
          </article>
        }
      </div>
    }
  `,
  styles: [`
    .ps-page-head {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-start;
      justify-content: space-between;
      gap: 1rem;
      margin-bottom: 1.2rem;
    }

    .ps-page-title {
      margin: 0;
      font-size: 1.65rem;
      font-weight: 700;
      letter-spacing: -0.02em;
    }

    .ps-page-subtitle {
      margin: 0.25rem 0 0;
      color: var(--ps-text-muted);
      max-width: 64ch;
    }

    .ps-filters {
      padding: 1rem 1rem 0.25rem;
      margin-bottom: 1.25rem;
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.75rem 1rem;
    }

    .ps-filters__search {
      flex: 1 1 240px;
    }

    .ps-filters__location {
      flex: 0 1 220px;
    }

    .ps-state-box {
      padding: 2.5rem 1.25rem;
      text-align: center;
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.6rem;
      color: var(--ps-text-muted);

      h2 {
        margin: 0;
        color: var(--ps-text);
      }

      p {
        margin: 0 0 0.5rem;
      }
    }

    .ps-state-box__icon {
      font-size: 40px;
      width: 40px;
      height: 40px;
      color: var(--ps-brand);
    }

    .ps-plant-grid {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(min(310px, 100%), 1fr));
      gap: 1rem;
    }

    .ps-plant-card {
      padding: 1.1rem;
      display: flex;
      flex-direction: column;
      gap: 0.7rem;
      overflow: hidden;

      &--archived {
        opacity: 0.78;
      }
    }

    .ps-plant-card__thumb {
      display: block;
      margin: -1.1rem -1.1rem 0.15rem;
      aspect-ratio: 16 / 9;
      overflow: hidden;
      border-bottom: 1px solid var(--ps-border);
      background: var(--ps-surface-subtle);

      img {
        width: 100%;
        height: 100%;
        object-fit: cover;
        display: block;
      }
    }

    .ps-plant-card__head {
      display: flex;
      align-items: flex-start;
      justify-content: space-between;
      gap: 0.5rem;
    }

    .ps-plant-card__title-wrap {
      display: flex;
      align-items: flex-start;
      gap: 0.25rem;
    }

    .ps-bulk-bar {
      padding: 0.75rem 1rem;
      margin-bottom: 1rem;
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.75rem;
    }

    .ps-bulk-bar__actions {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem;
    }

    .ps-select-all-row {
      margin-bottom: 0.5rem;
    }

    .ps-plant-card__title {
      font-size: 1.15rem;
      font-weight: 700;
      color: var(--ps-brand);
      text-decoration: none;

      &:hover {
        text-decoration: underline;
      }
    }

    .ps-plant-card__secondary {
      margin: 0.1rem 0 0;
      font-size: 0.875rem;
      color: var(--ps-text-muted);
    }

    .ps-plant-card__meta {
      display: flex;
      flex-wrap: wrap;
      gap: 0.75rem;
      font-size: 0.85rem;
      color: var(--ps-text-muted);

      span {
        display: inline-flex;
        align-items: center;
        gap: 0.25rem;
      }

      mat-icon {
        font-size: 16px;
        width: 16px;
        height: 16px;
      }
    }

    .ps-plant-card__badges {
      display: flex;
      flex-wrap: wrap;
      gap: 0.45rem;
    }

    .ps-badge--conflict {
      background: var(--ps-danger-bg);
      color: var(--ps-danger-fg);
    }

    .ps-plant-card__reason {
      margin: 0;
      font-size: 0.85rem;
      color: var(--ps-text-muted);
    }

    .ps-plant-card__footer {
      margin-top: auto;
      padding-top: 0.65rem;
      border-top: 1px solid var(--ps-border);
      display: flex;
      flex-direction: column;
      gap: 0.55rem;
    }

    .ps-plant-card__watered {
      font-size: 0.8rem;
      color: var(--ps-text-muted);
    }

    .ps-plant-card__actions {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 0.5rem;
    }

    @media (max-width: 640px) {
      .ps-page-head {
        flex-direction: column;
        align-items: stretch;
        gap: 0.75rem;
        margin-bottom: 1rem;

        button {
          width: 100%;
          min-height: 44px;
        }
      }

      .ps-page-title {
        font-size: 1.45rem;
      }

      .ps-page-subtitle {
        font-size: 0.9rem;
      }

      .ps-filters {
        flex-direction: column;
        align-items: stretch;
        padding: 0.9rem 0.9rem 0.85rem;
        gap: 0.25rem;
      }

      .ps-filters__search,
      .ps-filters__location {
        flex: 1 1 auto;
        width: 100%;
      }

      .ps-bulk-bar {
        flex-direction: column;
        align-items: stretch;
      }

      .ps-bulk-bar__actions {
        display: grid;
        grid-template-columns: 1fr auto;
        width: 100%;
      }

      .ps-select-all-row button {
        width: 100%;
        white-space: normal;
        line-height: 1.25;
        height: auto;
        padding: 0.45rem 0.75rem;
      }

      .ps-plant-card {
        padding: 1rem;
      }

      .ps-plant-card__thumb {
        margin: -1rem -1rem 0.15rem;
      }

      .ps-plant-card__actions {
        display: grid;
        grid-template-columns: 1fr auto;
        width: 100%;
      }
    }
  `]
})
export class PlantListComponent implements OnInit {
  private readonly api = inject(PlantApiService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);
  private readonly destroyRef = inject(DestroyRef);
  readonly i18n = inject(I18nService);
  private readonly reloadTrigger$ = new Subject<void>();

  readonly plants = signal<PlantSummary[]>([]);
  readonly locations = signal<string[]>([]);
  readonly loading = signal<boolean>(true);
  readonly errorMessage = signal<string | null>(null);
  readonly wateringPlantId = signal<string | null>(null);
  readonly bulkSubmitting = signal<boolean>(false);
  readonly selectedIds = signal<Set<string>>(new Set());

  readonly searchTerm = signal<string>('');
  readonly selectedLocation = signal<string>('');
  readonly includeArchived = signal<boolean>(false);

  ngOnInit(): void {
    this.reloadTrigger$
      .pipe(
        debounceTime(180),
        switchMap(() => {
          this.loading.set(true);
          this.errorMessage.set(null);
          return this.api
            .listPlants({
              search: this.searchTerm(),
              location: this.selectedLocation(),
              includeArchived: this.includeArchived()
            })
            .pipe(
              catchError(() => {
                this.errorMessage.set('Pflanzen konnten nicht geladen werden. Läuft das Backend?');
                this.loading.set(false);
                return of(null);
              })
            );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe((plants) => {
        if (plants !== null) {
          this.plants.set(plants);
          const visibleActiveIds = new Set(plants.filter((p) => !p.isArchived).map((p) => p.id));
          const pruned = new Set([...this.selectedIds()].filter((id) => visibleActiveIds.has(id)));
          if (pruned.size !== this.selectedIds().size) {
            this.selectedIds.set(pruned);
          }
          this.loading.set(false);
        }
      });

    this.loadLocations();
    this.loadPlants();
  }

  loadPlants(): void {
    this.reloadTrigger$.next();
  }

  loadLocations(): void {
    this.api.listLocations().subscribe({
      next: (locs) => this.locations.set(locs),
      error: () => {
        // Non-blocking
      }
    });
  }

  onSearchChange(value: string): void {
    this.searchTerm.set(value);
    this.loadPlants();
  }

  onLocationChange(value: string): void {
    this.selectedLocation.set(value);
    this.loadPlants();
  }

  onIncludeArchivedChange(value: boolean): void {
    this.includeArchived.set(value);
    this.loadPlants();
  }

  activeVisiblePlants(): PlantSummary[] {
    return this.plants().filter((p) => !p.isArchived);
  }

  selectedVisiblePlants(): PlantSummary[] {
    return this.activeVisiblePlants().filter((p) => this.selectedIds().has(p.id));
  }

  selectedCount(): number {
    return this.selectedVisiblePlants().length;
  }

  isSelected(id: string): boolean {
    return this.selectedIds().has(id);
  }

  toggleSelection(id: string, checked: boolean): void {
    const next = new Set(this.selectedIds());
    if (checked) {
      next.add(id);
    } else {
      next.delete(id);
    }
    this.selectedIds.set(next);
  }

  selectAllVisible(): void {
    this.selectedIds.set(new Set(this.activeVisiblePlants().map((p) => p.id)));
  }

  clearSelection(): void {
    this.selectedIds.set(new Set());
  }

  openBulkDialog(): void {
    const selectedPlants = this.selectedVisiblePlants();
    if (selectedPlants.length === 0 || this.bulkSubmitting()) {
      return;
    }

    const ref = this.dialog.open(BulkCareDialogComponent, {
      width: 'min(680px, 95vw)',
      data: { plants: selectedPlants }
    });

    ref.afterClosed().subscribe((payload) => {
      if (!payload) {
        return;
      }

      this.bulkSubmitting.set(true);
      this.api.recordBulkCareEvents(payload).subscribe({
        next: (res) => {
          this.bulkSubmitting.set(false);
          this.clearSelection();
          this.snackBar.open(`Sammelaktion für ${res.createdCount} Pflanzen gespeichert.`, 'OK', {
            duration: 3500
          });
          this.loadPlants();
        },
        error: (err) => {
          this.bulkSubmitting.set(false);
          const detail = err?.error?.detail ?? 'Sammelaktion konnte nicht gespeichert werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
    });
  }

  openCreateDialog(): void {
    const ref = this.dialog.open(PlantFormDialogComponent, {
      width: 'min(620px, 94vw)'
    });

    ref.afterClosed().subscribe((payload) => {
      if (!payload) {
        return;
      }

      this.api.createPlant(payload).subscribe({
        next: (created) => {
          this.snackBar.open(`„${created.primaryLabel}“ wurde angelegt.`, 'OK', { duration: 3000 });
          this.loadLocations();
          this.loadPlants();
        },
        error: (err) => {
          const detail = err?.error?.detail ?? 'Pflanze konnte nicht gespeichert werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
    });
  }

  quickWater(plant: PlantSummary): void {
    this.wateringPlantId.set(plant.id);
    this.api
      .recordWatering(plant.id, {
        occurredAtUtc: null,
        waterAmountMl: null,
        notes: null
      })
      .subscribe({
        next: () => {
          this.wateringPlantId.set(null);
          this.snackBar.open(`Gießen für „${plant.primaryLabel}“ protokolliert.`, 'OK', { duration: 3000 });
          this.loadPlants();
        },
        error: () => {
          this.wateringPlantId.set(null);
          this.snackBar.open('Gießereignis konnte nicht gespeichert werden.', 'OK', { duration: 4000 });
        }
      });
  }
}
