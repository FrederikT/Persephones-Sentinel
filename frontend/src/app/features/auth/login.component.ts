import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { Router } from '@angular/router';
import { AuthStatus } from '../../core/models/plant.models';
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
        <h1>{{ isSetupMode() ? 'Administrator einrichten' : 'Anmeldung' }}</h1>
        <p class="ps-auth-sub">
          @if (isSetupMode()) {
            Erstelle das erste Benutzerkonto für Persephone's Sentinel (Passwort mind. 10 Zeichen).
          } @else {
            Melde dich an, um auf deine Pflanzen und Pflegehistorie zuzugreifen.
          }
        </p>

        @if (errorMessage()) {
          <div class="ps-error-banner" role="alert">{{ errorMessage() }}</div>
        }

        <form [formGroup]="form" (ngSubmit)="submit()" class="ps-auth-form">
          <mat-form-field appearance="outline">
            <mat-label>Benutzername</mat-label>
            <input matInput formControlName="username" autocomplete="username" required />
          </mat-form-field>

          @if (isSetupMode()) {
            <mat-form-field appearance="outline">
              <mat-label>Anzeigename (optional)</mat-label>
              <input matInput formControlName="displayName" />
            </mat-form-field>

            @if (status()?.requiresSetupToken) {
              <mat-form-field appearance="outline">
                <mat-label>Setup-Token (X-Setup-Token)</mat-label>
                <input matInput type="password" formControlName="setupToken" required />
              </mat-form-field>
            }
          }

          <mat-form-field appearance="outline">
            <mat-label>Passwort</mat-label>
            <input
              matInput
              type="password"
              formControlName="password"
              [attr.autocomplete]="isSetupMode() ? 'new-password' : 'current-password'"
              required />
            @if (isSetupMode() && form.controls.password.invalid && form.controls.password.touched) {
              <mat-error>Mindestens 10 Zeichen erforderlich.</mat-error>
            }
          </mat-form-field>

          <button mat-flat-button color="primary" type="submit" [disabled]="busy() || form.invalid">
            <mat-icon>{{ isSetupMode() ? 'person_add' : 'login' }}</mat-icon>
            {{ isSetupMode() ? 'Konto anlegen & anmelden' : 'Anmelden' }}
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
