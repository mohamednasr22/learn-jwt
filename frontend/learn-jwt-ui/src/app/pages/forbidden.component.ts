import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-forbidden',
  standalone: true,
  imports: [RouterLink],
  template: `
    <section class="card center">
      <h2>403 · Not allowed</h2>
      <p class="muted">You are signed in, but your token does not carry the role this page needs.</p>
      <a class="btn" routerLink="/">Back to home</a>
    </section>
  `,
})
export class ForbiddenComponent {}
