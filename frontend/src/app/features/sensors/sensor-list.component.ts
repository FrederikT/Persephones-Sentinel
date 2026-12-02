import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import {
  PlantContainer,
  PlantSummary,
  SENSOR_KIND_OPTIONS,
  SUBSTRATE_OPTIONS,
  SensorAssignment,
  SensorDetail,
  SensorKind,
  SensorSummary,
  SubstrateType,
  formatSensorFreshnessLabel,
  formatSensorKindLabel,
  formatSubstrateLabel
} from '../../core/models/plant.models';
import { I18nService } from '../../core/services/i18n.service';
import { PlantApiService } from '../../core/services/plant-api.service';

const SOURCE_SYSTEM_REGEX = /^[a-zA-Z0-9][a-zA-Z0-9._-]{0,63}$/;

function distinctCalibrationBoundsValidator(group: AbstractControl): ValidationErrors | null {
  const dryRaw = group.get('dryRawValue')?.value;
  const wetRaw = group.get('wetRawValue')?.value;
  if (dryRaw === null || dryRaw === '' || wetRaw === null || wetRaw === '') {
    return null;
  }

  const dry = Number(dryRaw);
  const wet = Number(wetRaw);
  if (!Number.isFinite(dry) || !Number.isFinite(wet)) {
    return null;
  }

  return Math.abs(dry - wet) < 1e-6 ? { identicalBounds: true } : null;
}

