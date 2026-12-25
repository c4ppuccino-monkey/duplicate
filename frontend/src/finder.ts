import { Component, inject, OnDestroy, ChangeDetectionStrategy } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { Observable, Subscription, finalize, of, switchMap } from 'rxjs';
import { Selection, Snapshot, headers } from './models';
import { formatDuration } from './duration.mjs';
import { MatchGroups } from './groups';
import { ScanProgress } from './progress';
import { bytes, charts } from './analysis.mjs';

@Component({
  standalone: true,
  imports: [FormsModule, MatchGroups, ScanProgress],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <h1>Duplicate Finder</h1>
    <p>Compare files across sources. A scan only reads the selected locations.</p>
    <section>
      <fieldset [disabled]="busy" (change)="clear()" (input)="clear()">
        <legend>Scan mode</legend>
        <div class="modes">
          @for (choice of modes; track choice) {
            <label><input type="radio" name="mode" [value]="choice" [(ngModel)]="mode"
              (ngModelChange)="reference = undefined"> {{choice}}</label>
          }
        </div>
        @if (mode === 'Compare folders') {
          <p>Choose at least two separate locations. Only matches shared by two or more locations appear.</p>
        }
        @if (mode === 'Find copies') {
          <label>Reference file (up to 2 GiB)
            <input type="file" #picker (change)="reference = picker.files?.item(0) ?? undefined">
          </label>
          @if (reference && reference.size > maxSize) { <aside>Choose a file no larger than 2 GiB.</aside> }
          <p>The API hashes this file without saving it. If you search its own folder, its path can appear among the matches.</p>
        }
        <h2>Search locations</h2>
        @for (folder of folders; track folder; let i = $index) {
          <div class="source-row">
            <label>Local folder {{i + 1}} · Absolute path on the API machine
              <input type="text" placeholder="C:\\Demo\\Files" [(ngModel)]="folder.path">
            </label>
            <button class="secondary" (click)="folders.splice(i, 1); clear()">Remove folder</button>
          </div>
        }
        @for (source of buckets; track source; let i = $index) {
          <div class="source-row">
            <label>S3 bucket {{i + 1}}<input type="text" [(ngModel)]="source.bucket"></label>
            <label>Exact prefix (optional)<input type="text" [(ngModel)]="source.prefix"></label>
            <button class="secondary" (click)="buckets.splice(i, 1); clear()">Remove S3</button>
          </div>
        }
        @if (buckets.length) {
          <p>An empty prefix selects the bucket. Listing and reading S3 objects can incur charges.</p>
        }
        <button class="secondary" (click)="folders.push({path: ''}); clear()">+ Add folder</button>
        <button class="secondary" (click)="buckets.push({bucket: '', prefix: ''}); clear()">+ Add S3 location</button>
        <label><input type="checkbox" [(ngModel)]="archive"> Include archive</label>
        @if (folders.length || buckets.length) {
          <label><input type="checkbox" [(ngModel)]="recursive"> Include subfolders and nested S3 prefixes</label>
        }
      </fieldset>
      <button [disabled]="busy || !valid" (click)="scan()">{{mode}}</button>
      @if (busy) {
        <button class="secondary" (click)="cancel()">Cancel</button>
        <scan-progress [started]="started" [scanId]="scanId"></scan-progress>
      }
      <div role="status">{{notice}}</div>
    </section>
    @if (result; as report) {
      @if (report.status === 'partial') {
        <aside role="alert">
          <h2>Partial coverage</h2>
          @for (warning of report.warnings; track $index) {
            <p>{{warning.source}} · {{warning.message}}<code>{{warning.location}}</code></p>
          }
        </aside>
      }
      <h2>{{mode === 'Find copies' ? 'Matches for ' + reference?.name : 'Logical storage estimates'}}</h2>
      <div class="metrics">
        @if (mode !== 'Find copies') {
          <article>Duplicate groups<strong>{{report.summary.groupCount}}</strong></article>
        }
        <article>Matching locations<strong>{{report.summary.matchingLocations}}</strong></article>
        @if (mode !== 'Find copies') {
          <article>Extra copies<strong>{{report.summary.redundantCopies}}</strong></article>
          <article>Redundant bytes<strong>{{report.summary.redundantBytes}}</strong></article>
        }
      </div>
      <p>{{report.summary.inventoryCount}} locations · {{report.summary.skippedUniqueSize}} skipped by size or scope ·
        {{report.summary.freshHashes}} hashed · {{report.summary.reusedHashes}} hashes reused ·
        {{report.summary.bytesStreamed}} bytes streamed</p>
      <h2>Scan performance</h2>
      <div class="metrics">
        <article>Content streamed<strong>{{bytes(report.summary.bytesStreamed)}}</strong></article>
        <article>Estimated reads avoided<strong>{{bytes(report.avoidedBytes)}}</strong></article>
        <article>Matching throughput<strong>{{throughput}}</strong></article>
        <article>Scan time<strong>{{duration}}</strong></article>
      </div>
      <p>Reads avoided estimates bytes skipped by filtering or archive hash reuse. Throughput covers the matching phase.
        Scan time includes any reference upload. Charts cover the full report.</p>
      <div class="charts">
        @for (chart of dashboard; track chart.title) {
          <article>
            <h3>{{chart.title}}</h3>
            @for (row of chart.rows; track $index) {
              <div class="bar-label"><span>{{row.label}}</span><strong>{{row.text}} · {{percent(row.percent)}}%</strong></div>
              <div class="track"><div [style.width.%]="row.percent"></div></div>
            }
          </article>
        }
      </div>
      @if (report.locations?.length) {
        <section>
          <h2>Files by folder and S3 prefix</h2>
          <p>Includes files skipped by size. Each total includes nested folders or prefixes.
            Add only the direct counts to avoid counting files twice.</p>
          <table class="counts">
            <thead><tr><th>Location</th><th>Direct</th><th>Total</th></tr></thead>
            <tbody>
              @for (row of report.locations.slice(offset, offset + pageSize); track row) {
                <tr><th scope="row"><code>{{row.location}}</code></th>
                  <td>{{row.direct}}</td><td>{{row.total}}</td></tr>
              }
            </tbody>
          </table>
          @if (report.locations.length > pageSize) {
            <button class="secondary" [disabled]="!offset" (click)="offset = offset - pageSize">Previous</button>
            <button class="secondary" [disabled]="offset + pageSize >= report.locations.length"
              (click)="offset = offset + pageSize">Next</button>
            Page {{offset / pageSize + 1}} · {{report.locations.length}} rows
          }
        </section>
      }
      @if (report.groups.length) {
        <match-groups [report]="report"></match-groups>
      } @else {
        <p>{{report.status === 'partial'
          ? 'No matches found in the files checked. Some locations could not be checked.'
          : 'No matches found.'}}</p>
      }
    }
  `
})
export class Finder implements OnDestroy {
  private http = inject(HttpClient);
  private request?: Subscription;
  readonly modes = ['Find all duplicates', 'Compare folders', 'Find copies'];
  mode = this.modes[0];
  readonly maxSize = 2 * 1024 ** 3;
  reference?: File;
  folders: { path: string }[] = [];
  buckets: Selection['buckets'] = [];
  archive = false;
  recursive = true;
  busy = false;
  notice = '';
  result?: Snapshot;
  started = 0;
  scanId = '';
  duration = '';
  throughput = '';
  dashboard: ReturnType<typeof charts> = [];
  bytes = bytes;
  percent(value: number) { return Math.round(value * 10) / 10; }

  get valid() {
    const count = this.folders.length + this.buckets.length + Number(this.archive);
    return count >= (this.mode === 'Compare folders' ? 2 : 1) &&
      (this.mode !== 'Find copies' || !!this.reference && this.reference.size <= this.maxSize) &&
      this.folders.every(f => f.path.trim()) && this.buckets.every(b => b.bucket.trim());
  }

  readonly pageSize = 15;
  offset = 0;

  clear() { this.offset = 0; this.result = undefined; this.notice = ''; }

  scan() {
    if (this.busy || !this.valid) return;
    this.clear();
    const body: Selection = {
      includeArchive: this.archive, recursive: this.recursive, compare: this.mode === 'Compare folders',
      localRoots: this.folders.map(f => f.path), buckets: this.buckets
    };
    const file = this.mode === 'Find copies' ? this.reference : undefined;
    this.busy = true;
    this.notice = file ? 'Hashing reference file…' : 'Scanning…';
    this.started = performance.now();
    this.scanId = '';
    const fingerprint: Observable<Selection['reference']> = file
      ? this.http.post<NonNullable<Selection['reference']>>('/api/scans/reference', file,
          {headers: {...headers, 'Content-Type': 'application/octet-stream'}})
      : of(undefined);
    this.request = fingerprint.pipe(
      switchMap(reference => {
        this.notice = 'Scanning…';
        this.scanId = crypto.randomUUID();
        return this.http.post<Snapshot>('/api/scans?id=' + this.scanId, {...body, reference}, {headers});
      }),
      finalize(() => this.busy = false)
    ).subscribe({
        next: report => {
          this.duration = formatDuration(performance.now() - this.started);
          this.dashboard = charts(report, this.mode === this.modes[0]);
          const streamed = Number(report.summary.bytesStreamed);
          this.throughput = streamed && report.matchingMilliseconds > 0
            ? bytes(streamed * 1000 / report.matchingMilliseconds) + '/s' : '—';
          this.result = report;
          this.notice = `Scan finished in ${this.duration} with ${report.status} coverage.`;
        },
        error: (error: HttpErrorResponse) => this.notice = error.error?.title || (error.status === 0 ? 'Connection to the API lost. Check the server and retry.' : 'Scan failed. No reliable report available.')
      });
  }

  cancel() { this.request?.unsubscribe(); this.notice = 'Scan cancelled.'; }
  ngOnDestroy() { this.request?.unsubscribe(); }

}
