import { Component, inject, Input, OnDestroy, OnInit, ChangeDetectionStrategy } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { catchError, EMPTY, exhaustMap, interval, Subscription, timeout } from 'rxjs';
import { headers } from './models';
import { formatDuration } from './duration.mjs';
import { bytes } from './analysis.mjs';

interface Counters { discovered: number; candidates: number; processed: number; bytesStreamed: string }

@Component({
  selector: 'scan-progress',
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <div class="live">
      @if (state && state.candidates > 0) {
        <progress aria-label="Candidates processed" [value]="state.processed" [max]="state.candidates"></progress>
        <strong>{{state.processed}} / {{state.candidates}} candidates processed · {{percentage}}%</strong>
        · {{bytes(state.bytesStreamed)}} streamed
        @if (remaining) { · About {{remaining}} left }
      } @else {
        <progress aria-label="Discovering files"></progress>
      }
      <p>{{elapsed}} elapsed @if (state) { · {{state.discovered}} files discovered }</p>
    </div>
  `
})
export class ScanProgress implements OnInit, OnDestroy {
  private http = inject(HttpClient);
  @Input() scanId = '';
  @Input() started = 0;
  private polls?: Subscription;
  private matchingStarted = 0;
  state?: Counters;
  elapsed = '0 s';
  remaining = '';
  bytes = bytes;
  get percentage() { return this.state ? Math.floor(100 * this.state.processed / this.state.candidates) : 0; }

  ngOnInit() {
    this.polls = interval(500).pipe(exhaustMap(() => {
      this.elapsed = formatDuration(performance.now() - this.started);
      if (!this.scanId) return EMPTY;
      return this.http.post<Counters | null>('/api/scans/progress?id=' + this.scanId, null, {headers})
        .pipe(timeout(3000), catchError(() => EMPTY));
    })).subscribe(state => {
      if (!state) return;
      this.state = state;
      if (state.candidates <= 0) return;
      const now = performance.now();
      this.matchingStarted ||= now;
      const elapsed = now - this.matchingStarted;
      this.remaining = state.processed > 0 && state.processed < state.candidates && elapsed >= 2000
        ? formatDuration(1000 * Math.ceil(elapsed * (state.candidates - state.processed) / state.processed / 1000)) : '';
    });
  }

  ngOnDestroy() { this.polls?.unsubscribe(); }
}
