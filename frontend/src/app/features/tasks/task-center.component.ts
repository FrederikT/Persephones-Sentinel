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
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { RouterLink } from '@angular/router';
import {
  CareTask,
  NotificationRecord,
  formatTaskPriorityLabel
} from '../../core/models/plant.models';
import { I18nService } from '../../core/services/i18n.service';
import { PlantApiService } from '../../core/services/plant-api.service';

@Component({
  selector: 'ps-task-center',
  standalone: true,
  imports: [
    DatePipe,
    RouterLink,
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressSpinnerModule,
    MatSnackBarModule
  ],
  template: `
    <section class="ps-page-head">
      <div>
        <h1>{{ i18n.t('tasks.title') }}</h1>
        <p class="ps-muted">
          {{ i18n.t('tasks.subtitle') }}
        </p>
      </div>
      <div class="ps-head-actions">
        <button mat-stroked-button type="button" [disabled]="busy()" (click)="dispatchSummary()">
          <mat-icon>summarize</mat-icon>
          {{ i18n.t('tasks.dispatchSummary') }}
        </button>
      </div>
    </section>

    <div class="ps-task-layout">
      <section class="ps-card ps-section">
        <div class="ps-section-head">
          <h2>{{ i18n.t('tasks.prioritized') }} ({{ tasks().length }})</h2>
          <mat-checkbox [checked]="showSnoozed()" (change)="toggleShowSnoozed($event.checked)">
            {{ i18n.t('tasks.showSnoozed') }}
          </mat-checkbox>
        </div>

        @if (loading()) {
          <div class="ps-loading">
            <mat-spinner diameter="32" />
            <span>{{ i18n.t('tasks.loading') }}</span>
          </div>
        } @else if (tasks().length === 0) {
          <p class="ps-muted">{{ i18n.t('tasks.empty') }}</p>
        } @else {
          <div class="ps-task-list">
            @for (task of tasks(); track task.plantId + ':' + task.category) {
              <article class="ps-task-card" [class.ps-task-card--snoozed]="task.isSnoozed">
                <div class="ps-task-card__head">
                  <div>
                    <a [routerLink]="['/plants', task.plantId]" class="ps-task-card__plant">
                      {{ task.plantLabel }}
                    </a>
                    @if (task.locationName) {
                      <span class="ps-muted ps-small"> · {{ task.locationName }}</span>
                    }
                    <div class="ps-task-card__title">{{ i18n.localizeServerText(task.title) }}</div>
                  </div>
                  <span
                    class="ps-badge"
                    [class.ps-badge--conflict]="task.priority === 'Critical'"
                    [class.ps-badge--check]="task.priority === 'CareRecommended' || task.priority === 'Check'"
                    [class.ps-badge--unknown]="task.priority === 'Info'">
                    {{ i18n.formatTaskPriority(task.priority) }}
                  </span>
                </div>

                <p class="ps-task-card__reason">
                  <strong>{{ i18n.localizeServerText(task.dataBasisLabel) }}:</strong> {{ i18n.localizeServerText(task.reason) }}
                </p>
                <p class="ps-muted ps-small">{{ i18n.localizeServerText(task.resolvingActionHint) }}</p>

                <div class="ps-task-card__actions">
                  <a mat-stroked-button [routerLink]="['/plants', task.plantId]">{{ i18n.t('tasks.goToPlant') }}</a>

                  @if (task.isSnoozed) {
                    <span class="ps-muted ps-small">
                      {{ i18n.t('tasks.snoozedUntil') }} {{ task.snoozedUntilUtc | date: 'dd.MM.yyyy, HH:mm' }}
                    </span>
                    <button mat-button type="button" [disabled]="busy()" (click)="clearSnooze(task)">
                      {{ i18n.t('tasks.unsnooze') }}
                    </button>
                  } @else {
                    <button mat-button type="button" [disabled]="busy()" (click)="snooze(task, 1)">
                      {{ i18n.t('tasks.snooze1d') }}
                    </button>
                    <button mat-button type="button" [disabled]="busy()" (click)="snooze(task, 3)">
                      {{ i18n.t('tasks.snooze3d') }}
                    </button>
                    <button mat-button type="button" [disabled]="busy()" (click)="snooze(task, 7)">
                      {{ i18n.t('tasks.snooze7d') }}
                    </button>
                  }
                </div>
              </article>
            }
          </div>
        }
      </section>

      <div class="ps-side-col">
        <section class="ps-card ps-section">
          <div class="ps-section-head">
            <h2>{{ i18n.tx('Benachrichtigungen', 'Notifications') }} ({{ notifications().length }})</h2>
            @if (notifications().length > 0) {
              <button mat-button type="button" [disabled]="busy()" (click)="markAllRead()">
                {{ i18n.tx('Alle gelesen', 'Mark all read') }}
              </button>
            }
          </div>

          @if (notifications().length === 0) {
            <p class="ps-muted ps-small">{{ i18n.tx('Noch keine Benachrichtigungen vorhanden.', 'No notifications yet.') }}</p>
          } @else {
            <ul class="ps-notif-list">
              @for (n of notifications(); track n.id) {
                <li [class.ps-notif-item--unread]="!n.isRead">
                  <div class="ps-notif-item__head">
                    <strong>{{ n.title }}</strong>
                    <span class="ps-muted ps-small">{{ n.createdAtUtc | date: 'dd.MM., HH:mm' }}</span>
                  </div>
                  <p class="ps-notif-item__msg">{{ n.message }}</p>
                  @if (n.deliveryError) {
                    <p class="ps-inline-error">{{ i18n.tx('Webhook-Hinweis:', 'Webhook notice:') }} {{ n.deliveryError }}</p>
                  }
                  @if (!n.isRead) {
                    <button mat-button type="button" [disabled]="busy()" (click)="markRead(n.id)">
                      {{ i18n.tx('Als gelesen markieren', 'Mark as read') }}
                    </button>
                  }
                </li>
              }
            </ul>
          }
        </section>

        <section class="ps-card ps-section">
          <h2>{{ i18n.tx('Benachrichtigungseinstellungen', 'Notification Settings') }}</h2>
          <form [formGroup]="prefForm" (ngSubmit)="savePreferences()" class="ps-pref-form">
            <mat-checkbox formControlName="dailySummaryEnabled">
              {{ i18n.tx('Tägliche Pflegezusammenfassung aktivieren', 'Enable daily care summary') }}
            </mat-checkbox>

            <div class="ps-two-col">
              <mat-form-field appearance="outline">
                <mat-label>{{ i18n.tx('Uhrzeit (0–23 Uhr)', 'Hour (0–23)') }}</mat-label>
                <input matInput type="number" step="1" min="0" max="23" formControlName="dailySummaryHourLocal" />
                @if (prefForm.controls.dailySummaryHourLocal.invalid) {
                  <mat-error>{{ i18n.tx('Ganze Zahl zwischen 0 und 23 erforderlich.', 'Whole number between 0 and 23 required.') }}</mat-error>
                }
              </mat-form-field>

              <mat-form-field appearance="outline">
                <mat-label>{{ i18n.tx('Zeitzone (IANA / System)', 'Time zone (IANA / System)') }}</mat-label>
                <input matInput formControlName="timeZoneId" [placeholder]="i18n.tx('z. B. UTC oder Europe/Berlin', 'e.g. UTC or Europe/Berlin')" />
                @if (prefForm.controls.timeZoneId.invalid) {
                  <mat-error>{{ i18n.tx('Bitte eine gültige Zeitzonen-ID angeben.', 'Please enter a valid time zone ID.') }}</mat-error>
                }
              </mat-form-field>
            </div>

            <mat-checkbox formControlName="criticalAlertsEnabled">
              {{ i18n.tx('Kritische Sofortmeldungen aktivieren (optional, Opt-in)', 'Enable critical immediate alerts (optional, opt-in)') }}
            </mat-checkbox>

            <mat-form-field appearance="outline">
              <mat-label>{{ i18n.tx('Mindestabstand gegen Meldungsschleifen (Std., 1–168)', 'Minimum repeat interval (hours, 1–168)') }}</mat-label>
              <input matInput type="number" step="1" min="1" max="168" formControlName="minRepeatIntervalHours" />
              @if (prefForm.controls.minRepeatIntervalHours.invalid) {
                <mat-error>{{ i18n.tx('Ganze Zahl zwischen 1 und 168 erforderlich.', 'Whole number between 1 and 168 required.') }}</mat-error>
              }
            </mat-form-field>

            <mat-checkbox formControlName="webhookEnabled">
              {{ i18n.tx('Optionalen Webhook-Kanal nutzen (z. B. ntfy / Gotify)', 'Use optional webhook channel (e.g. ntfy / Gotify)') }}
            </mat-checkbox>

            @if (prefForm.controls.webhookEnabled.value) {
              <mat-form-field appearance="outline">
                <mat-label>{{ i18n.tx('Webhook-URL (https:// oder lokales http://)', 'Webhook URL (https:// or local http://)') }}</mat-label>
                <input matInput formControlName="webhookUrl" placeholder="https://notify.example.local/sentinel" />
              </mat-form-field>
              @if (prefForm.hasError('webhookUrlRequired')) {
                <p class="ps-inline-error" role="alert">{{ i18n.tx('Bei aktiviertem Webhook ist eine gültige HTTP(S)-URL erforderlich.', 'A valid HTTP(S) URL is required when webhooks are enabled.') }}</p>
              }
            }

            <button mat-flat-button color="primary" type="submit" [disabled]="prefForm.invalid || busy()">
              {{ i18n.tx('Einstellungen speichern', 'Save settings') }}
            </button>
          </form>
        </section>
      </div>
    </div>
  `,
  styles: [`
    .ps-page-head {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: flex-start;
      gap: 1rem;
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
      margin: 0.25rem 0 0;
      font-size: 0.82rem;
      color: var(--ps-danger-fg);
    }

    .ps-task-layout {
      display: grid;
      grid-template-columns: minmax(320px, 1.35fr) minmax(280px, 1fr);
      gap: 1rem;
      align-items: start;
    }

    @media (max-width: 900px) {
      .ps-task-layout {
        grid-template-columns: 1fr;
      }
    }

    .ps-side-col {
      display: flex;
      flex-direction: column;
      gap: 1rem;
    }

    .ps-section {
      padding: 1.15rem;
      h2 {
        margin: 0;
        font-size: 1.1rem;
      }
    }

    .ps-section-head {
      display: flex;
      flex-wrap: wrap;
      justify-content: space-between;
      align-items: center;
      gap: 0.5rem;
      margin-bottom: 0.85rem;
    }

    .ps-loading {
      display: flex;
      align-items: center;
      gap: 0.75rem;
      padding: 1rem 0;
    }

    .ps-task-list {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }

    .ps-task-card {
      border: 1px solid var(--ps-border);
      border-radius: 10px;
      padding: 0.85rem;
      display: flex;
      flex-direction: column;
      gap: 0.4rem;
    }

    .ps-task-card--snoozed {
      opacity: 0.72;
      background: var(--ps-surface-subtle);
    }

    .ps-task-card__head {
      display: flex;
      justify-content: space-between;
      align-items: flex-start;
      gap: 0.75rem;
    }

    .ps-task-card__plant {
      font-weight: 700;
      color: var(--ps-brand);
      text-decoration: none;
    }

    .ps-task-card__title {
      font-weight: 600;
      margin-top: 0.15rem;
    }

    .ps-task-card__reason {
      margin: 0.15rem 0 0;
      font-size: 0.9rem;
    }

    .ps-task-card__actions {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.4rem;
      margin-top: 0.35rem;
    }

    .ps-notif-list {
      list-style: none;
      margin: 0;
      padding: 0;
      display: flex;
      flex-direction: column;
      gap: 0.65rem;

      li {
        border: 1px solid var(--ps-border);
        border-radius: 8px;
        padding: 0.7rem;
      }
    }

    .ps-notif-item--unread {
      border-color: var(--ps-brand);
      background: var(--ps-surface-subtle);
    }

    .ps-notif-item__head {
      display: flex;
      justify-content: space-between;
      gap: 0.5rem;
      font-size: 0.9rem;
    }

    .ps-notif-item__msg {
      margin: 0.35rem 0 0;
      font-size: 0.85rem;
      white-space: pre-line;
    }

    .ps-pref-form {
      display: flex;
      flex-direction: column;
      gap: 0.65rem;
      margin-top: 0.75rem;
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

      .ps-head-actions,
      .ps-head-actions button {
        width: 100%;
      }
    }
  `]
})
export class TaskCenterComponent implements OnInit {
  private readonly api = inject(PlantApiService);
  private readonly fb = inject(FormBuilder);
  private readonly snackBar = inject(MatSnackBar);
  readonly i18n = inject(I18nService);

