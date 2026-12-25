import { Component, provideZoneChangeDetection, ChangeDetectionStrategy } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { provideHttpClient, withXhr } from '@angular/common/http';
import { provideRouter, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Documents } from './documents';
import { Finder } from './finder';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  changeDetection: ChangeDetectionStrategy.Eager,
  template: `
    <header><nav aria-label="Main">
      <strong><span class="mark" aria-hidden="true">▤</span> Archive</strong>
      <a routerLink="/documents" routerLinkActive="active" ariaCurrentWhenActive="page">Documents</a>
      <a routerLink="/duplicates" routerLinkActive="active" ariaCurrentWhenActive="page">Duplicate Finder</a>
    </nav></header>
    <main><router-outlet /></main>
  `
})
class App {}

bootstrapApplication(App, {
  providers: [provideZoneChangeDetection(), provideHttpClient(withXhr()), provideRouter([
    { path: 'documents', component: Documents },
    { path: 'duplicates', component: Finder },
    { path: '**', redirectTo: 'duplicates' }
  ])]
});