@Component({
  selector: 'ps-sensor-list',
  standalone: true,
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSelectModule,
    MatSnackBarModule
  ],
  template: `
    <section class="ps-page-head">
      <div>
        <h1>{{ i18n.t('sensors.title') }}</h1>
        <p class="ps-muted">
          {{ i18n.t('sensors.subtitle') }}
        </p>
      </div>
    </section>

    <div class="ps-sensor-layout">
      <section class="ps-card ps-section">
        <h2>{{ i18n.t('sensors.registerTitle') }}</h2>
        <form [formGroup]="createForm" (ngSubmit)="createSensor()" class="ps-form-grid">
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Quellsystem (sourceSystem)', 'Source system (sourceSystem)') }}</mat-label>
            <input matInput formControlName="sourceSystem" [placeholder]="i18n.tx('z. B. zigbee2mqtt oder http-push', 'e.g. zigbee2mqtt or http-push')" required />
            @if (createForm.controls.sourceSystem.hasError('pattern')) {
              <mat-error>{{ i18n.tx("Nur Buchstaben, Ziffern sowie '.', '_' oder '-' erlaubt (ohne Leerzeichen).", "Only letters, digits, '.', '_' or '-' allowed (no spaces).") }}</mat-error>
            } @else if (createForm.controls.sourceSystem.hasError('required')) {
              <mat-error>{{ i18n.tx('Pflichtfeld.', 'Required.') }}</mat-error>
            }
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Externe Geräte-ID', 'External device ID') }}</mat-label>
            <input matInput formControlName="externalDeviceId" [placeholder]="i18n.tx('z. B. sensor-wohnzimmer-01', 'e.g. sensor-livingroom-01')" required />
            @if (createForm.controls.externalDeviceId.hasError('required')) {
              <mat-error>{{ i18n.tx('Pflichtfeld.', 'Required.') }}</mat-error>
            }
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Anzeigename', 'Display name') }}</mat-label>
            <input matInput formControlName="displayName" [placeholder]="i18n.tx('z. B. Monstera-Sensor', 'e.g. Monstera sensor')" required />
            @if (createForm.controls.displayName.hasError('required')) {
              <mat-error>{{ i18n.tx('Pflichtfeld.', 'Required.') }}</mat-error>
            }
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Sensortyp', 'Sensor type') }}</mat-label>
            <mat-select formControlName="sensorKind">
              @for (opt of i18n.sensorKindOptions(); track opt.value) {
                <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Veraltet nach (Minuten)', 'Stale after (minutes)') }}</mat-label>
            <input matInput type="number" min="5" max="43200" formControlName="staleAfterMinutes" />
            @if (createForm.controls.staleAfterMinutes.hasError('min') || createForm.controls.staleAfterMinutes.hasError('max')) {
              <mat-error>{{ i18n.tx('Erlaubt: 5 bis 43.200 Minuten.', 'Allowed: 5 to 43,200 minutes.') }}</mat-error>
            }
          </mat-form-field>

          <div class="ps-form-actions">
            <button mat-flat-button color="primary" type="submit" [disabled]="createForm.invalid || busy()">
              <mat-icon>add</mat-icon>
              {{ i18n.tx('Sensor anlegen', 'Add sensor') }}
            </button>
          </div>
        </form>
      </section>

      <section class="ps-card ps-section">
        <h2>{{ i18n.tx('Registrierte Sensoren', 'Registered Sensors') }} ({{ sensors().length }})</h2>

        @if (loading()) {
          <div class="ps-loading">
            <mat-spinner diameter="32" />
            <span>{{ i18n.tx('Sensoren werden geladen…', 'Loading sensors…') }}</span>
          </div>
        } @else if (sensors().length === 0) {
          <p class="ps-muted">
            {{ i18n.tx("Noch keine Sensoren registriert. Persephone's Sentinel funktioniert auch vollständig sensorlos über manuelle Kontrollen.", "No sensors registered yet. Persephone's Sentinel works completely sensor-free via manual checks.") }}
          </p>
        } @else {
          <div class="ps-sensor-cards">
            @for (sensor of sensors(); track sensor.id) {
              <article
                class="ps-sensor-card"
                [class.ps-sensor-card--selected]="selectedSensor()?.id === sensor.id">
                <div class="ps-sensor-card__head">
                  <div>
                    <strong>{{ sensor.displayName }}</strong>
                    <div class="ps-muted ps-small">
                      {{ sensor.sourceSystem }} / <code>{{ sensor.externalDeviceId }}</code>
                      · {{ i18n.formatSensorKind(sensor.sensorKind) }}
                    </div>
                  </div>
                  <span
                    class="ps-badge"
                    [class.ps-badge--ok]="sensor.freshness === 'Current'"
                    [class.ps-badge--check]="sensor.freshness === 'Stale'"
                    [class.ps-badge--unknown]="sensor.freshness === 'NoData' || sensor.freshness === 'Unreachable'">
                    {{ i18n.formatSensorFreshness(sensor.freshness) }}
                  </span>
                </div>

                <div class="ps-sensor-meta">
                  <span>
                    {{ i18n.tx('Zuordnung:', 'Assignment:') }} <strong>{{ resolveAssignmentLabel(sensor.activeAssignment) }}</strong>
                  </span>
                  <span>
                    {{ i18n.tx('Letzte Feuchte:', 'Latest moisture:') }}
                    @if (sensor.latestMoistureMeasurement; as m) {
                      <strong>{{ m.rawValue }} {{ m.unit }}</strong>
                      ({{ m.observedAtUtc | date: 'short' }})
                    } @else {
                      <em>{{ i18n.tx('keine', 'none') }}</em>
                    }
                  </span>
                  @if (sensor.latestBatteryMeasurement; as b) {
                    <span>{{ i18n.tx('Batterie:', 'Battery:') }} <strong>{{ b.rawValue }} {{ b.unit }}</strong></span>
                  }
                  <span>
                    {{ i18n.tx('Kalibrierung:', 'Calibration:') }}
                    @if (sensor.activeCalibration; as cal) {
                      {{ i18n.formatSubstrate(cal.substrateType) }} ({{ cal.dryRawValue }}–{{ cal.wetRawValue }})
                    } @else {
                      <em>{{ i18n.tx('unkalibriert', 'uncalibrated') }}</em>
                    }
                  </span>
                </div>

                <div class="ps-sensor-card__actions">
                  <button mat-stroked-button type="button" (click)="selectSensor(sensor.id)">
                    <mat-icon>tune</mat-icon>
                    {{ i18n.tx('Zuordnen / Kalibrieren / Verlauf', 'Assign / Calibrate / History') }}
                  </button>
                </div>
              </article>
            }
          </div>
        }
      </section>
    </div>

    @if (selectedSensor(); as detail) {
      <section class="ps-card ps-section ps-detail-panel">
        <div class="ps-detail-panel__head">
          <div>
            <h2>{{ detail.displayName }}</h2>
            <p class="ps-muted ps-small">
              {{ detail.sourceSystem }} / <code>{{ detail.externalDeviceId }}</code>
              · {{ i18n.tx('Aktiv zugeordnet:', 'Active assignment:') }} <strong>{{ resolveAssignmentLabel(detail.activeAssignment) }}</strong>
            </p>
          </div>
          @if (detail.activeAssignment) {
            <button mat-stroked-button type="button" [disabled]="busy()" (click)="unassign(detail.id)">
              <mat-icon>link_off</mat-icon>
              {{ i18n.tx('Zuordnung lösen', 'Unassign') }}
            </button>
          }
        </div>

        <div class="ps-detail-grid">
          <div>
            <h3>{{ i18n.tx('Pflanze oder Gefäß zuordnen', 'Assign to plant or container') }}</h3>
            <p class="ps-muted ps-small">
              {{ i18n.tx('Ein Sensorwechsel schließt frühere Zuordnungen historisch sauber ab.', 'Reassigning cleanly closes previous assignments in history.') }}
            </p>
            <form [formGroup]="assignForm" (ngSubmit)="assignSensor(detail.id)" class="ps-stack-form">
              <mat-form-field appearance="outline">
                <mat-label>{{ i18n.tx('Ziel auswählen', 'Select target') }}</mat-label>
                <mat-select formControlName="target" required>
                  @for (p of activePlants(); track p.id) {
                    <mat-option [value]="'plant:' + p.id">{{ i18n.tx('Pflanze:', 'Plant:') }} {{ p.primaryLabel }}</mat-option>
                  }
                  @for (c of containers(); track c.id) {
                    <mat-option [value]="'container:' + c.id">{{ i18n.tx('Gefäß:', 'Container:') }} {{ c.name }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>

              <mat-form-field appearance="outline">
                <mat-label>{{ i18n.tx('Notiz (optional)', 'Notes (optional)') }}</mat-label>
                <input matInput formControlName="notes" maxlength="500" />
              </mat-form-field>

              <button mat-flat-button color="primary" type="submit" [disabled]="assignForm.invalid || busy()">
                {{ i18n.tx('Zuordnung speichern', 'Save assignment') }}
              </button>
            </form>
          </div>

          <div>
            <h3>{{ i18n.tx('Kalibrierung hinterlegen (versioniert)', 'Add calibration (versioned)') }}</h3>
            <p class="ps-muted ps-small">
              {{ i18n.tx('Gespeicherte Rohwerte werden niemals überschrieben. Für kapazitive Sensoren darf der Trockenwert größer als der Nasswert sein.', 'Stored raw readings are never overwritten. For capacitive sensors, the dry value may be higher than the wet value.') }}
            </p>
            <form [formGroup]="calibrationForm" (ngSubmit)="addCalibration(detail.id)" class="ps-stack-form">
              <mat-form-field appearance="outline">
                <mat-label>{{ i18n.tx('Substrattyp', 'Substrate type') }}</mat-label>
                <mat-select formControlName="substrateType">
                  @for (opt of i18n.substrateOptions(); track opt.value) {
                    <mat-option [value]="opt.value">{{ opt.label }}</mat-option>
                  }
                </mat-select>
              </mat-form-field>

              <div class="ps-two-col">
                <mat-form-field appearance="outline">
                  <mat-label>{{ i18n.tx('Trocken-Rohwert', 'Dry raw value') }}</mat-label>
                  <input matInput type="number" step="any" formControlName="dryRawValue" required />
                </mat-form-field>

                <mat-form-field appearance="outline">
                  <mat-label>{{ i18n.tx('Nass-Rohwert', 'Wet raw value') }}</mat-label>
                  <input matInput type="number" step="any" formControlName="wetRawValue" required />
                </mat-form-field>
              </div>

              @if (calibrationForm.hasError('identicalBounds')) {
                <p class="ps-inline-error" role="alert">{{ i18n.tx('Trocken- und Nass-Rohwert dürfen nicht identisch sein.', 'Dry and wet raw values must not be identical.') }}</p>
              }

              <mat-form-field appearance="outline">
                <mat-label>{{ i18n.tx('Notiz (optional)', 'Notes (optional)') }}</mat-label>
                <input matInput formControlName="notes" maxlength="500" />
              </mat-form-field>

              <button mat-flat-button color="primary" type="submit" [disabled]="calibrationForm.invalid || busy()">
                {{ i18n.tx('Kalibrierung speichern', 'Save calibration') }}
              </button>
            </form>
          </div>
        </div>

        <div class="ps-history-columns">
          <div>
            <h3>{{ i18n.tx('Zuordnungshistorie', 'Assignment History') }} ({{ detail.assignments.length }})</h3>
            @if (detail.assignments.length === 0) {
              <p class="ps-muted ps-small">{{ i18n.tx('Noch keine Zuordnungen vorhanden.', 'No assignments yet.') }}</p>
            } @else {
              <ul class="ps-measurement-list">
                @for (a of detail.assignments; track a.id) {
                  <li>
                    <strong>{{ resolveAssignmentLabel(a) }}</strong>
                    <span class="ps-muted ps-small">
                      {{ i18n.tx('ab', 'from') }} {{ a.assignedFromUtc | date: 'short' }}
                      @if (a.assignedUntilUtc) {
                        {{ i18n.tx('bis', 'to') }} {{ a.assignedUntilUtc | date: 'short' }}
                      } @else {
                        ({{ i18n.tx('aktiv', 'active') }})
                      }
                    </span>
                  </li>
                }
              </ul>
            }
          </div>

          <div>
            <h3>{{ i18n.tx('Kalibrierungshistorie', 'Calibration History') }} ({{ detail.calibrations.length }})</h3>
            @if (detail.calibrations.length === 0) {
              <p class="ps-muted ps-small">{{ i18n.tx('Noch keine Kalibrierungen hinterlegt.', 'No calibrations added yet.') }}</p>
            } @else {
              <ul class="ps-measurement-list">
                @for (c of detail.calibrations; track c.id) {
                  <li>
                    <strong>{{ i18n.formatSubstrate(c.substrateType) }}: {{ c.dryRawValue }}–{{ c.wetRawValue }}</strong>
                    <span class="ps-muted ps-small">
                      {{ i18n.tx('ab', 'from') }} {{ c.validFromUtc | date: 'short' }}
                      @if (c.validUntilUtc) {
                        {{ i18n.tx('bis', 'to') }} {{ c.validUntilUtc | date: 'short' }}
                      } @else {
                        ({{ i18n.tx('aktiv', 'active') }})
                      }
                    </span>
                  </li>
                }
              </ul>
            }
          </div>
        </div>

        <div class="ps-measurements">
          <h3>{{ i18n.tx('Letzte Rohmessungen', 'Recent Raw Measurements') }} ({{ detail.recentMeasurements.length }})</h3>
          @if (detail.recentMeasurements.length === 0) {
            <p class="ps-muted ps-small">{{ i18n.tx('Noch keine Messwerte eingegangen.', 'No measurements received yet.') }}</p>
          } @else {
            <ul class="ps-measurement-list">
              @for (m of detail.recentMeasurements; track m.id) {
                <li>
                  <span>{{ m.observedAtUtc | date: 'short' }}</span>
                  <strong>{{ m.metricType }}: {{ m.rawValue }} {{ m.unit }}</strong>
                  <span class="ps-muted ps-small">{{ m.valueKind }} · {{ m.quality }}</span>
                </li>
              }
            </ul>
          }
        </div>
      </section>
    }
  `,
  styles: [`
    .ps-page-head {
      margin-bottom: 1.25rem;
      h1 {
        margin: 0 0 0.35rem;
      }
    }

    .ps-muted {
      color: var(--ps-text-muted);
      margin: 0;
    }

    .ps-small {
      font-size: 0.84rem;
    }

    .ps-inline-error {
      margin: -0.25rem 0 0.25rem;
      font-size: 0.82rem;
      color: var(--ps-danger-fg);
    }

    .ps-sensor-layout {
      display: grid;
      grid-template-columns: minmax(280px, 380px) 1fr;
      gap: 1rem;
      align-items: start;
    }

    @media (max-width: 860px) {
      .ps-sensor-layout {
        grid-template-columns: 1fr;
      }
    }

    .ps-section {
      padding: 1.15rem;
      h2 {
        margin: 0 0 0.85rem;
        font-size: 1.1rem;
      }
      h3 {
        margin: 0 0 0.35rem;
        font-size: 1rem;
      }
    }

    .ps-form-grid,
    .ps-stack-form {
      display: flex;
      flex-direction: column;
      gap: 0.6rem;
    }

    .ps-two-col {
      display: grid;
      grid-template-columns: 1fr 1fr;
      gap: 0.6rem;
    }

    @media (max-width: 600px) {
      .ps-two-col {
        grid-template-columns: 1fr;
      }
    }

    .ps-loading {
      display: flex;
      align-items: center;
      gap: 0.75rem;
      padding: 1rem 0;
    }

    .ps-sensor-cards {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }

    .ps-sensor-card {
      border: 1px solid var(--ps-border);
      border-radius: 10px;
      padding: 0.85rem;
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
    }

    .ps-sensor-card--selected {
      border-color: var(--ps-brand);
      background: var(--ps-surface-subtle);
    }

    .ps-sensor-card__head {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      gap: 0.75rem;
    }

    .ps-sensor-meta {
      display: flex;
      flex-wrap: wrap;
      gap: 0.5rem 1.1rem;
      font-size: 0.86rem;
    }

    .ps-detail-panel {
      margin-top: 1rem;
    }

    .ps-detail-panel__head {
      display: flex;
      justify-content: space-between;
      align-items: center;
      gap: 1rem;
      margin-bottom: 1rem;
    }

    .ps-detail-grid,
    .ps-history-columns {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(min(280px, 100%), 1fr));
      gap: 1.25rem;
    }

    .ps-history-columns,
    .ps-measurements {
      margin-top: 1.25rem;
      padding-top: 1rem;
      border-top: 1px solid var(--ps-border);
    }

    .ps-measurement-list {
      list-style: none;
      margin: 0.5rem 0 0;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 0.4rem;

      li {
        display: flex;
        flex-wrap: wrap;
        justify-content: space-between;
        gap: 0.5rem;
        padding: 0.4rem 0.6rem;
        border-radius: 6px;
        background: var(--ps-surface-subtle);
        font-size: 0.88rem;
      }
    }
  `]
})
export class SensorListComponent implements OnInit {
  private readonly api = inject(PlantApiService);
  private readonly fb = inject(FormBuilder);
  private readonly snackBar = inject(MatSnackBar);
  readonly i18n = inject(I18nService);

