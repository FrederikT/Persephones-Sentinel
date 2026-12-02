import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Router } from '@angular/router';
import { AuthStatus } from '../../core/models/plant.models';
import { I18nService } from '../../core/services/i18n.service';
import { PlantApiService } from '../../core/services/plant-api.service';

@Component({
  selector: 'ps-login',
  standalone: true,
  imports: [
    ReactiveFormsModule,
    MatFormFieldModule,
    MatInputModule,
    MatButtonModule,
    MatIconModule
  ],
  template: `
    <section class="ps-auth-wrap">
      <div class="ps-card ps-auth-card">
        <h1>{{ isSetupMode() ? i18n.tx('Administrator einrichten', 'Set up administrator') : i18n.tx('Anmeldung', 'Sign in') }}</h1>
        <p class="ps-auth-sub">
          @if (isSetupMode()) {
            {{ i18n.tx("Erstelle das erste Benutzerkonto für Persephone's Sentinel (Passwort mind. 10 Zeichen).", "Create the initial user account for Persephone's Sentinel (password min. 10 characters).") }}
          } @else {
            {{ i18n.tx('Melde dich an, um auf deine Pflanzen und Pflegehistorie zuzugreifen.', 'Sign in to access your plants and care history.') }}
          }
        </p>

        @if (errorMessage()) {
          <div class="ps-error-banner" role="alert">{{ errorMessage() }}</div>
        }

        <form [formGroup]="form" (ngSubmit)="submit()" class="ps-auth-form">
          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Benutzername', 'Username') }}</mat-label>
            <input matInput formControlName="username" autocomplete="username" required />
          </mat-form-field>

          @if (isSetupMode()) {
            <mat-form-field appearance="outline">
              <mat-label>{{ i18n.tx('Anzeigename (optional)', 'Display name (optional)') }}</mat-label>
              <input matInput formControlName="displayName" />
            </mat-form-field>

            @if (status()?.requiresSetupToken) {
              <mat-form-field appearance="outline">
                <mat-label>{{ i18n.tx('Setup-Token (X-Setup-Token)', 'Setup token (X-Setup-Token)') }}</mat-label>
                <input matInput type="password" formControlName="setupToken" required />
              </mat-form-field>
            }
          }

          <mat-form-field appearance="outline">
            <mat-label>{{ i18n.tx('Passwort', 'Password') }}</mat-label>
            <input
              matInput
              type="password"
              formControlName="password"
              [attr.autocomplete]="isSetupMode() ? 'new-password' : 'current-password'"
              required />
            @if (isSetupMode() && form.controls.password.invalid && form.controls.password.touched) {
              <mat-error>{{ i18n.tx('Mindestens 10 Zeichen erforderlich.', 'At least 10 characters required.') }}</mat-error>
            }
          </mat-form-field>

          <button mat-flat-button color="primary" type="submit" [disabled]="busy() || form.invalid">
            <mat-icon>{{ isSetupMode() ? 'person_add' : 'login' }}</mat-icon>
            {{ isSetupMode() ? i18n.tx('Konto anlegen & anmelden', 'Create account & sign in') : i18n.tx('Anmelden', 'Sign in') }}
          </button>
        </form>
      </div>
    </section>
  `,
  styles: [`
    .ps-auth-wrap {
      display: flex;
      justify-content: center;
      padding: 2rem 0;
    }

    .ps-auth-card {
      width: min(440px, 100%);
      padding: 1.5rem;

      h1 {
        margin: 0 0 0.35rem;
        font-size: 1.45rem;
        color: var(--ps-brand);
      }
    }

    .ps-auth-sub {
      margin: 0 0 1rem;
      color: var(--ps-text-muted);
      font-size: 0.9rem;
    }

    .ps-auth-form {
      display: flex;
      flex-direction: column;
      gap: 0.75rem;
    }
  `]
})
export class LoginComponent implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(PlantApiService);
  private readonly router = inject(Router);
  readonly i18n = inject(I18nService);

  readonly status = signal<AuthStatus | null>(null);
  readonly busy = signal<boolean>(false);
  readonly errorMessage = signal<string | null>(null);

  readonly form = this.fb.nonNullable.group({
    username: ['', [Validators.required, Validators.minLength(3), Validators.maxLength(64)]],
    displayName: [''],
    setupToken: [''],
    password: ['', [Validators.required, Validators.minLength(1), Validators.maxLength(128)]]
  });

  isSetupMode(): boolean {
    const s = this.status();
    return Boolean(s && !s.hasConfiguredUser);
  }

  ngOnInit(): void {
    this.api.getAuthStatus().subscribe({
      next: (s) => {
        this.status.set(s);
        if (!s.isAuthRequired || s.isAuthenticated) {
          void this.router.navigate(['/']);
          return;
        }
        if (!s.hasConfiguredUser) {
          this.form.controls.password.setValidators([Validators.required, Validators.minLength(10)]);
          this.form.controls.password.updateValueAndValidity();
        }
      },
      error: () => {
        this.errorMessage.set('Authentifizierungsstatus konnte nicht geladen werden.');
      }
    });
  }

  submit(): void {
    if (this.form.invalid || this.busy()) {
      return;
    }

    const v = this.form.getRawValue();
    this.busy.set(true);
    this.errorMessage.set(null);

    const req$ = this.isSetupMode()
      ? this.api.setupAdmin(v.username.trim(), v.displayName.trim() || null, v.password, v.setupToken)
      : this.api.login(v.username.trim(), v.password);

    req$.subscribe({
      next: () => {
        this.busy.set(false);
        void this.router.navigate(['/']);
      },
      error: (err) => {
        this.busy.set(false);
        this.errorMessage.set(err?.error?.detail ?? 'Anmeldung fehlgeschlagen.');
      }
    });
  }
}
