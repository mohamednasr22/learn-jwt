import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../auth/auth.service';
import { API_BASE_URL, errorMessage } from '../core/api';

interface Note {
  id: string;
  title: string;
  body: string | null;
  createdByName: string;
  createdAt: string;
}

/**
 * Tenant-owned data. The page sends no tenant id anywhere: the API reads it from the
 * token, so signing in as another company shows a different list.
 */
@Component({
  selector: 'app-notes',
  standalone: true,
  imports: [ReactiveFormsModule, DatePipe],
  template: `
    <section class="card">
      <h2>Notes of {{ auth.tenantName() }}</h2>
      <p class="muted">Only members of your tenant see these. Sign in with an account from another company to see a different list.</p>

      <form class="stack" [formGroup]="form" (ngSubmit)="add()">
        <input class="input" placeholder="Title" formControlName="title" />
        <textarea class="input" placeholder="Details (optional)" formControlName="body"></textarea>
        <button class="btn primary" type="submit" [disabled]="form.invalid || busy()">Add note</button>
      </form>
      @if (error()) { <div class="alert danger">{{ error() }}</div> }
    </section>

    <section class="card">
      @if (notes().length === 0) {
        <p class="muted">No notes yet.</p>
      } @else {
        <ul class="list">
          @for (note of notes(); track note.id) {
            <li>
              <div class="row between">
                <b>{{ note.title }}</b>
                <button class="btn small" type="button" (click)="remove(note)">Delete</button>
              </div>
              @if (note.body) { <p>{{ note.body }}</p> }
              <p class="muted">{{ note.createdByName }} · {{ note.createdAt | date: 'short' }}</p>
            </li>
          }
        </ul>
      }
    </section>
  `,
})
export class NotesComponent {
  private readonly http = inject(HttpClient);
  private readonly url = `${inject(API_BASE_URL)}/api/notes`;
  readonly auth = inject(AuthService);

  readonly notes = signal<Note[]>([]);
  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  readonly form = inject(FormBuilder).nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    body: [''],
  });

  constructor() {
    this.load();
  }

  load() {
    this.http.get<Note[]>(this.url).subscribe({
      next: n => this.notes.set(n),
      error: e => this.error.set(errorMessage(e)),
    });
  }

  add() {
    if (this.form.invalid) return;
    this.busy.set(true);
    this.error.set(null);
    const { title, body } = this.form.getRawValue();
    this.http.post<Note>(this.url, { title, body: body || null }).subscribe({
      next: note => {
        this.notes.update(list => [note, ...list]);
        this.form.reset();
        this.busy.set(false);
      },
      error: e => {
        this.error.set(errorMessage(e));
        this.busy.set(false);
      },
    });
  }

  remove(note: Note) {
    this.error.set(null);
    this.http.delete(`${this.url}/${note.id}`).subscribe({
      next: () => this.notes.update(list => list.filter(n => n.id !== note.id)),
      error: e => this.error.set(errorMessage(e)),
    });
  }
}