  readonly tasks = signal<CareTask[]>([]);
  readonly notifications = signal<NotificationRecord[]>([]);
  readonly showSnoozed = signal<boolean>(true);
  readonly loading = signal<boolean>(true);
  readonly busy = signal<boolean>(false);

  readonly formatPriority = formatTaskPriorityLabel;

  readonly prefForm = this.fb.nonNullable.group(
    {
      dailySummaryEnabled: [true],
      dailySummaryHourLocal: [8, [Validators.required, Validators.min(0), Validators.max(23), Validators.pattern(/^\d+$/)]],
      timeZoneId: ['UTC', [Validators.required, Validators.maxLength(64), Validators.pattern(/\S/)]],
      criticalAlertsEnabled: [false],
      webhookEnabled: [false],
      webhookUrl: ['', Validators.maxLength(500)],
      minRepeatIntervalHours: [24, [Validators.required, Validators.min(1), Validators.max(168), Validators.pattern(/^\d+$/)]]
    },
    {
      validators: (group: AbstractControl): ValidationErrors | null => {
        const enabled = Boolean(group.get('webhookEnabled')?.value);
        const url = String(group.get('webhookUrl')?.value ?? '').trim();
        if (enabled && !/^https?:\/\/\S+$/i.test(url)) {
          return { webhookUrlRequired: true };
        }
        return null;
      }
    }
  );