  readonly sensors = signal<SensorSummary[]>([]);
  readonly selectedSensor = signal<SensorDetail | null>(null);
  readonly activePlants = signal<PlantSummary[]>([]);
  readonly containers = signal<PlantContainer[]>([]);
  readonly loading = signal<boolean>(true);
  readonly busy = signal<boolean>(false);

  readonly sensorKindOptions = SENSOR_KIND_OPTIONS;
  readonly substrateOptions = SUBSTRATE_OPTIONS;

  readonly formatKind = formatSensorKindLabel;
  readonly formatFreshness = formatSensorFreshnessLabel;
  readonly formatSubstrate = formatSubstrateLabel;

  readonly createForm = this.fb.nonNullable.group({
    sourceSystem: ['http-push', [Validators.required, Validators.maxLength(64), Validators.pattern(SOURCE_SYSTEM_REGEX)]],
    externalDeviceId: ['', [Validators.required, Validators.maxLength(128), Validators.pattern(/\S/)]],
    displayName: ['', [Validators.required, Validators.maxLength(120), Validators.pattern(/\S/)]],
    sensorKind: ['CapacitiveSoilMoisture' as SensorKind, Validators.required],
    staleAfterMinutes: [180, [Validators.required, Validators.min(5), Validators.max(43200)]]
  });

