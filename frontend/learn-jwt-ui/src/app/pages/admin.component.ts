import { JsonPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { API_BASE_URL, errorMessage } from '../core/api';

/** Reached only through roleGuard('Admin'); the API checks the role again on its side. */
@Component({
  selector: 'app-admin',
  standalone: true,
  imports: [JsonPipe],
  template: `
    <section class="card">
      <h2>Admin area</h2>
      <p class="muted">
        The route guard let you in because your token has the Admin role. The guard is only a
        convenience: <code>[Authorize(Roles = "Admin")]</code> on the API is what actually protects the data.
      </p>
      @if (error()) {
        <div class="alert danger">{{ error() }}</div>
      } @else {
        <pre>{{ (data() ?? 'Loading…') | json }}</pre>
      }
    </section>
  `,
})
export class AdminComponent {
  readonly data = signal<unknown>(null);
  readonly error = signal<string | null>(null);

  constructor() {
    inject(HttpClient)
      .get(`${inject(API_BASE_URL)}/api/demo/admin`)
      .subscribe({ next: d => this.data.set(d), error: e => this.error.set(errorMessage(e)) });
  }
}