  ngOnInit(): void {
    this.loadTasks();
    this.loadNotifications();
    this.loadPreferences();
  }

  toggleShowSnoozed(checked: boolean): void {
    this.showSnoozed.set(checked);
    this.loadTasks();
  }

  loadTasks(): void {
    this.loading.set(true);
    this.api.listTasks(this.showSnoozed()).subscribe({
      next: (list) => {
        this.tasks.set(list);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.snackBar.open('Aufgaben konnten nicht geladen werden.', 'OK', { duration: 4000 });
      }
    });
  }

  loadNotifications(): void {
    this.api.listNotifications(false, 30).subscribe({
      next: (list) => this.notifications.set(list),
      error: () => this.snackBar.open('Benachrichtigungen konnten nicht geladen werden.', 'OK', { duration: 4000 })
    });
  }

  loadPreferences(): void {
    this.api.getNotificationPreferences().subscribe({
      next: (pref) => {
        this.prefForm.reset({
          dailySummaryEnabled: pref.dailySummaryEnabled,
          dailySummaryHourLocal: pref.dailySummaryHourLocal,
          timeZoneId: pref.timeZoneId,
          criticalAlertsEnabled: pref.criticalAlertsEnabled,
          webhookEnabled: pref.webhookEnabled,
          webhookUrl: pref.webhookUrl ?? '',
          minRepeatIntervalHours: pref.minRepeatIntervalHours
        });
      },
      error: () => this.snackBar.open('Benachrichtigungseinstellungen konnten nicht geladen werden.', 'OK', { duration: 4000 })
    });
  }