  readonly assignForm = this.fb.nonNullable.group({
    target: ['', Validators.required],
    notes: ['', Validators.maxLength(500)]
  });

  readonly calibrationForm = this.fb.nonNullable.group(
    {
      substrateType: ['UniversalPottingMix' as SubstrateType, Validators.required],
      dryRawValue: [800, Validators.required],
      wetRawValue: [320, Validators.required],
      notes: ['', Validators.maxLength(500)]
    },
    { validators: distinctCalibrationBoundsValidator }
  );

  ngOnInit(): void {
    this.loadAll();
  }

  loadAll(): void {
    this.loading.set(true);
    this.api.listSensors(true).subscribe({
      next: (list) => {
        this.sensors.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.snackBar.open('Sensoren konnten nicht geladen werden.', 'OK', { duration: 4000 });
      }
    });

    this.api.listPlants({ includeArchived: false }).subscribe({
      next: (plants) => this.activePlants.set(plants)
    });

    this.api.listContainers().subscribe({
      next: (containers) => this.containers.set(containers)
    });
  }

  resolveAssignmentLabel(assignment: SensorAssignment | null): string {
    if (!assignment) {
      return 'Nicht zugeordnet';
    }

    if (assignment.plantId) {
      const plant = this.activePlants().find((p) => p.id === assignment.plantId);
      return plant ? `Pflanze: ${plant.primaryLabel}` : `Pflanze (${assignment.plantId.slice(0, 8)})`;
    }

    if (assignment.containerId) {
      const container = this.containers().find((c) => c.id === assignment.containerId);
      return container ? `Gefäß: ${container.name}` : `Gefäß (${assignment.containerId.slice(0, 8)})`;
    }

    return 'Nicht zugeordnet';
  }

