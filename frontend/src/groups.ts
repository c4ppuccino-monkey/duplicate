import { Component, Input, OnChanges, ChangeDetectionStrategy } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Group, Snapshot } from './models';
import { consoleUrl, filterGroups } from './analysis.mjs';
import { toCsv } from './csv.mjs';

function defaults() {
  return { query: '', extension: '', minMiB: 0, minCopies: 1, cross: false, sort: 'redundantBytes' };
}

@Component({
  selector: 'match-groups',
  imports: [FormsModule],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <h2>Matching files</h2>
    <section>
      <div class="filters" (input)="refresh()" (change)="refresh()">
        <label>Filename or path<input type="text" [(ngModel)]="filters.query"></label>
        <label>Extension<input type="text" placeholder="pdf" [(ngModel)]="filters.extension"></label>
        <label>Minimum MiB<input type="number" min="0" step="any" [(ngModel)]="filters.minMiB"></label>
        <label>Minimum copies<input type="number" min="1" [(ngModel)]="filters.minCopies"></label>
        <label>Sort highest first
          <select [(ngModel)]="filters.sort">
            <option value="redundantBytes">Redundant storage</option>
            <option value="sizeBytes">File size</option>
            <option value="copyCount">Copy count</option>
          </select>
        </label>
        <label><input type="checkbox" [(ngModel)]="filters.cross"> Both local and S3</label>
      </div>
      <button class="secondary" (click)="reset()">Reset filters</button>
      <button [disabled]="!visible.length" (click)="download()">Export {{visible.length}} groups to CSV</button>
      <p>{{visible.length}} of {{report.groups.length}} groups. Filters affect the list and CSV only.
        Each group includes all its copies. Import CSV columns as text to preserve paths.</p>
    </section>
    <div role="status">{{message}}</div>
    @for (group of visible.slice(offset, offset + limit); track group) {
      <details>
        <summary>Group {{offset + $index + 1}} · {{group.copyCount}} {{group.copyCount === 1 ? 'copy' : 'copies'}} ×
          {{group.sizeBytes}} bytes · {{group.totalGroupBytes}} total bytes · {{group.redundantBytes}} redundant bytes</summary>
        <small>SHA-256</small><code>{{group.sha256}}</code>
        <button class="secondary" (click)="copyText(group.sha256, 'SHA-256')">Copy SHA-256</button>
        @for (copy of group.copies; track $index) {
          <article>{{copy.source}} · <strong>{{copy.name}}</strong><code>{{copy.fullLocation}}</code>
            <button class="secondary" (click)="copyText(copy.fullLocation, 'Path')">Copy path</button>
            @if (copy.bucket && copy.key) {
              <a class="console" [href]="consoleUrl(copy.bucket, copy.key)" target="_blank"
                rel="noopener noreferrer">Open in AWS Console ↗</a>
            }
          </article>
        }
      </details>
    }
    @if (visible.length > limit) {
      <button class="secondary" [disabled]="offset === 0" (click)="offset = offset - limit">Previous groups</button>
      <button class="secondary" [disabled]="offset + limit >= visible.length" (click)="offset = offset + limit">Next groups</button>
    }
  `
})
export class MatchGroups implements OnChanges {
  @Input({required: true}) report!: Snapshot;
  filters = defaults();
  visible: Group[] = [];
  offset = 0;
  readonly limit = 25;
  message = '';
  consoleUrl = consoleUrl;

  ngOnChanges() { this.reset(); }
  reset() { this.filters = defaults(); this.refresh(); }
  refresh() {
    this.offset = 0;
    this.message = '';
    this.visible = filterGroups(this.report.groups, this.filters);
  }

  async copyText(value: string, label: string) {
    try {
      await navigator.clipboard.writeText(value);
      this.message = label + ' copied.';
    } catch {
      this.message = 'Clipboard unavailable. Select the text and copy manually.';
    }
  }

  download() {
    const link = document.createElement('a');
    const csv = toCsv({...this.report, groups: this.visible});
    link.href = URL.createObjectURL(new Blob([csv], {type: 'text/csv;charset=utf-8'}));
    link.download = 'duplicates-' + this.report.status + '.csv';
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  }
}
