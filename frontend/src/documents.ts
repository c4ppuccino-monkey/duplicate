import { Component, inject, ChangeDetectionStrategy } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { DatePipe } from '@angular/common';
import { finalize } from 'rxjs';
import { Conflict, DocumentRow, headers } from './models';

@Component({
  standalone: true,
  imports: [DatePipe],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <h1>Documents</h1>
    <p>Add a file to the managed archive. The original stays where it is.</p>
    <section>
      <label>Choose a document
        <input #picker type="file" [disabled]="busy" (change)="select(picker)">
      </label>
      @if (file) { <p>{{file.name}} · {{file.size}} bytes</p> }
      <button [disabled]="!file || busy || !!conflict" (click)="upload(picker)">
        {{busy ? 'Checking…' : 'Add document'}}
      </button>
      <div role="status">{{notice}}</div>
      @if (conflict; as warning) {
        <aside role="alert">
          <h2>This content is already archived</h2>
          @for (match of warning.matches; track match.id) {
            <p>{{match.originalName}}<code>{{match.fullLocation}}</code></p>
          }
          <p>Another copy will consume additional storage.</p>
          <button [disabled]="busy" (click)="cancel(picker)">Cancel</button>
          <button class="secondary" [disabled]="busy" (click)="upload(picker, warning.sha256)">Archive another copy</button>
        </aside>
      }
    </section>
    <h2>Archived documents</h2>
    @if (listError) { <p role="alert">{{listError}}</p> }
    @else if (loading) { <progress aria-label="Loading documents"></progress> }
    @else {
      @for (row of rows; track row.id) {
        <article>
          <strong>{{row.originalName}}</strong> · {{row.sizeBytes}} bytes · {{row.createdUtc | date:'medium'}}
          <code>{{row.fullLocation}}</code>
          <small>SHA-256</small><code>{{row.sha256}}</code>
        </article>
      } @empty { <p>The archive is empty.</p> }
      <button class="secondary" [disabled]="page === 1 || busy" (click)="load(page-1)">Previous</button>
      Page {{page}}
      <button class="secondary" [disabled]="page*25 >= total || busy" (click)="load(page+1)">Next</button>
    }
  `
})
export class Documents {
  private http = inject(HttpClient);
  rows: DocumentRow[] = [];
  page = 1;
  total = 0;
  file?: File;
  conflict?: Conflict;
  notice = '';
  listError = '';
  loading = false;
  busy = false;
  private request?: import('rxjs').Subscription;

  constructor() { this.load(1); }

  load(page: number) {
    this.request?.unsubscribe();
    this.loading = true;
    this.listError = '';
    this.request = this.http.get<{items: DocumentRow[]; totalCount: number}>(
      '/api/documents?page=' + page + '&pageSize=25'
    ).pipe(finalize(() => this.loading = false)).subscribe({
      next: data => { this.page = page; this.rows = data.items; this.total = data.totalCount; },
      error: () => this.listError = 'Archive list unavailable. Check the API and database configuration.'
    });
  }

  select(picker: HTMLInputElement) {
    this.file = picker.files?.[0];
    this.conflict = undefined;
    this.notice = '';
  }

  cancel(picker: HTMLInputElement) {
    picker.value = '';
    this.select(picker);
    this.notice = 'Cancelled. No copy added.';
  }

  upload(picker: HTMLInputElement, hash?: string) {
    if (!this.file || this.busy || this.file !== picker.files?.[0]) return;
    const data = new FormData();
    data.append('file', this.file);
    if (hash) data.append('confirmedSha256', hash);
    this.busy = true;
    this.notice = '';
    this.http.post<DocumentRow>('/api/documents', data, {headers})
      .pipe(finalize(() => this.busy = false)).subscribe({
        next: () => {
          picker.value = '';
          this.select(picker);
          this.notice = 'Document archived.';
          this.load(1);
        },
        error: (error: HttpErrorResponse) => {
          this.conflict = undefined;
          if (error.status === 409 && error.error?.code === 'duplicate_document')
            this.conflict = error.error;
          else this.notice = error.error?.title || 'Could not verify the upload. Check the archive before retrying.';
        }
      });
  }
}