  selectSensor(sensorId: string): void {
    this.api.getSensor(sensorId).subscribe({
      next: (detail) => {
        this.selectedSensor.set(detail);
        this.syncFormsForSelectedSensor(detail);
      },
      error: () => this.snackBar.open('Sensordetails konnten nicht geladen werden.', 'OK', { duration: 4000 })
    });
  }

  private syncFormsForSelectedSensor(detail: SensorDetail): void {
    let target = '';
    if (detail.activeAssignment?.plantId) {
      target = `plant:${detail.activeAssignment.plantId}`;
    } else if (detail.activeAssignment?.containerId) {
      target = `container:${detail.activeAssignment.containerId}`;
    }

    this.assignForm.reset({ target, notes: '' });

    const cal = detail.activeCalibration;
    this.calibrationForm.reset({
      substrateType: cal?.substrateType ?? 'UniversalPottingMix',
      dryRawValue: cal?.dryRawValue ?? 800,
      wetRawValue: cal?.wetRawValue ?? 320,
      notes: ''
    });
  }

  createSensor(): void {
    if (this.createForm.invalid || this.busy()) {
      return;
    }

    const v = this.createForm.getRawValue();
    this.busy.set(true);
    this.api
      .createSensor({
        sourceSystem: v.sourceSystem.trim().toLowerCase(),
        externalDeviceId: v.externalDeviceId.trim(),
        displayName: v.displayName.trim(),
        sensorKind: v.sensorKind,
        staleAfterMinutes: v.staleAfterMinutes
      })
      .subscribe({
        next: (created) => {
          this.busy.set(false);
          this.createForm.reset({
            sourceSystem: v.sourceSystem.trim().toLowerCase(),
            externalDeviceId: '',
            displayName: '',
            sensorKind: v.sensorKind,
            staleAfterMinutes: v.staleAfterMinutes
          });
          this.selectedSensor.set(created);
          this.syncFormsForSelectedSensor(created);
          this.snackBar.open('Sensor registriert.', 'OK', { duration: 3000 });
          this.loadAll();
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Sensor konnte nicht angelegt werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
  }

  assignSensor(sensorId: string): void {
    if (this.assignForm.invalid || this.busy()) {
      return;
    }

    const v = this.assignForm.getRawValue();
    const isPlant = v.target.startsWith('plant:');
    const targetId = v.target.replace(/^(plant|container):/, '');

    this.busy.set(true);
    this.api
      .assignSensor(sensorId, {
        plantId: isPlant ? targetId : null,
        containerId: isPlant ? null : targetId,
        assignedFromUtc: null,
        notes: v.notes.trim() || null
      })
      .subscribe({
        next: (updated) => {
          this.busy.set(false);
          this.selectedSensor.set(updated);
          this.syncFormsForSelectedSensor(updated);
          this.snackBar.open('Sensorzuordnung gespeichert.', 'OK', { duration: 3000 });
          this.loadAll();
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Zuordnung fehlgeschlagen.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
  }

  unassign(sensorId: string): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api.unassignSensor(sensorId).subscribe({
      next: (updated) => {
        this.busy.set(false);
        this.selectedSensor.set(updated);
        this.syncFormsForSelectedSensor(updated);
        this.snackBar.open('Sensorzuordnung gelöst.', 'OK', { duration: 3000 });
        this.loadAll();
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Zuordnung konnte nicht gelöst werden.', 'OK', { duration: 4000 });
      }
    });
  }

  addCalibration(sensorId: string): void {
    if (this.calibrationForm.invalid || this.busy()) {
      return;
    }

    const v = this.calibrationForm.getRawValue();
    this.busy.set(true);
    this.api
      .addSensorCalibration(sensorId, {
        substrateType: v.substrateType,
        dryRawValue: Number(v.dryRawValue),
        wetRawValue: Number(v.wetRawValue),
        validFromUtc: null,
        notes: v.notes.trim() || null
      })
      .subscribe({
        next: (updated) => {
          this.busy.set(false);
          this.selectedSensor.set(updated);
          this.syncFormsForSelectedSensor(updated);
          this.snackBar.open('Kalibrierung gespeichert (Rohwerte unverändert).', 'OK', { duration: 3500 });
          this.loadAll();
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Kalibrierung fehlgeschlagen.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
  }
}