  snooze(task: CareTask, days: number): void {
    if (this.busy()) {
      return;
    }

    const until = new Date(Date.now() + days * 24 * 60 * 60 * 1000).toISOString();
    this.busy.set(true);
    this.api
      .snoozeTask({
        plantId: task.plantId,
        category: task.category,
        snoozedUntilUtc: until,
        reason: `Um ${days} Tag(e) verschoben`
      })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.snackBar.open(`Aufgabe um ${days} Tag(e) verschoben (kein Pflegeeintrag erzeugt).`, 'OK', { duration: 3500 });
          this.loadTasks();
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Verschieben fehlgeschlagen.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
  }

  clearSnooze(task: CareTask): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api.clearTaskSnooze(task.plantId, task.category).subscribe({
      next: () => {
        this.busy.set(false);
        this.snackBar.open('Wiedervorlage aufgehoben.', 'OK', { duration: 3000 });
        this.loadTasks();
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Wiedervorlage konnte nicht aufgehoben werden.', 'OK', { duration: 4000 });
      }
    });
  }

  markRead(id: string): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api.markNotificationRead(id).subscribe({
      next: () => {
        this.busy.set(false);
        this.loadNotifications();
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Benachrichtigung konnte nicht aktualisiert werden.', 'OK', { duration: 4000 });
      }
    });
  }

  markAllRead(): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api.markAllNotificationsRead().subscribe({
      next: () => {
        this.busy.set(false);
        this.snackBar.open('Alle Benachrichtigungen als gelesen markiert.', 'OK', { duration: 3000 });
        this.loadNotifications();
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Benachrichtigungen konnten nicht als gelesen markiert werden.', 'OK', { duration: 4000 });
      }
    });
  }

  dispatchSummary(): void {
    if (this.busy()) {
      return;
    }

    this.busy.set(true);
    this.api.dispatchNotificationSummary(true).subscribe({
      next: (res) => {
        this.busy.set(false);
        const msg =
          res.createdCount > 0
            ? `${res.createdCount} Benachrichtigung(en) erstellt.`
            : 'Für heute liegt bereits eine Zusammenfassung vor (Duplikat unterdrückt).';
        this.snackBar.open(msg, 'OK', { duration: 4000 });
        this.loadNotifications();
      },
      error: () => {
        this.busy.set(false);
        this.snackBar.open('Zusammenfassung konnte nicht erstellt werden.', 'OK', { duration: 4000 });
      }
    });
  }

  savePreferences(): void {
    if (this.prefForm.invalid || this.busy()) {
      return;
    }

    const v = this.prefForm.getRawValue();
    this.busy.set(true);
    this.api
      .updateNotificationPreferences({
        dailySummaryEnabled: v.dailySummaryEnabled,
        dailySummaryHourLocal: Number(v.dailySummaryHourLocal),
        timeZoneId: v.timeZoneId.trim() || 'UTC',
        criticalAlertsEnabled: v.criticalAlertsEnabled,
        webhookEnabled: v.webhookEnabled,
        webhookUrl: v.webhookUrl.trim() || null,
        minRepeatIntervalHours: Number(v.minRepeatIntervalHours)
      })
      .subscribe({
        next: (saved) => {
          this.busy.set(false);
          this.prefForm.reset({
            dailySummaryEnabled: saved.dailySummaryEnabled,
            dailySummaryHourLocal: saved.dailySummaryHourLocal,
            timeZoneId: saved.timeZoneId,
            criticalAlertsEnabled: saved.criticalAlertsEnabled,
            webhookEnabled: saved.webhookEnabled,
            webhookUrl: saved.webhookUrl ?? '',
            minRepeatIntervalHours: saved.minRepeatIntervalHours
          });
          this.snackBar.open('Benachrichtigungseinstellungen gespeichert.', 'OK', { duration: 3000 });
        },
        error: (err) => {
          this.busy.set(false);
          const detail = err?.error?.detail ?? 'Einstellungen konnten nicht gespeichert werden.';
          this.snackBar.open(detail, 'OK', { duration: 4500 });
        }
      });
  }
}
