import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../auth/auth.service';
import { API_BASE_URL, errorMessage } from '../core/api';

interface Member {
  id: string;
  email: string;
  fullName: string;
  isActive: boolean;
  roles: string[];
}

/** Tenant Admin: list the members of the tenant and add new ones (they join this tenant). */
@Component({
  selector: 'app-team',
  standalone: true,
  imports: [ReactiveFormsModule],
  template: `
    <section class="card">
      <h2>Team of {{ auth.tenantName() }}</h2>
      <ul class="list">
        @for (m of members(); track m.id) {
          <li class="row between">
            <span><b>{{ m.fullName }}</b> · <span class="muted">{{ m.email }}</span></span>
            <span>@for (r of m.roles; track r) { <span class="badge">{{ r }}</span> }</span>
          </li>
        }
      </ul>
    </section>

    <section class="card">
      <h2>Add a member</h2>
      <p class="muted">The new user joins your tenant: the API takes the tenant from your token, not from this form.</p>
      @if (error()) { <div class="alert danger">{{ error() }}</div> }
      <form class="stack" [formGroup]="form" (ngSubmit)="add()">
        <input class="input" placeholder="Full name" formControlName="fullName" />
        <input class="input" placeholder="Email" type="email" formControlName="email" />
        <input class="input" placeholder="Password (8+ chars, upper, lower, digit, symbol)" type="password" formControlName="password" />
        <select class="input" formControlName="role">
          <option value="User">User</option>
          <option value="Admin">Admin</option>
        </select>
        <button class="btn primary" type="submit" [disabled]="form.invalid || busy()">Add member</button>
      </form>
    </section>
  `,
})
export class TeamComponent {
  private readonly http = inject(HttpClient);
  private readonly url = `${inject(API_BASE_URL)}/api/tenant/users`;
  readonly auth = inject(AuthService);

  readonly members = signal<Member[]>([]);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly form = inject(FormBuilder).nonNullable.group({
    fullName: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
    role: ['User', Validators.required],
  });

  constructor() {
    this.http.get<Member[]>(this.url).subscribe({
      next: m => this.members.set(m),
      error: e => this.error.set(errorMessage(e)),
    });
  }

  add() {
    if (this.form.invalid) return;
    this.busy.set(true);
    this.error.set(null);
    this.http.post<Member>(this.url, this.form.getRawValue()).subscribe({
      next: m => {
        this.members.update(list => [...list, m]);
        this.form.reset({ fullName: '', email: '', password: '', role: 'User' });
        this.busy.set(false);
      },
      error: e => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }
}
